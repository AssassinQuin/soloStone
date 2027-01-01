using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace LeagueSim;

/// <summary>
/// 搜索抽世界的采样器：真局面 + 公开证据 + 信念分布 + 种子 → 对手三个暗区每槽一张牌（<see cref="WorldSample"/>），
/// 由 <see cref="HiddenZoneRules.Install"/> 原地装进副本。挂钩点：Search.RunWave 每个槽调一次 <see cref="Sample"/>；
/// 账本进 <see cref="WorldAccount"/>（对局日志的 world 行、--world-audit）；proof league-world-sampler、league-search、
/// audit-hidden-pool、audit-hidden-residual。
/// <para>按来源分配（设计第 6 节的 K/T/R/U）：对手知道身份或位置的槽留真牌；生成牌从它来路的真实池均匀重抽、
/// 不占牌表的池；其余未知槽从「版本牌表 − 公开的牌」不带放回地发，公开的牌按重数只扣一次。严格模式不读真牌：
/// 来路池是对方自己暗区的那种（FromHand/FromDeck）和过滤后空了的池，按版本牌表有放回地抽一张（复制的是对方牌表里的牌，
/// 先验就是牌表分布；不占池、不把需求顶过池）。池发不满不作废整个模拟（那会把高牌库原型整批拒收，是采样产率的大头）：
/// 降级到池最大的尽力版本，差额按它自己的牌表行有放回地抽补上，补出的牌允许与公开的重复（它只活在搜索的想象世界里，
/// 根决定的观察不含暗区），奥秘区从该版本的奥秘清单抽；世界始终忠实于对方牌表，绝不拿真牌补洞。候选行为空
/// （NoCandidates）和候选连一套版本牌表都没有（NoVersions）仍抛 <see cref="WorldUnsolvableException"/>。
/// 兼容模式读真牌只为残差那一判（表外牌留真牌），来路池列不出来的槽留真牌，没有候选行时退回真实主牌表。</para>
/// <para>随机数只从种子派生的 splitmix64 来：同种子逐槽相同。抽世界只读公开证据、张数、位置、标记和来路，
/// 对手的暗牌任意重排，世界不变。</para>
/// </summary>
public static class WorldSampler
{
    /// <summary>
    /// 使用给定种子抽取一个对手世界。
    /// <remarks>严格模式忽略真实牌表：公开池不足时降级到池最大的版本并按它的牌表行有放回补发；候选行为空、
    /// 或候选连一套版本牌表都没有时抛出 <see cref="WorldUnsolvableException"/>。兼容模式在缺少版本时回退到真实牌表。
    /// 信念无效时按原型占比抽样，占比也无效时均匀抽样。返回的空槽表示保留实体定义。</remarks>
    /// </summary>
    public static WorldSample Sample(Game real, Controller them, float[] belief,
        IReadOnlyList<string> theirTrueList, ulong seed, bool strictPool = false)
        => Sample(real, them, belief, theirTrueList, seed, strictPool, out _);

    /// <summary>同上，并把这一次的账（槽数、公开扣减、淘汰原因、池大小）交给 <paramref name="account"/>；无解时账随异常走，降级时账随世界走。</summary>
    public static WorldSample Sample(Game real, Controller them, float[] belief,
        IReadOnlyList<string> theirTrueList, ulong seed, bool strictPool, out WorldAccount account)
        => new Draw(real, them, belief, theirTrueList, seed, strictPool).Run(out account);

    /// <summary>
    /// 一次抽世界的全部状态：分阶段走——分类、公开证据、来路池、选版本、重抽、发牌、放法——每一步只读它该读的，
    /// 账本随手记。兼容模式的随机数次序和拆分前逐个相同（选版本 → 重抽 → 发牌 → 放法），同种子世界不变。
    /// </summary>
    private sealed class Draw
    {
        private readonly Game _real;
        private readonly Controller _them;
        private readonly IReadOnlyList<string> _trueList;          // 严格模式恒 null：不读真实牌表
        private readonly bool _strict;
        private readonly SplitMix64 _rng;
        private readonly IReadOnlyList<Archetypes.Entry> _candidates;
        private readonly HashSet<string> _union;                    // 严格模式 null：没有残差表，不读真牌
        private readonly WorldAccount _account = new();
        private readonly List<WorldDropRecord> _drops = new();
        private readonly Dictionary<string, int> _publicCounts = new(StringComparer.Ordinal);
        private readonly Dictionary<IPlayable, List<Card>> _provenancePools = new();   // T 实体 → 过滤后的来路池（空表 = 严格模式按牌表有放回抽、兼容模式留真牌）
        private readonly Dictionary<IPlayable, Card> _newCard = new();               // 实体 → 世界里换上的牌（重抽的 + 发到池牌的）
        private readonly float[] _belief;
        private readonly List<Card> _pool = new();
        private readonly List<Card> _spare = new();           // 降级补发清单：尽力版本的牌表行，公开的不扣（只有降级世界装了内容）
        private readonly List<Card> _spareSecrets = new();    // 同上的奥秘子集：奥秘区的降级槽与奥秘来路兜底只抽奥秘
        private ZoneSlots _secret, _hand, _deck;
        private int _archetype = -1, _version = -1, _provenanceRedrawn, _provenanceFallback, _degraded;

        public Draw(Game real, Controller them, float[] belief, IReadOnlyList<string> theirTrueList, ulong seed, bool strictPool)
        {
            _real = real ?? throw new ArgumentNullException(nameof(real));
            _them = them ?? throw new ArgumentNullException(nameof(them));
            _belief = belief;
            _strict = strictPool;
            _trueList = strictPool ? null : theirTrueList;
            _rng = new SplitMix64(seed);
            _account.StrictPool = strictPool;
            // 候选按对手的牌库职业取（BaseClass 开局从 HeroClass 定，Game.cs 的开局段赋值，全程稳定）：
            // 当前英雄卡会被英雄牌换成印刷职业不同的卡（孤胆游侠雷诺是 NEUTRAL，刀锋女王凯瑞甘是多职业），
            // 按它取会查空候选——整局后半每个决定作废成退回（高牌库术镜像实测 32/33 个退回决策全是它）。
            // 引擎在打出 NEUTRAL 英雄牌时只改写英雄实体的 CLASS 标签（PlayCard.PlayHeroCore），卡定义不变。
            // 读点：MctsPolicy 的退回行、audit-hidden-pool 的英雄牌场景。
            _candidates = Archetypes.ForClass(them.BaseClass);
            // 候选牌表并集：残差那一判只用它（设计第 8 节的边界）。没有候选行时，对手真实主牌表就是那一张候选行
            // （设计第 2 节）；两者都没有时并集是空的——所有无来路的未知槽都算残差。
            _union = strictPool ? null : _candidates.Count != 0
                ? new HashSet<string>(_candidates.SelectMany(entry => entry.CardIds), StringComparer.Ordinal)
                : _trueList != null
                    ? new HashSet<string>(_trueList, StringComparer.Ordinal)
                    : new HashSet<string>(StringComparer.Ordinal);
        }

        private IEnumerable<ZoneSlots> Zones()
        {
            yield return _secret;
            yield return _hand;
            yield return _deck;
        }

        public WorldSample Run(out WorldAccount account)
        {
            Classify();            // 1 三个暗区逐实体按来源分（K / T / R / U）
            CollectPublic();       // 2 公开的牌，按实体去重
            PrepareProvenance();   // 3 T 的来路池（列池不走随机数）；严格模式来路池不可用的槽记下、不读真牌
            SelectVersion();       // 4 原型 → 版本 → 池；严格模式发不满就淘汰，全淘汰降级到池最大的尽力版本
            int provenanceRedrawn = _provenanceRedrawn = RedrawProvenance();   // 5 T 从来路池重抽（不可用的按牌表有放回抽）
            (int secretsDealt, int handDealt, int deckDealt, int keepShort) = Deal();   // 6 奥秘 → 手牌 → 牌库
            Card[] handCards = PlaceHand();
            int[] handOrder = HandOrder();
            (int[] deckOrder, Card[] deckCards) = PlaceHiddenZone(_deck);
            (int[] secretOrder, Card[] secretCards) = PlaceHiddenZone(_secret);
            FinishAccount();
            account = _account;

            var residualIds = new List<int>();
            foreach (ZoneSlots slots in Zones())
                foreach (IPlayable entity in slots.Residual) residualIds.Add(entity.Id);

            return new WorldSample
            {
                HandSlots = handCards,
                DeckSlots = deckCards,
                SecretSlots = secretCards,
                DeckOrder = deckOrder,
                SecretOrder = secretOrder,
                HandOrder = handOrder,
                ArchetypeIndex = _archetype,
                VersionIndex = _version,
                Redrawn = provenanceRedrawn + secretsDealt + handDealt + deckDealt,
                ProvenanceRedrawn = provenanceRedrawn,
                Residual = residualIds.Count,
                KeepShort = keepShort,
                ResidualEntityIds = residualIds,
            };
        }

        // ---- 1 分类（设计第 6 节的 K / T / R / U）----

        // 奥秘区的槽账走 Install 自己的那一份（HiddenZoneRules.InstallableSecretSlots，普通奥秘数组）：
        // SecretZone 的枚举器在普通奥秘之外还给出任务、任务线和图腾/讯令，按枚举器记槽会把槽账顶错
        // ——装填端只核 secret.Count、只换 secret[i]，任务在场时两边一比就作废整个世界。
        private void Classify()
        {
            var secretEntities = new List<IPlayable>();
            foreach (Spell secret in HiddenZoneRules.InstallableSecretSlots(_them.SecretZone))
                secretEntities.Add(secret);
            _secret = Classify(secretEntities);
            _hand = Classify(ZoneEntities(_them.HandZone));
            _deck = Classify(ZoneEntities(_them.DeckZone));
        }

        /// <summary>
        /// 严格模式只按可见性分类，兼容模式多一步残差判：位置标记在的原槽留真牌，只有身份标记的走重排；来路不是开局的
        /// 走重抽（两种模式同一条：来路池能不能读、读不出来怎么办都在第 3 步定，分类只看有没有来路）；剩下没有来路的，
        /// 严格模式一律从版本牌表发（不读真牌），兼容模式里定义换不动（英雄牌这类——HiddenZoneRules.DefinitionSwappable
        /// 的排除清单，换不动的槽发出去只会被 Install 拒掉）或真牌不在候选牌表并集里的，是残差、留真牌，其余进发牌。
        /// 真牌只在兼容模式为残差那一判读一次（设计第 8 节的边界），别处不读。
        /// </summary>
        private ZoneSlots Classify(List<IPlayable> entities)
        {
            var slots = new ZoneSlots(entities);
            foreach (IPlayable entity in entities)
            {
                // 安装器禁止改动位置已知的槽，先判位置再判身份。
                if (HiddenZoneRules.PositionKnownToOpponent(entity)) slots.KnownPosition.Add(entity);
                else if (HiddenZoneRules.KnownToOpponent(entity)) slots.KnownIdentity.Add(entity);
                else if (!HiddenZoneRules.ProvenanceOf(entity).IsOpening) slots.Provenance.Add(entity);
                else if (_strict) slots.Deal.Add(entity);
                else if (!HiddenZoneRules.DefinitionSwappable(entity.Card)
                    || !_union.Contains(entity.Card.Id)) slots.Residual.Add(entity);
                else slots.Deal.Add(entity);
            }
            return slots;
        }

        // ---- 2 公开的牌（设计第 6 节的 G）：打牌历史 ∪ 墓地 ∪ 身份标记在的暗牌，按实体去重 ----
        // 生成副本即使和原牌同名、身份或位置已知，也不占起始牌表的份额。
        // 打出后进入墓地或回手的原牌按实体号只扣一次，仍暗置的奥秘不暴露身份。
        private void CollectPublic()
        {
            var publicEntities = new HashSet<int>();
            List<string> publicIds = Archetypes.PublicIds(_them, publicEntities, openingOnly: true);
            foreach (ZoneSlots slots in Zones())
                foreach (IPlayable known in slots.KnownPosition.Concat(slots.KnownIdentity))
                    if (HiddenZoneRules.ProvenanceOf(known).IsOpening && publicEntities.Add(known.Id)) publicIds.Add(known.Card.Id);
            foreach (string id in publicIds)
                _publicCounts[id] = _publicCounts.GetValueOrDefault(id) + 1;
            _account.PublicDeductions = _publicCounts
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => (pair.Key, pair.Value)).ToList();
        }

        // ---- 3 T 的来路池（设计第 4 节）：每张从来路标记的真实池里均匀抽一张——池由引擎的 ProvenancePools.PoolFor 列
        // （发现 = 引擎真实发现池，RandomCard = 同样的过滤器，Fixed = 那一张），采样器不多加条件；「均匀」是发到哪张的
        // 先验，不是「对方挑了哪张」的。换不动定义的类型（Install 的排除清单）不在人选里，奥秘区只收奥秘。
        // 来路是 FromHand/FromDeck（复制自己的牌那类）时池就是对方的暗区，根方看不见：严格模式连列都不列（PoolFor 会读
        // 对方的手牌和牌库），这个槽和过滤后空了的槽一样记作「来路池不可用」——严格模式在选版本后按牌表有放回抽一张
        // （复制出来的就是对方牌表里的牌，先验就是牌表分布；有放回，所以不占池、不把需求顶过池），兼容模式留真牌
        // （那是 --allow-private-pool 的口径）。列池不走随机数：先列好、选版本后再抽，不可用的槽在选版本前就知道，
        // 池够不够才是对的账。----
        private void PrepareProvenance()
        {
            PrepareProvenance(_secret, true);
            PrepareProvenance(_hand, false);
            PrepareProvenance(_deck, false);
        }

        private void PrepareProvenance(ZoneSlots slots, bool secretsOnly)
        {
            foreach (IPlayable entity in slots.Provenance)
            {
                Provenance provenance = HiddenZoneRules.ProvenanceOf(entity);
                if (_strict && provenance.Kind is ProvenanceKind.FromHand or ProvenanceKind.FromDeck)
                {
                    _provenancePools[entity] = new List<Card>();
                    continue;
                }
                IReadOnlyList<Card> realPool = ProvenancePools.PoolFor(_real, entity.Controller, provenance);
                _provenancePools[entity] = realPool == null || realPool.Count == 0
                    ? new List<Card>()
                    : realPool.Where(card => HiddenZoneRules.DefinitionSwappable(card) && (!secretsOnly || card.IsSecret)).ToList();
            }
        }

        // 来路池不可用的槽数（兼容模式的这些槽留真牌，不计）。严格模式奥秘区的这些要从牌表的奥秘里有放回抽，
        // 算进奥秘的最低需求；手牌、牌库的从整池有放回抽，池空才不可解。
        private int FallbackCount(ZoneSlots slots) => slots.Provenance.Count(entity => _provenancePools[entity].Count == 0);

        // ---- 4 抽原型、抽版本（设计第 2 节）----
        // 按原来的权重先抽一套。严格模式发不满时无放回重抽同原型的版本，整个原型都不可用才换原型。每套牌至多试一次，
        // 抽中可用牌表的热路径只构建一个池。每一步淘汰都记账；全淘汰时降级到池最大的尽力版本，差额在第 6 步按它的
        // 牌表行有放回抽补，只有候选行为空、连一套版本牌表都没有时才把账随异常抛出。
        private void SelectVersion()
        {
            int demand = _secret.Deal.Count + _hand.Deal.Count + _deck.Deal.Count;
            int secretDemand = _secret.Deal.Count;
            if (_strict && _candidates.Count == 0) throw Fail(WorldUnsolvableReason.NoCandidates);

            double[] weights = BeliefRows(_belief, _candidates.Count)
                ?? _candidates.Select(c => (double)c.Share).ToArray();
            var remaining = Enumerable.Range(0, _candidates.Count).ToList();
            // 尽力版本：池最大的被淘汰候选，并列取先试到的。
            int bestArchetype = -1, bestVersion = -1, bestPool = -1;
            while (remaining.Count > 0)
            {
                int picked = DrawIndex(remaining.Select(i => weights[i]).ToArray(), _rng);
                Archetypes.Entry archetype = _candidates[remaining[picked]];
                remaining.RemoveAt(picked);
                int archetypeIndex = Archetypes.IndexOf(archetype.Name);
                _archetype = archetypeIndex;
                var versions = Archetypes.VersionLists(archetypeIndex);
                if (versions.Count == 0)
                {
                    Drop(archetypeIndex, -1, WorldDrop.NoVersions, archetype.Name);
                    if (_strict) continue;
                    break;
                }

                // 对方公开的牌里凡是这个原型的牌表里有的，不在某套版本牌表里的，那套排除；全被排除就不排除（设计第 2 节）。
                var usable = Enumerable.Range(0, versions.Count).ToList();
                var required = _publicCounts.Keys.Where(archetype.Contains).ToList();
                if (required.Count > 0)
                {
                    var kept = new List<int>();
                    var lacks = new List<(int Version, string Card)>();
                    foreach (int i in usable)
                    {
                        string missing = required.FirstOrDefault(id => !versions[i].Cards.Any(row => row.Id == id));
                        if (missing == null) kept.Add(i);
                        else lacks.Add((i, missing));
                    }
                    if (kept.Count == 0) Drop(archetypeIndex, -1, WorldDrop.PublicCardInNoVersion, string.Join("/", required));
                    else
                    {
                        foreach (var (version, card) in lacks) Drop(archetypeIndex, version, WorldDrop.LacksPublicCard, card);
                        usable = kept;
                    }
                }

                while (usable.Count > 0)
                {
                    int choice = DrawIndex(usable.Select(i => (double)versions[i].Games).ToArray(), _rng);
                    int index = usable[choice];
                    usable.RemoveAt(choice);
                    FillPool(versions[index].Cards);
                    if (_strict)
                    {
                        // 来路池不可用的 T 槽从这套牌表有放回抽：手牌、牌库的从整池抽（池空就不行），奥秘区的从牌表的奥秘抽，
                        // 所以它们只抬高「池非空」和「奥秘够不够」两条，不占不带放回的池。
                        int secrets = _pool.Count(card => card.IsSecret);
                        int secretNeed = secretDemand + FallbackCount(_secret);
                        int fallback = FallbackCount(_secret) + FallbackCount(_hand) + FallbackCount(_deck);
                        if (_pool.Count == 0 && demand + fallback > 0) Drop(archetypeIndex, index, WorldDrop.PoolEmpty, null);
                        else if (_pool.Count < demand) Drop(archetypeIndex, index, WorldDrop.PoolShort, $"{_pool.Count}<{demand}");
                        else if (secrets < secretNeed) Drop(archetypeIndex, index, WorldDrop.SecretsShort, $"{secrets}<{secretNeed}");
                        else { _version = index; break; }
                        if (_pool.Count > bestPool) (bestArchetype, bestVersion, bestPool) = (archetypeIndex, index, _pool.Count);
                        continue;
                    }
                    _version = index;
                    break;
                }
                if (!_strict || _version >= 0) break;
            }
            if (_version < 0)
            {
                if (_strict)
                {
                    if (bestVersion < 0) throw Fail(FailureReason());   // 一套版本牌表都没有：没有可降级的清单
                    var best = Archetypes.VersionLists(bestArchetype)[bestVersion];
                    _archetype = bestArchetype;
                    _version = bestVersion;
                    FillPool(best.Cards);    // 池和账本回到尽力版本（循环里最后一次 FillPool 是别的版本的）
                    BuildSpare(best.Cards);  // 补发清单：同一套牌表行，公开的不扣，补出的牌允许与公开的重复
                    int secretNeed = secretDemand + FallbackCount(_secret);
                    int fallback = FallbackCount(_secret) + FallbackCount(_hand) + FallbackCount(_deck);
                    // 降不了的角照旧抛：池和补发清单都给不出牌（尽力版本一张可换的牌都装不出），留真牌会破坏「世界忠实于牌表」。
                    if ((_pool.Count == 0 && _spare.Count == 0 && demand + fallback > 0)
                        || (_pool.Count(card => card.IsSecret) == 0 && _spareSecrets.Count == 0 && secretNeed > 0))
                        throw Fail(FailureReason());
                    _account.Degraded = true;
                }
                else if (_trueList != null) FillPool(CountRows(_trueList));
            }
        }

        /// <summary>池 = 版本牌表 − 公开的牌（带张数减，扣到 0 为止）；装载不了或换不动定义的卡不进池。账本记这套版本的张数守恒。</summary>
        private void FillPool(IReadOnlyList<(string Id, int Count)> rows)
        {
            _pool.Clear();
            int size = 0, deducted = 0, unswappable = 0;
            foreach (var row in rows)
            {
                size += row.Count;
                int shown = _publicCounts.GetValueOrDefault(row.Id);
                deducted += Math.Min(row.Count, shown);
                int copies = row.Count - shown;
                if (copies <= 0) continue;
                Card card = LoadCard(row.Id);
                if (card == null || !HiddenZoneRules.DefinitionSwappable(card))
                {
                    unswappable += copies;
                    continue;
                }
                for (int i = 0; i < copies; i++) _pool.Add(card);
            }
            _account.VersionSize = size;
            _account.Deducted = deducted;
            _account.Unswappable = unswappable;
            _account.PoolSize = _pool.Count;
        }

        // 降级补发清单：尽力版本自己的牌表行（装载得了、换得动定义的），公开的不扣——补出的牌只活在搜索的想象
        // 世界里，允许与公开证据重复。奥秘区的降级槽和奥秘来路兜底只抽 _spareSecrets。
        private void BuildSpare(IReadOnlyList<(string Id, int Count)> rows)
        {
            _spare.Clear();
            _spareSecrets.Clear();
            foreach (var row in rows)
            {
                Card card = LoadCard(row.Id);
                if (card == null || !HiddenZoneRules.DefinitionSwappable(card)) continue;
                for (int i = 0; i < row.Count; i++)
                {
                    _spare.Add(card);
                    if (card.IsSecret) _spareSecrets.Add(card);
                }
            }
        }

        // ---- 5 衍生牌重抽（设计第 4 节的 T）：从它来路的真实池均匀抽一张，不占牌表的池 ----
        // 次序奥秘 → 手牌 → 牌库，和拆分前同一条随机流（兼容模式同种子世界不变）。来路池不可用的槽：严格模式按已选版本
        // 的牌表有放回抽一张（奥秘区的只抽牌表里的奥秘，池够不够第 4 步已核过；降级世界池给不出时改抽补发清单），兼容模式留真牌。
        // 这一步在第 6 步发牌之前，_pool 还是整池。
        private int RedrawProvenance()
        {
            int redrawn = 0;
            foreach (ZoneSlots slots in Zones())
                foreach (IPlayable entity in slots.Provenance)
                {
                    List<Card> picks = _provenancePools[entity];
                    if (picks.Count > 0)
                    {
                        _newCard[entity] = picks[_rng.Next(picks.Count)];
                        redrawn++;
                    }
                    else if (_strict)
                    {
                        List<Card> spare = slots == _secret ? _pool.Where(card => card.IsSecret).ToList() : _pool;
                        if (spare.Count == 0) spare = slots == _secret ? _spareSecrets : _spare;   // 降级世界池给不出：改按版本行有放回抽
                        if (spare.Count == 0) continue;   // 池和补发清单都空（第 4 步没降成的那种角）：兜底不让空表下标
                        _newCard[entity] = spare[_rng.Next(spare.Count)];
                        _provenanceFallback++;
                    }
                }
            return redrawn;
        }

        // ---- 6 发牌（设计第 6 节）：次序奥秘 → 手牌 → 牌库，不带放回；池发不满的槽：兼容模式随机退回「留」并计
        // KeepShort，严格模式按尽力版本的牌表行有放回抽补上并计 DegradedSlots（第 4 步已降级、核过清单给得出牌）；
        // 第 4 步 P 里还剩的牌不进任何槽：当已经私下离开 ----
        private (int Secrets, int Hand, int Deck, int KeepShort) Deal()
        {
            int keepShort = 0;
            Shuffle(_pool, _rng);                              // 先洗一次：奥秘的子集、发到哪张、哪些槽退回「留」都随机

            // 1 奥秘：P 里是奥秘的牌随机发进 S；没发完的奥秘留在池里（手牌、牌库还能发到它）
            var secretOpen = new List<IPlayable>(_secret.Deal);
            Shuffle(secretOpen, _rng);
            int secretsDealt = 0;
            for (int i = 0; i < _pool.Count && secretsDealt < secretOpen.Count; i++)
                if (_pool[i].IsSecret)
                {
                    _newCard[secretOpen[secretsDealt]] = _pool[i];
                    _pool[i] = null;
                    secretsDealt++;
                }
            // 降级世界：池里的奥秘发完了，余下的奥秘槽按尽力版本的奥秘清单有放回抽。
            for (; secretsDealt < secretOpen.Count && _strict && _spareSecrets.Count > 0; secretsDealt++, _degraded++)
                _newCard[secretOpen[secretsDealt]] = _spareSecrets[_rng.Next(_spareSecrets.Count)];
            keepShort += secretOpen.Count - secretsDealt;
            _pool.RemoveAll(card => card == null);

            // 2 手牌：从 P 余下的随机发进 H
            var handOpen = new List<IPlayable>(_hand.Deal);
            Shuffle(handOpen, _rng);
            int handDealt = Math.Min(_pool.Count, handOpen.Count);
            for (int i = 0; i < handDealt; i++) _newCard[handOpen[i]] = _pool[i];
            _pool.RemoveRange(0, handDealt);
            for (; handDealt < handOpen.Count && _strict && _spare.Count > 0; handDealt++, _degraded++)
                _newCard[handOpen[handDealt]] = _spare[_rng.Next(_spare.Count)];
            keepShort += handOpen.Count - handDealt;

            // 3 牌库：从 P 余下的随机发进 D
            var deckOpen = new List<IPlayable>(_deck.Deal);
            Shuffle(deckOpen, _rng);
            int deckDealt = Math.Min(_pool.Count, deckOpen.Count);
            for (int i = 0; i < deckDealt; i++) _newCard[deckOpen[i]] = _pool[i];
            _pool.RemoveRange(0, deckDealt);
            for (; deckDealt < deckOpen.Count && _strict && _spare.Count > 0; deckDealt++, _degraded++)
                _newCard[deckOpen[deckDealt]] = _spare[_rng.Next(_spare.Count)];
            keepShort += deckOpen.Count - deckDealt;
            return (secretsDealt, handDealt, deckDealt, keepShort);
        }

        // ---- 手牌的放法（设计第 1 节）：槽位公开，原地换——发到的池牌、重抽的牌各自装进自己的槽，其余槽不换（null）。
        // 兼容模式保留抽样值：抽到的恰好等于原牌就不换，避免空槽泄露抽到的牌。----
        private Card[] PlaceHand()
        {
            var handCards = new Card[_hand.Entities.Count];
            for (int i = 0; i < _hand.Entities.Count; i++)
                if (_newCard.TryGetValue(_hand.Entities[i], out Card card) && (_strict || card != _hand.Entities[i].Card))
                    handCards[i] = card;
            return handCards;
        }

        // ---- 手牌的次序（设计第 3 节）：只有身份标记的手牌（被偷方不知道它在第几张）随机换槽；
        // 位置标记在的、残差的槽和别的身份牌不动（残差留真槽是负责人的残差规则）。Install 的
        // ReorderSilently 静默执行，实体号和定义都不动。
        private int[] HandOrder()
        {
            if (_hand.KnownIdentity.Count == 0) return null;
            var fixedSlots = new HashSet<int>();
            foreach (IPlayable e in _hand.KnownPosition) fixedSlots.Add(_hand.Entities.IndexOf(e));
            foreach (IPlayable e in _hand.Residual) fixedSlots.Add(_hand.Entities.IndexOf(e));
            var free = new List<int>();
            for (int i = 0; i < _hand.Entities.Count; i++)
                if (!fixedSlots.Contains(i) && !_hand.KnownIdentity.Contains(_hand.Entities[i])) free.Add(i);
            int[] handOrder = Enumerable.Range(0, _hand.Entities.Count).ToArray();
            foreach (IPlayable e in _hand.KnownIdentity)
            {
                // 自由槽用尽（整手被偷这类，每张都带着标记）就停：剩下的身份牌留原槽。
                // 已做的换位仍是排列；不拦的话 rng.Next(0) 除零、整个世界作废。
                if (free.Count == 0) break;
                int at = _hand.Entities.IndexOf(e);
                int take = free[_rng.Next(free.Count)];
                free.Remove(take);
                (handOrder[at], handOrder[take]) = (handOrder[take], handOrder[at]);
            }
            return handOrder;
        }

        // ---- 账本收尾：三个区的槽账按来源记；来路池不可用、按牌表有放回抽的 T 槽另记一个数。----
        private void FinishAccount()
        {
            RecordSlots();
            _account.Drops = _drops;
            _account.ArchetypeIndex = _archetype;
            _account.VersionIndex = _version;
            _account.ProvenanceRedrawn = _provenanceRedrawn;
            _account.ProvenanceFallback = _provenanceFallback;
            _account.DegradedSlots = _degraded;
        }

        /// <summary>三个区的槽账写进账本。分类在第 1 步就定下了，之后各区列表不再动，成功和无解两条路读的是同一组数。</summary>
        private void RecordSlots()
        {
            _account.Secret = _secret.Counts();
            _account.Hand = _hand.Counts();
            _account.Deck = _deck.Counts();
        }

        private void Drop(int archetype, int version, WorldDrop reason, string detail) =>
            _drops.Add(new WorldDropRecord(archetype, version, reason, detail));

        // 无解的账本也要带槽账：淘汰记录里的「池<槽」对着的是 Demand（三个区要发的槽），槽账是 0 的话抛出去的读数就对不上。
        private WorldUnsolvableException Fail(WorldUnsolvableReason reason)
        {
            RecordSlots();
            _account.Failure = reason;
            _account.Drops = _drops;
            _account.ArchetypeIndex = _archetype;
            _account.VersionIndex = _version;
            return new WorldUnsolvableException(reason, _account);
        }

        // 淘汰记录归因：池填不满的那一族（池空、池短、奥秘不够）报 PoolTooSmall；只有「没有版本牌表」一种淘汰报 NoVersions。
        private WorldUnsolvableReason FailureReason()
        {
            foreach (WorldDropRecord drop in _drops)
                if (drop.Reason is WorldDrop.PoolEmpty or WorldDrop.PoolShort or WorldDrop.SecretsShort)
                    return WorldUnsolvableReason.PoolTooSmall;
            return WorldUnsolvableReason.NoVersions;
        }

        /// <summary>一个暗区逐实体分类的结果（设计第 6 节的 K / T / R / U）。实体按区里的次序，下标就是槽位。</summary>
        private sealed class ZoneSlots
        {
            /// <summary>区里的全部实体，按区里的次序。</summary>
            public readonly List<IPlayable> Entities;
            /// <summary>位置标记在的：原槽留真牌（设计第 3 节）。</summary>
            public readonly List<IPlayable> KnownPosition = new();
            /// <summary>只有身份标记的：牌库和奥秘里走重排随机散开；手牌里换到随机槽（Install 不许换它的定义）。</summary>
            public readonly List<IPlayable> KnownIdentity = new();
            /// <summary>带来路、身份标记不在的：从真实池重抽（设计第 4 节），不占牌表的池；来路池不可用的那种严格模式按牌表有放回抽、兼容模式留真牌。</summary>
            public readonly List<IPlayable> Provenance = new();
            /// <summary>没有来路、真牌不在候选牌表并集里、或定义换不动（Install 的排除清单）的：残差，留真牌（负责人定）。只有兼容模式有。</summary>
            public readonly List<IPlayable> Residual = new();
            /// <summary>没有来路的未知槽：从版本牌表的池不带放回地发（严格模式一律如此，不读真牌）。</summary>
            public readonly List<IPlayable> Deal = new();

            public ZoneSlots(List<IPlayable> entities) => Entities = entities;

            public WorldZoneCount Counts() => new(KnownPosition.Count, KnownIdentity.Count, Provenance.Count, Residual.Count, Deal.Count);
        }

        /// <summary>
        /// 牌库或奥秘的放法（设计第 3、6 节的「排」）：自由的实体——重抽了的、发到池牌的、只有身份标记的
        /// （它的牌留在实体上，靠换位散开）——随机排进自由的槽位；留真牌的槽（位置标记在的、残差、兼容模式里
        /// 来路池空的重抽槽）原位不动。返回（新次序 = 实体下标的排列；每个实体的换牌，null = 不换）。
        /// 自由槽不足两个就不用重排，次序给 null（Install 跳过）。
        /// </summary>
        private (int[] Order, Card[] Cards) PlaceHiddenZone(ZoneSlots slots)
        {
            List<IPlayable> entities = slots.Entities;
            var identity = new HashSet<IPlayable>(slots.KnownIdentity);
            var cards = new Card[entities.Count];
            var free = new List<int>();
            for (int i = 0; i < entities.Count; i++)
            {
                if (_newCard.TryGetValue(entities[i], out Card card))
                {
                    cards[i] = card;
                    free.Add(i);
                }
                else if (identity.Contains(entities[i])) free.Add(i);
            }
            int[] order = null;
            if (free.Count > 1)
            {
                order = new int[entities.Count];
                for (int i = 0; i < entities.Count; i++) order[i] = i;
                var positions = new List<int>(free);
                Shuffle(free, _rng);                         // 自由的实体随机排进自由的槽位
                for (int i = 0; i < positions.Count; i++) order[positions[i]] = free[i];
            }
            // 公开模式保留抽样值，避免用空槽泄露抽到的牌恰好等于原牌。
            for (int i = 0; i < entities.Count; i++)
                if (!_strict && cards[i] != null && cards[i] == entities[i].Card) cards[i] = null;
            return (order, cards);
        }

        /// <summary>一个区里的实体抄成本地列表，按区里的次序（奥秘区的元素是 Spell，抄成 IPlayable 的基型）。</summary>
        private static List<IPlayable> ZoneEntities(IEnumerable<IPlayable> zone)
        {
            var entities = new List<IPlayable>();
            foreach (IPlayable entity in zone) entities.Add(entity);
            return entities;
        }

        /// <summary>一张牌表的多重集（卡牌 ID → 张数），文件里的次序。</summary>
        private static IReadOnlyList<(string Id, int Count)> CountRows(IReadOnlyList<string> cardIds) =>
            cardIds.Where(id => id != null).GroupBy(id => id, StringComparer.Ordinal)
                .Select(group => (Id: group.Key, Count: group.Count())).ToList();

        /// <summary>belief 截到候选行数（和评估器 belief 输出同序）；不是分布——null、行数不够、负数、NaN 或
        /// 无穷、全 0——给 null，调用方退占比再退均匀（设计第 2 节）。</summary>
        private static double[] BeliefRows(float[] belief, int count)
        {
            if (belief == null || belief.Length < count) return null;
            var rows = new double[count];
            double sum = 0;
            for (int i = 0; i < count; i++)
            {
                float row = belief[i];
                if (!double.IsFinite(row) || row < 0) return null;
                sum += rows[i] = row;
            }
            return sum > 0 ? rows : null;
        }

        // 剩余选项权重全为零时均匀抽取。
        private static int DrawIndex(double[] weights, SplitMix64 rng)
        {
            double total = 0;
            foreach (double weight in weights) total += weight;
            if (total <= 0) return rng.Next(weights.Length);
            double roll = rng.NextDouble() * total;
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= weights[i];
                if (roll < 0) return i;
            }
            return weights.Length - 1;
        }

        /// <summary>引擎注册表里没有的 ID 给 null（Cards.FromId 对没有的 ID 抛 KeyNotFoundException；
        /// ReplayCapture.CardOf 走的同一条路）。设计第 2 节：引擎装载不了的卡从这套版本牌表里去掉再用，
        /// 发出去的每张都必须装载得了。</summary>
        private static Card LoadCard(string id)
        {
            try
            {
                return Cards.FromId(id);
            }
            catch (KeyNotFoundException)
            {
                return null;
            }
        }

        /// <summary>Fisher–Yates 洗牌，随机数只从 <see cref="SplitMix64"/> 来。</summary>
        private static void Shuffle<T>(IList<T> list, SplitMix64 rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int pick = rng.Next(i + 1);
                (list[i], list[pick]) = (list[pick], list[i]);
            }
        }

        /// <summary>
        /// 自带的 splitmix64（设计第 8 节：抽世界的随机数流不引引擎的 Random 也不引 System.Random）：
        /// 种子直接当初始状态，同一个种子走同一条序列，同一个种子抽出的世界逐槽相同。
        /// </summary>
        private sealed class SplitMix64
        {
            private ulong _state;

            public SplitMix64(ulong seed) => _state = seed;

            public ulong Next()
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }

            /// <summary>[0, n) 的整数；n 是槽位数、候选数这种量级，模偏差可忽略。</summary>
            public int Next(int n) => (int)(Next() % (ulong)n);

            /// <summary>[0, 1) 的小数（53 位）。</summary>
            public double NextDouble() => (Next() >> 11) * (1.0 / (1UL << 53));
        }
    }
}
