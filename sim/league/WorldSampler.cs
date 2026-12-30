using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace LeagueSim;

/// <summary>
/// 抽世界（搜索抽世界的设计第 6 节的发牌算法，第 2–4 节的规则）：真局面 + 候选行上的信念分布 + 对手真实主牌表
/// + 种子 → 一个 <see cref="WorldSample"/>（对手三个暗区每个槽是哪张牌、牌库和奥秘的重排、计数、残差实体号）。
/// 纯函数：不克隆、不装——装是 <see cref="HiddenZoneRules.Install"/> 的事，调用方（Search）先克隆再装。
/// <para>读的只按设计第 8 节的边界：公开的牌（打牌历史 ∪ 墓地 ∪ 身份标记在的暗牌，按实体去重）；三个暗区的
/// 张数和位置；身份/位置标记；来路标记；以及残差那一步要的判断——没有来路的未知槽，真牌在不在候选牌表并集里。
/// 除此之外真牌是哪张、排在哪，不读；未知槽上带着的状态（减费那些）随槽位走，不读它属于哪张牌。
/// 池发不满的槽随机留真牌并单独计数（负责人的裁定）。随机数是种子自带的 splitmix64（设计第 8 节），
/// 不引引擎的 Random 也不引 System.Random——同一个种子抽出的世界逐槽相同。</para>
/// </summary>
public static class WorldSampler
{
    /// <summary>
    /// 抽一个对手世界。strictPool 只使用公开版本牌表，池不足时抛出异常，由搜索作废该次模拟。
    /// <paramref name="belief"/>：候选行上的分布（和评估器 belief 输出同序，长 MaxCandidates）；不是分布
    /// （null、行数不够、负数、NaN 或无穷、全 0）退成占比，再退成均匀（设计第 2 节）。
    /// <paramref name="theirTrueList"/>：对手真实主牌表——仅兼容模式下没有候选行时原型就是它（权重 1，设计第 2 节）；
    /// 候选和真表都没有时，没有来路的未知槽全部按残差留真牌。
    /// 返回的世界只说每个槽是哪张牌（设计第 5 节：世界不表达状态）：手牌原槽换（null = 这个槽不换）；
    /// 牌库和奥秘按实体下标的排列重排。身份标记在的牌按第 3 节放：位置标记在的原槽；只有身份的在牌库和
    /// 奥秘里走重排随机散开，在手牌里留原槽（Install 的核对不许换身份标记实体的定义、手牌不重排，
    /// 第 3 节的「偷来的手牌槽位随机」这条现在表达不了）。
    /// </summary>
    public static WorldSample Sample(Game real, Controller them, float[] belief,
        IReadOnlyList<string> theirTrueList, ulong seed, bool strictPool = false)
    {
        if (strictPool) theirTrueList = null;
        var rng = new SplitMix64(seed);
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);

        // 候选牌表并集：残差那一判只用它（设计第 8 节的边界）。没有候选行时，对手真实主牌表就是那一张候选行
        // （设计第 2 节）；两者都没有时并集是空的——所有无来路的未知槽都算残差。
        var candidateUnion = candidates.Count != 0
            ? new HashSet<string>(candidates.SelectMany(entry => entry.CardIds), StringComparer.Ordinal)
            : theirTrueList != null
                ? new HashSet<string>(theirTrueList, StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);

        // ---- 三个暗区逐实体分类（设计第 6 节的 K 身份标记 / T 有来路 / R 残差 / U 发牌）----
        // 奥秘区的槽账走 Install 自己的那一份（HiddenZoneRules.InstallableSecretSlots，普通奥秘数组）：
        // SecretZone 的枚举器在普通奥秘之外还给出任务、任务线和图腾/讯令，按枚举器记槽会把槽账顶错
        // ——装填端只核 secret.Count、只换 secret[i]，任务在场时两边一比就作废整个世界。
        var secretEntities = new List<IPlayable>();
        foreach (Spell secret in HiddenZoneRules.InstallableSecretSlots(them.SecretZone))
            secretEntities.Add(secret);
        List<IPlayable> handEntities = ZoneEntities(them.HandZone);
        List<IPlayable> deckEntities = ZoneEntities(them.DeckZone);
        ZoneSlots secretSlots = Classify(secretEntities, candidateUnion);
        ZoneSlots handSlots = Classify(handEntities, candidateUnion);
        ZoneSlots deckSlots = Classify(deckEntities, candidateUnion);

        // ---- 公开的牌（设计第 6 节的 G）：打牌历史 ∪ 墓地 ∪ 身份标记在的暗牌，按实体去重 ----
        // 历史、墓地两段和 Observation.Build 算 publicIds 的同一段口径：打完就进墓地的牌（法术、耗尽的武器、
        // 死掉的随从）在两处是同一个实例，只算一次证据；墓地里没打过的牌（弃牌、烧牌、销毁）照样公开。
        var publicEntities = new HashSet<int>();
        var publicIds = new List<string>();
        foreach (var played in them.PlayHistory)
            if (publicEntities.Add(played.SourceId) && played.SourceCard != null)
                publicIds.Add(played.SourceCard.Id);
        foreach (IPlayable dead in them.GraveyardZone)
            if (publicEntities.Add(dead.Id)) publicIds.Add(dead.Card.Id);
        foreach (ZoneSlots slots in new[] { secretSlots, handSlots, deckSlots })
            foreach (IPlayable known in slots.KnownPosition.Concat(slots.KnownIdentity))
                if (publicEntities.Add(known.Id)) publicIds.Add(known.Card.Id);

        // ---- 抽原型（设计第 2 节）：belief 行上的分布；不是分布退占比（Share），占比全是 0 退均匀 ----
        int archetypeIndex = -1;             // Archetypes.Table 的序号（WorldLog 里 arch= 的值）；没有候选行 = -1
        Archetypes.Entry archetype = null;
        if (candidates.Count != 0)
        {
            double[] rows = BeliefRows(belief, candidates.Count);
            int picked;
            if (rows != null)
            {
                picked = WeightedIndex(rows, rng);
            }
            else
            {
                var shares = new double[candidates.Count];
                double shareSum = 0;
                for (int i = 0; i < candidates.Count; i++) shareSum += shares[i] = candidates[i].Share;
                picked = shareSum > 0 ? WeightedIndex(shares, rng) : rng.Next(candidates.Count);
            }
            archetype = candidates[picked];
            archetypeIndex = Archetypes.IndexOf(archetype.Name);
        }

        // ---- 抽版本（设计第 2 节）：按局数占比抽一套；对方公开的牌里，凡是这套原型主牌表有的，不在某套
        // 版本牌表里的，那套排除；全被排除就不排除。这套原型没有版本牌表时，走「没有候选行」的同一条路
        // 退成对手真实主牌表（belief 已经抽过原型，这里只是没有可用的版本牌表——真表是最不意外的池）。
        IReadOnlyList<(string Id, int Count)> listRows = null;
        int versionIndex = -1;               // 抽到的版本牌表在 VersionLists 里的下标；没抽到（退真表）= -1
        if (archetype != null)
        {
            IReadOnlyList<Archetypes.VersionListInfo> versions = Archetypes.VersionLists(archetypeIndex);
            var usable = new List<int>(versions.Count);
            for (int i = 0; i < versions.Count; i++) usable.Add(i);
            if (usable.Count != 0 && publicIds.Count != 0)
            {
                List<string> required = publicIds.Where(archetype.Contains).Distinct().ToList();
                if (required.Count != 0)
                {
                    List<int> kept = usable.Where(i => required.All(id => versions[i].Cards.Any(row => row.Id == id))).ToList();
                    if (strictPool || kept.Count != 0) usable = kept;
                }
            }
            if (usable.Count != 0)
            {
                var games = new double[usable.Count];
                double gameSum = 0;
                for (int i = 0; i < usable.Count; i++) gameSum += games[i] = versions[usable[i]].Games;
                int picked = gameSum > 0 ? WeightedIndex(games, rng) : rng.Next(usable.Count);
                versionIndex = usable[picked];
                listRows = versions[versionIndex].Cards;
            }
        }
        if (listRows == null && theirTrueList != null)
            listRows = CountRows(theirTrueList);

        // ---- 池 P = L − (G ∩ L)，带张数减（设计第 6 节）；引擎装载不了的卡从这套牌表里去掉（设计第 2 节）----
        // 两张同名的牌是两份权重（设计第 6 节），所以池按张数展开成 Card 的列表。
        var pool = new List<Card>();
        if (listRows != null)
        {
            var publicCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string id in publicIds) publicCounts[id] = publicCounts.GetValueOrDefault(id) + 1;
            foreach (var row in listRows)
            {
                int copies = row.Count - publicCounts.GetValueOrDefault(row.Id);
                if (copies <= 0) continue;
                Card card = LoadCard(row.Id);
                // 装载不了的卡去掉（设计第 2 节）；装不进暗区槽的类型也去掉（HiddenZoneRules.DefinitionSwappable，
                // 和 Install 的 CheckSlotType 同一份清单）——英雄牌、附魔这些换不了定义，留在池里只会把槽顶成作废。
                if (card == null || !HiddenZoneRules.DefinitionSwappable(card))
                    continue;
                for (int i = 0; i < copies; i++) pool.Add(card);
            }
        }

        if (strictPool && (pool.Count == 0 || pool.Count < secretSlots.Deal.Count + handSlots.Deal.Count + deckSlots.Deal.Count
            || pool.Count(card => card.IsSecret) < secretSlots.Deal.Count))
            throw new InvalidOperationException("public pool cannot fill the hidden slots");

        // ---- 衍生牌重抽（设计第 4 节的 T）：从它来路的真实池均匀抽一张，不占牌表的池 ----
        var newCard = new Dictionary<IPlayable, Card>();   // 实体 → 世界里换上的牌（重抽的 + 发到池牌的）
        int provenanceRedrawn = RedrawProvenance(secretSlots, true, real, newCard, rng)
            + RedrawProvenance(handSlots, false, real, newCard, rng)
            + RedrawProvenance(deckSlots, false, real, newCard, rng);

        // ---- 发牌（设计第 6 节）：次序奥秘 → 手牌 → 牌库，不带放回；池发不满的槽随机退回「留」并计 KeepShort；
        // 第 4 步 P 里还剩的牌不进任何槽：当已经私下离开（pool 用完即弃）----
        int keepShort = 0;
        Shuffle(pool, rng);                              // 先洗一次：奥秘的子集、发到哪张、哪些槽退回「留」都随机

        // 1 奥秘：P 里是奥秘的牌随机发进 S；没发完的奥秘留在池里（手牌、牌库还能发到它）
        var secretOpen = new List<IPlayable>(secretSlots.Deal);
        Shuffle(secretOpen, rng);
        int secretsDealt = 0;
        for (int i = 0; i < pool.Count && secretsDealt < secretOpen.Count; i++)
            if (pool[i].IsSecret)
            {
                newCard[secretOpen[secretsDealt]] = pool[i];
                pool[i] = null;
                secretsDealt++;
            }
        keepShort += secretOpen.Count - secretsDealt;
        pool.RemoveAll(card => card == null);

        // 2 手牌：从 P 余下的随机发进 H
        var handOpen = new List<IPlayable>(handSlots.Deal);
        Shuffle(handOpen, rng);
        int handDealt = Math.Min(pool.Count, handOpen.Count);
        for (int i = 0; i < handDealt; i++) newCard[handOpen[i]] = pool[i];
        keepShort += handOpen.Count - handDealt;
        pool.RemoveRange(0, handDealt);

        // 3 牌库：从 P 余下的随机发进 D
        var deckOpen = new List<IPlayable>(deckSlots.Deal);
        Shuffle(deckOpen, rng);
        int deckDealt = Math.Min(pool.Count, deckOpen.Count);
        for (int i = 0; i < deckDealt; i++) newCard[deckOpen[i]] = pool[i];
        keepShort += deckOpen.Count - deckDealt;
        pool.RemoveRange(0, deckDealt);

        // ---- 手牌的放法（设计第 1 节）：槽位公开，原地换——发到的池牌、重抽的牌各自装进自己的槽，其余槽不换（null）。
        var handCards = new Card[handEntities.Count];
        for (int i = 0; i < handEntities.Count; i++)
            if (newCard.TryGetValue(handEntities[i], out Card card) && (strictPool || card != handEntities[i].Card))
                handCards[i] = card;

        // ---- 手牌的次序（设计第 3 节）：只有身份标记的手牌（被偷方不知道它在第几张）随机换槽；
        // 位置标记在的、残差的槽和别的身份牌不动（残差留真槽是负责人的残差规则）。Install 的
        // ReorderSilently 静默执行，实体号和定义都不动。
        int[] handOrder = null;
        if (handSlots.KnownIdentity.Count > 0)
        {
            var fixedSlots = new HashSet<int>();
            foreach (IPlayable e in handSlots.KnownPosition) fixedSlots.Add(handEntities.IndexOf(e));
            foreach (IPlayable e in handSlots.Residual) fixedSlots.Add(handEntities.IndexOf(e));
            var free = new List<int>();
            for (int i = 0; i < handEntities.Count; i++)
                if (!fixedSlots.Contains(i) && !handSlots.KnownIdentity.Contains(handEntities[i])) free.Add(i);
            handOrder = Enumerable.Range(0, handEntities.Count).ToArray();
            foreach (IPlayable e in handSlots.KnownIdentity)
            {
                // 自由槽用尽（整手被偷这类，每张都带着标记）就停：剩下的身份牌留原槽。
                // 已做的换位仍是排列；不拦的话 rng.Next(0) 除零、整个世界作废。
                if (free.Count == 0) break;
                int at = handEntities.IndexOf(e);
                int take = free[rng.Next(free.Count)];
                free.Remove(take);
                (handOrder[at], handOrder[take]) = (handOrder[take], handOrder[at]);
            }
        }

        // ---- 牌库和奥秘的放法（设计第 6 节的「排」）：抽出来的牌、只有身份标记的已知牌，在这两个区剩下的
        // 槽里随机排；位置标记在的身份已知牌、残差槽、退回留的槽原位不动。----
        (int[] deckOrder, Card[] deckCards) = PlaceHiddenZone(deckSlots, newCard, rng, strictPool);
        (int[] secretOrder, Card[] secretCards) = PlaceHiddenZone(secretSlots, newCard, rng, strictPool);

        // ---- 计数和残差实体号 ----
        var residualIds = new List<int>();
        foreach (ZoneSlots slots in new[] { secretSlots, handSlots, deckSlots })
            foreach (IPlayable entity in slots.Residual) residualIds.Add(entity.Id);

        return new WorldSample
        {
            HandSlots = handCards,
            DeckSlots = deckCards,
            SecretSlots = secretCards,
            DeckOrder = deckOrder,
            SecretOrder = secretOrder,
            HandOrder = handOrder,
            ArchetypeIndex = archetypeIndex,
            VersionIndex = versionIndex,
            Redrawn = provenanceRedrawn + secretsDealt + handDealt + deckDealt,
            ProvenanceRedrawn = provenanceRedrawn,
            Residual = residualIds.Count,
            KeepShort = keepShort,
            ResidualEntityIds = residualIds,
        };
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
        /// <summary>带来路、身份标记不在的：从真实池重抽（设计第 4 节），不占牌表的池。</summary>
        public readonly List<IPlayable> Provenance = new();
        /// <summary>没有来路、真牌不在候选牌表并集里、或定义换不动（Install 的排除清单）的：残差，留真牌（负责人定）。</summary>
        public readonly List<IPlayable> Residual = new();
        /// <summary>没有来路、真牌在候选牌表并集里的：从版本牌表的池发。</summary>
        public readonly List<IPlayable> Deal = new();

        public ZoneSlots(List<IPlayable> entities) => Entities = entities;
    }

    /// <summary>
    /// 三个暗区逐实体分类（设计第 6 节）：位置标记在的原槽留真牌，只有身份标记的走重排；来路不是开局的走重抽；
    /// 剩下没有来路的，定义换不动（英雄牌这类——HiddenZoneRules.DefinitionSwappable 的排除清单，换不动的槽
    /// 发出去只会被 Install 拒掉）或真牌不在候选牌表并集里的，是残差、留真牌；其余进发牌。真牌只在这里为
    /// 残差那一判读一次（设计第 8 节的边界），别处不读；类型的读取只为装填契约服务，不进世界、不进信念。
    /// </summary>
    private static ZoneSlots Classify(List<IPlayable> entities, HashSet<string> candidateUnion)
    {
        var slots = new ZoneSlots(entities);
        foreach (IPlayable entity in entities)
        {
            // 位置标记在就算位置已知，不看身份标记：引擎 Install 的契约是位置标记在的槽不许换牌、不许挪
        // （league-hidden-zones 钉住），采样器要是把这种槽发出去，每个世界都会被 Install 拒掉。
        // 设计里位置标记总跟身份标记一起设（spec 第 3 节），只有位置的标记现在没有布点会设。
        if (HiddenZoneRules.PositionKnownToOpponent(entity)) slots.KnownPosition.Add(entity);
            else if (HiddenZoneRules.KnownToOpponent(entity)) slots.KnownIdentity.Add(entity);
            else if (!HiddenZoneRules.ProvenanceOf(entity).IsOpening) slots.Provenance.Add(entity);
            else if (!HiddenZoneRules.DefinitionSwappable(entity.Card)
                || !candidateUnion.Contains(entity.Card.Id)) slots.Residual.Add(entity);
            else slots.Deal.Add(entity);
        }
        return slots;
    }

    /// <summary>
    /// 一个区的衍生牌重抽（设计第 4 节）：每张从来路标记的真实池里均匀抽一张——池由引擎的
    /// <see cref="ProvenancePools.PoolFor"/> 列（发现 = 引擎真实发现池，RandomCard = 同样的过滤器，
    /// FromHand/FromDeck = 那个区域当时的牌，Fixed = 那一张），采样器不多加条件；「均匀」是发到哪张的先验，
    /// 不是「对方挑了哪张」的。池列不出来（空）的槽退回留真牌——不进换牌表，槽留在原位；
    /// 奥秘区只收奥秘，区的组成不该被打破。返回重抽掉的实体数。
    /// </summary>
    private static int RedrawProvenance(ZoneSlots slots, bool secretsOnly, Game real,
        Dictionary<IPlayable, Card> newCard, SplitMix64 rng)
    {
        int redrawn = 0;
        foreach (IPlayable entity in slots.Provenance)
        {
            Provenance provenance = HiddenZoneRules.ProvenanceOf(entity);
            IReadOnlyList<Card> realPool = ProvenancePools.PoolFor(real, entity.Controller, provenance);
            Card card = PickRealPool(realPool, secretsOnly, rng);
            if (card != null)
            {
                newCard[entity] = card;
                redrawn++;
            }
        }
        return redrawn;
    }

    /// <summary>真实池里均匀抽一张；奥秘区只收奥秘；换不动定义的类型（HiddenZoneRules.DefinitionSwappable，
    /// Install 的排除清单——FromHand 这类池里会躺着英雄牌，发进槽只会把世界顶成作废）不在人选里；
    /// 池空给 null（调用方退回留真牌）。</summary>
    private static Card PickRealPool(IReadOnlyList<Card> realPool, bool secretsOnly, SplitMix64 rng)
    {
        List<Card> picks = realPool == null || realPool.Count == 0
            ? null
            : realPool.Where(card => HiddenZoneRules.DefinitionSwappable(card)
                && (!secretsOnly || card.IsSecret)).ToList();
        return picks == null || picks.Count == 0 ? null : picks[rng.Next(picks.Count)];
    }

    /// <summary>
    /// 牌库或奥秘的放法（设计第 3、6 节的「排」）：自由的实体——重抽了的、发到池牌的、只有身份标记的
    /// （它的牌留在实体上，靠换位散开）——随机排进自由的槽位；留真牌的槽（位置标记在的、残差、退回留的、
    /// 池空的重抽槽）原位不动。返回（新次序 = 实体下标的排列；每个实体的换牌，null = 不换）。
    /// 自由槽不足两个就不用重排，次序给 null（Install 跳过）。
    /// </summary>
    private static (int[] Order, Card[] Cards) PlaceHiddenZone(ZoneSlots slots,
        Dictionary<IPlayable, Card> newCard, SplitMix64 rng, bool strictPool)
    {
        List<IPlayable> entities = slots.Entities;
        var identity = new HashSet<IPlayable>(slots.KnownIdentity);
        var cards = new Card[entities.Count];
        var free = new List<int>();
        for (int i = 0; i < entities.Count; i++)
        {
            if (newCard.TryGetValue(entities[i], out Card card))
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
            Shuffle(free, rng);                          // 自由的实体随机排进自由的槽位
            for (int i = 0; i < positions.Count; i++) order[positions[i]] = free[i];
        }
        // 公开模式保留抽样值，避免用空槽泄露抽到的牌恰好等于原牌。
        for (int i = 0; i < entities.Count; i++)
            if (!strictPool && cards[i] != null && cards[i] == entities[i].Card) cards[i] = null;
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

    /// <summary>按权重抽一个下标；权重和 &gt; 0（调用方保证）。随机流只走 <see cref="SplitMix64"/>。</summary>
    private static int WeightedIndex(double[] weights, SplitMix64 rng)
    {
        double total = 0;
        foreach (double weight in weights) total += weight;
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
