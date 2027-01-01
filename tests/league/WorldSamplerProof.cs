using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 搜索抽世界的采样器按来源分配（REFACTOR A2；sim/league/WorldSampler.cs + WorldAccount.cs）：对手的暗牌按来源分——
// 已知的（硬币、身份标记）留真牌、生成牌从来路池重抽、其余从「版本牌表 − 公开的牌」无放回地发；公开证据扣账按实体只扣一次；
// 严格模式不读真牌、发不满抛结构化的 WorldUnsolvableException。这里钉住：
// ① 交接种子 9731102 / 9731201 / 9735005 / 9735006 上的真对局（strict-pool，tiny 模型）零安装失败、零回退、零无解，
//    开局的硬币按已知留真牌、起始牌表 30 张全部进池；② 对手暗牌任意重排（并集内换牌、生成牌换成同池的别的牌）后，
//    同种子逐槽抽到同一个世界、三百个种子的分布相同；③ 生成牌按来源抽：发现来的从发现池、写死的从那一张；
//    来路池不可用的（复制自己手牌的、池里没有能装进奥秘槽的牌）严格模式按版本牌表有放回抽一张、不占池，兼容模式留真牌；
//    生成牌不占牌表的池——没有这一条，手牌多了三张生成牌就每套版本都「池短」、整个决定无解（A2 要重现的故障形状）；
// ④ 已知牌只扣一次：墓地一张 + 身份标记在暗区一张，公开证据记 2 张；发出去的牌不超过版本里的重数；
// ⑤ 人工构造无解（没有候选行）抛 WorldUnsolvableException，带原因和账本；搜索每次尝试作废、策略回退、回退行带账本，
//    首项合法动作不标成搜索答案（访问数全 0、LastChosen -1），样本里整局记 SearchFallback；对手暗区比任何一套版本
//    都大的不再无解：发不满就作废会把高牌库原型整批拒收，池族的淘汰改为降级到池最大的尽力版本，差额按它自己的
//    牌表行有放回抽补（奥秘从该版本的奥秘清单），补出的牌允许与公开的重复，世界仍忠实于对方牌表、同种子逐槽相同，
//    账本带降级标记与降级槽数，搜索照常完成不回退；⑥ --world-audit 每个尝试一行账。
// 全部抽世界场景都开着 strict-pool（验收：不能关 strict-pool 过测）。检查信息用英文：有些 Windows 终端会把中文显示成乱码。
internal static class WorldSamplerProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string Shadow = "953d43b55ac7";
    private const string HostageMage = "81e003fdef1a";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-world-sampler")]
    internal static void Run()
    {
        string meta = DeckList.FindFile(MetaFile);
        Archetypes.Load(meta);
        var decks = DeckList.AllFromMetaFile(meta);
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        DeckList priest = decks.First(deck => deck.Id == Shadow);
        DeckList mage = DeckList.FromMetaFile(meta, HostageMage);
        OpeningAccounts(boarlock, priest);
        HandoverSeedsStayClean(boarlock, priest, Model());
        HiddenPermutationKeepsTheDistribution(boarlock);
        GeneratedCardsComeFromTheirSource(boarlock, mage);
        TransformedCardInDeckKeepsItsSource(boarlock);
        PublicCopiesDoNotSpendOpeningCards(boarlock);
        KnownCardsAreDeductedOnce(boarlock);
        UnsolvableIsStructuredAndIsolated(boarlock);
        AuditLinesPerAttempt(boarlock);
        Console.WriteLine("PASS league world sampler: slots are allocated by source (known kept, generated redrawn from their provenance pool,"
            + " the rest dealt without replacement from the version list minus public cards); the handover seeds 9731102/9731201/9735005/9735006"
            + " play strict-pool games with zero install failures, zero fallbacks and zero unsolvable worlds;"
            + " permuting the opponent's hidden cards leaves every seed's world and the sampling distribution unchanged;"
            + " generated cards never consume the version pool (the pool-short fault shape is reproduced and gone),"
            + " a known card is deducted once and no card exceeds its version multiplicity;"
            + " only a draw with no candidate rows throws WorldUnsolvableException with an account, voids every attempt, falls back with the"
            + " account in the reason line, leaves the visit counts at zero and marks the whole record SearchFallback; a public pool no version"
            + " covers degrades to the largest-pool version instead: the shortfall is filled with replacement from that version's own list,"
            + " the world stays faithful to the opponent's list, the same seed draws slot-identical, the search completes without a fallback"
            + " and the account carries the degraded flag; --world-audit logs one line per attempt");
    }

    private static string Model()
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        string model = Path.Combine(root, "tests", "league-tools", "data", "tiny-evaluator.onnx");
        Check(File.Exists(model), "the tiny evaluator fixture is in the tree (" + model + ")");
        return model;
    }

    /// <summary>开局换牌留全部之后、根方 10 费的第一个决定点：根方是先手，对手是后手（带硬币）。</summary>
    private static (Game Game, Controller Actor, List<PlayerTask> Legal) Decision(DeckList mine, DeckList theirs, int seed, int first = 1)
    {
        Game game = Runner.NewGame(new GameSpec(mine, theirs, seed, first));
        for (int i = 0; i < 3; i++)
        {
            if (game.Player1.Choice?.ChoiceType != ChoiceType.MULLIGAN && game.Player2.Choice?.ChoiceType != ChoiceType.MULLIGAN) break;
            List<PlayerTask> options = Runner.Legal(game);
            Check(Runner.Act(game, options.OfType<ChooseTask>().OrderByDescending(task => task.Choices.Count).First()),
                "the keep-all mulligan is accepted by the engine");
        }
        List<PlayerTask> legal = Runner.Legal(game);
        Controller actor = legal[0].Controller;
        MechanicProof.Mana(actor, 10);
        legal = Runner.Legal(game);
        Check(legal.Count > 1, $"the decision point has more than one legal action ({legal.Count})");
        return (game, actor, legal);
    }

    private static Controller Other(Game game, Controller player) =>
        game.Player1.PlayerId == player.PlayerId ? game.Player2 : game.Player1;

    private static float[] UniformBelief(Controller them)
    {
        int count = Archetypes.ForClass(them.Hero.Card.Class).Count;
        var belief = new float[Observation.MaxCandidates];
        for (int i = 0; i < count && i < belief.Length; i++) belief[i] = 1f / count;
        return belief;
    }

    private static float[] OneHotBelief(Controller them, int row)
    {
        var belief = new float[Observation.MaxCandidates];
        if (row >= 0 && row < belief.Length) belief[row] = 1;
        return belief;
    }

    private static int RowOf(Controller them, string archetypeName)
    {
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);
        for (int i = 0; i < candidates.Count; i++)
            if (candidates[i].Name == archetypeName) return i;
        return -1;
    }

    /// <summary>引擎装载得了、定义又换得动的牌；装载不了抛 KeyNotFoundException（Cards.FromId 对没有的 ID）。</summary>
    private static bool Loads(string id)
    {
        try { return HiddenZoneRules.DefinitionSwappable(Cards.FromId(id)); }
        catch (KeyNotFoundException) { return false; }
    }

    private static string Row(Card[] cards) => cards == null ? "-" : string.Join("/", cards.Select(card => card?.Id ?? "-"));

    /// <summary>两个世界逐槽相同：三个区每槽的卡牌 ID、三个次序、原型和版本。</summary>
    private static bool SameWorld(WorldSample a, WorldSample b) =>
        a.ArchetypeIndex == b.ArchetypeIndex && a.VersionIndex == b.VersionIndex
        && Row(a.HandSlots) == Row(b.HandSlots) && Row(a.DeckSlots) == Row(b.DeckSlots) && Row(a.SecretSlots) == Row(b.SecretSlots)
        && (a.HandOrder == null) == (b.HandOrder == null) && (a.DeckOrder == null) == (b.DeckOrder == null)
        && (a.SecretOrder == null) == (b.SecretOrder == null)
        && (a.HandOrder == null || a.HandOrder.SequenceEqual(b.HandOrder))
        && (a.DeckOrder == null || a.DeckOrder.SequenceEqual(b.DeckOrder))
        && (a.SecretOrder == null || a.SecretOrder.SequenceEqual(b.SecretOrder));

    /// <summary>一个世界装进副本不抛、根方三个区没动（采样器和装填端的合同）。</summary>
    private static void Installs(Game game, Controller them, WorldSample sample, ulong seed)
    {
        Game world = game.CloneForSimulation((long)seed);
        Controller cloneThem = world.Player1.PlayerId == them.PlayerId ? world.Player1 : world.Player2;
        HiddenZoneRules.Install(world, cloneThem, sample);
        Check(world.IdEntityDic.Count >= game.IdEntityDic.Count, "the installed clone keeps every entity");
    }

    /// <summary>直接在真局面上换对手一张手牌的定义（实体、区、位置不动，来路标记不动）：造场景用，不改变暗区的张数。</summary>
    private static void SwapHand(Game game, Controller them, int slot, Card card)
    {
        var hand = new Card[them.HandZone.Count];
        hand[slot] = card;
        HiddenZoneRules.Install(game, them, Bare(hand, null));
    }

    /// <summary>同上，换对手牌库里一张的定义（区里的次序 0 是哪张都行，只看定义）。</summary>
    private static void SwapDeck(Game game, Controller them, int slot, Card card)
    {
        var deck = new Card[them.DeckZone.Count];
        deck[slot] = card;
        HiddenZoneRules.Install(game, them, Bare(null, deck));
    }

    /// <summary>只有换牌、没有重排的世界（装填端对 null 的槽和次序都跳过）。</summary>
    private static WorldSample Bare(Card[] hand, Card[] deck) => new()
    {
        HandSlots = hand, DeckSlots = deck, SecretSlots = null, DeckOrder = null, SecretOrder = null,
        ArchetypeIndex = 0, VersionIndex = 0, Redrawn = 0, ProvenanceRedrawn = 0, Residual = 0, KeepShort = 0,
        ResidualEntityIds = Array.Empty<int>(),
    };

    /// <summary>往对手手里放一张带来路的牌（生成牌的形状；来路的布点本身由 league-provenance 钉）。</summary>
    private static IPlayable AddGenerated(Controller them, string id, Provenance provenance)
    {
        IPlayable card = Entity.FromCard(them, Cards.FromId(id));
        Generic.AddHandPhase(them, card);
        HiddenZoneRules.SetProvenance(card, provenance);
        return card;
    }

    /// <summary>对手手里第一张没有标记的开局牌所在的下标（区里的次序，和 WorldSample.HandSlots 同序）。</summary>
    private static int OpenHandSlot(Controller them)
    {
        IPlayable[] hand = them.HandZone.ToArray();
        return Array.FindIndex(hand, entity => HiddenZoneRules.ProvenanceOf(entity).IsOpening && !HiddenZoneRules.KnownToOpponent(entity));
    }

    // ---- ① 开局的账：后手的硬币按已知留真牌，起始牌表 30 张全部进池，公开证据为空 ----
    private static void OpeningAccounts(DeckList boarlock, DeckList priest)
    {
        foreach (var (first, second, seed, firstPlayer) in new[] { (priest, boarlock, 9731102, 2), (boarlock, priest, 9731201, 1) })
        {
            Game game = Runner.NewGame(new GameSpec(first, second, seed, firstPlayer));
            // 两边换牌直接走 game.Process：Runner.Act 在两边换完之后调 MainBegin 开局，状态机一路走到第一回合的行动阶段，
            // 先手已经抽了回合开始的那一张（手牌 4、牌库 26）。「先手 3 张」是换牌之后、开局之前的事实，这一段要在那个时点看。
            for (int i = 0; i < 2; i++)
                Check(game.Process(Runner.Legal(game).OfType<ChooseTask>().OrderByDescending(t => t.Choices.Count).First()), "keep the opening hand");
            Check(game.Step == Step.BEGIN_MULLIGAN && game.Player1.MulliganState == Mulligan.DONE && game.Player2.MulliganState == Mulligan.DONE,
                $"seed {seed}: both mulligans are done and the game has not begun yet");
            Controller opener = game.FirstPlayer, them = opener.Opponent;
            Check(them.HandZone.Count == 5 && them.DeckZone.Count == 26 && opener.HandZone.Count == 3 && opener.DeckZone.Count == 27,
                $"seed {seed}: the second player holds four cards and the coin, the first player three cards"
                + $" (second {them.HandZone.Count}/{them.DeckZone.Count}, first {opener.HandZone.Count}/{opener.DeckZone.Count})");
            WorldSample sample = WorldSampler.Sample(game, them, null, null, 7, strictPool: true, out WorldAccount account);
            Check(sample.Redrawn == 30 && sample.KeepShort == 0 && sample.Residual == 0 && Row(sample.HandSlots).Split('/').Count(id => id == "-") == 1,
                $"seed {seed}: the opening deals all and only the 30 starting cards, the coin slot stays ({sample.Redrawn} redrawn)");
            Check(account.Hand.KnownIdentity == 1 && account.Hand.KnownPosition == 0 && account.Hand.Provenance == 0 && account.Hand.Residual == 0
                && account.Hand.Deal == 4 && account.Deck.Deal == 26 && account.Deck.Known == 0 && account.Secret.Deal == 0,
                $"seed {seed}: the second player's coin is the one known slot, 4 hand and 26 deck slots are dealt ({account.Summary()})");
            // 硬币带身份标记，按账本的口径它就是公开证据（和 ④ 里身份标记在暗区的牌同一算法）；它不是牌表里的牌，所以一张也不扣。
            Check(account.PublicDeductions.Count == 1 && account.PublicDeductions[0] == ("GAME_005", 1) && account.Deducted == 0
                && account.Drops.Count == 0 && account.Failure == null,
                $"seed {seed}: the coin is the only public evidence at the opening, nothing is deducted from the version list, no drop ({account.Summary()})");
            Check(account.VersionSize == 30 && account.PoolSize == 30 && account.Unswappable == 0 && account.VersionIndex >= 0,
                $"seed {seed}: the chosen version list holds 30 cards and all of them load into the pool ({account.Summary()})");
            Check(account.Demand == 30 && account.PoolSize >= account.Demand, $"seed {seed}: the pool covers the demand ({account.Summary()})");
            // 先手没有硬币：3 张手牌 + 27 张牌库全发，公开证据为空。
            WorldSample ours = WorldSampler.Sample(game, opener, null, null, 7, strictPool: true, out WorldAccount oursAccount);
            Check(oursAccount.Hand.Known == 0 && oursAccount.Hand.Deal == 3 && oursAccount.Deck.Deal == 27 && ours.Redrawn == 30
                && oursAccount.PublicDeductions.Count == 0 && oursAccount.Deducted == 0,
                $"seed {seed}: the first player's hand has no known slot and the opening holds no public evidence ({oursAccount.Summary()})");
            Console.WriteLine($"world sampler opening seed {seed}: second player [{account.Summary()}] first player [{oursAccount.Summary()}]");
        }
    }

    // ---- ① 交接种子上的真对局：strict-pool、tiny 模型、两边都是搜索；零安装失败、零回退、零无解、零作废 ----
    private static void HandoverSeedsStayClean(DeckList boarlock, DeckList priest, string model)
    {
        var specs = new[]
        {
            (Deck1: priest, Deck2: boarlock, Seed: 9731102, First: 2),
            (Deck1: boarlock, Deck2: priest, Seed: 9731201, First: 1),
            (Deck1: priest, Deck2: boarlock, Seed: 9735005, First: 1),
            (Deck1: boarlock, Deck2: priest, Seed: 9735006, First: 2),
        };
        const int simulations = 8;
        foreach (var (deck1, deck2, seed, first) in specs)
        {
            Game game = Runner.NewGame(new GameSpec(deck1, deck2, seed, first));
            var seats = new[]
            {
                new MctsPolicy(new OnnxEvaluator(model), seed * 7919 + 1, simulations) { StrictPool = true },
                new MctsPolicy(new OnnxEvaluator(model), seed * 7919 + 2, simulations) { StrictPool = true },
            };
            var seen = new HashSet<WorldAccount>();
            var drops = new Dictionary<string, int>(StringComparer.Ordinal);
            long known = 0, provenance = 0, residual = 0, dealt = 0;
            int accounts = 0;
            void Collect(Game g, PlayerTask task, int step)
            {
                foreach (MctsPolicy seat in seats)
                {
                    WorldAccount account = seat.LastWorldAccount;
                    if (account == null || !seen.Add(account)) continue;
                    accounts++;
                    known += account.Secret.Known + account.Hand.Known + account.Deck.Known;
                    provenance += account.Secret.Provenance + account.Hand.Provenance + account.Deck.Provenance;
                    residual += account.Secret.Residual + account.Hand.Residual + account.Deck.Residual;
                    dealt += account.Secret.Deal + account.Hand.Deal + account.Deck.Deal;
                    if (seat.LastWorldDrops != null)
                        foreach (string drop in seat.LastWorldDrops.Split(';'))
                            drops[drop] = drops.GetValueOrDefault(drop) + 1;
                }
            }
            GameResult result = Runner.Play(game, seats[0], seats[1], afterStep: Collect, maxActions: 100);
            int decisions = seats.Sum(seat => seat.Decisions), worlds = seats.Sum(seat => seat.WorldsSampled),
                visits = (int)seats.Sum(seat => seat.SumRootVisits);
            string faults = string.Join(" | ", seats.Select(seat => string.Join(",", seat.FaultKinds.Select(pair => pair.Key + "x" + pair.Value))));
            Check(decisions > 4, $"seed {seed}: the game reached searchable decisions ({decisions} decisions, {result.Actions} actions)");
            Check(seats.All(seat => seat.InstallFailures == 0 && seat.SampleFailures == 0 && seat.WorldUnsolvable == 0 && seat.VoidSimulations == 0
                && seat.InternalFaults == 0 && seat.Fallbacks == 0 && seat.WorldUnsolvedDecisions == 0 && seat.FaultKinds.Count == 0),
                $"seed {seed}: zero install failures, zero sample failures, zero unsolvable worlds, zero voided simulations, zero fallbacks (faults [{faults}];"
                + $" unsolvable {seats.Sum(seat => seat.WorldUnsolvable)}, fallbacks {seats.Sum(seat => seat.Fallbacks)})");
            Check(worlds == visits && visits == decisions * simulations,
                $"seed {seed}: every simulation sampled and installed a world ({worlds} worlds, {visits} root visits, {decisions} × {simulations})");
            Check(seats.All(seat => seat.KeepShort == 0 && seat.ResidualKept == 0),
                $"seed {seed}: strict worlds are never short and keep no residual ({seats.Sum(seat => seat.KeepShort)} / {seats.Sum(seat => seat.ResidualKept)})");
            Check(accounts > 0 && seen.All(account => account.Failure == null && account.StrictPool && (account.VersionIndex < 0
                || account.VersionSize == account.Deducted + account.Unswappable + account.PoolSize)
                && account.PoolSize >= account.Demand),
                $"seed {seed}: every decision's account balances (version size = deducted + unswappable + pool, pool ≥ demand; {accounts} accounts)");
            Console.WriteLine($"world sampler seed {seed}: {decisions} decisions, {worlds} worlds, slots known {known} / provenance {provenance}"
                + $" / residual {residual} / dealt {dealt}, drops {(drops.Count == 0 ? "none" : string.Join("; ", drops.OrderBy(pair => pair.Key).Select(pair => pair.Key + "x" + pair.Value)))};"
                + $" last account [{seats[0].LastWorldAccount?.Summary() ?? "-"}]");
        }
    }

    // ---- ② 对手暗牌重排后同公开证据同种子得同一采样分布（strict-pool）----
    // 并集内的手牌循环换位、牌库前两张互换、第三张换成并集里的牌；对手手里一张发现来的生成牌（同样的来路、不同的真牌）。
    // 公开证据（根方的观察编码）一字不差；300 个种子逐槽相同，原型/版本和首槽的分布相同。
    private static void HiddenPermutationKeepsTheDistribution(DeckList boarlock)
    {
        (Game a, Controller actorA, List<PlayerTask> legalA) = Decision(boarlock, boarlock, 9731102);
        (Game b, Controller actorB, List<PlayerTask> legalB) = Decision(boarlock, boarlock, 9731102);
        Controller themA = Other(a, actorA), themB = Other(b, actorB);
        Check(themA.HandZone.Count == themB.HandZone.Count && themA.DeckZone.Count == themB.DeckZone.Count,
            "the two games start from the same position");
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(themB.Hero.Card.Class);
        var union = new HashSet<string>(candidates.SelectMany(entry => entry.CardIds), StringComparer.Ordinal);
        IPlayable[] hand = themB.HandZone.ToArray();
        var movable = hand.Where(entity => HiddenZoneRules.ProvenanceOf(entity).IsOpening && !HiddenZoneRules.KnownToOpponent(entity)
            && union.Contains(entity.Card.Id)).ToList();
        Check(movable.Count >= 2, $"the scenario needs two union cards in the opponent's hand ({movable.Count})");
        Card[] defs = movable.Select(entity => entity.Card).ToArray();
        var handSlots = new Card[hand.Length];
        for (int i = 0; i < movable.Count; i++)
            handSlots[hand.IndexOf(movable[i])] = defs[(i + 1) % movable.Count];
        IPlayable[] deck = themB.DeckZone.ToArray();
        var deckSlots = new Card[deck.Length];
        deckSlots[0] = deck[1].Card;
        deckSlots[1] = deck[0].Card;
        deckSlots[2] = defs[0];
        HiddenZoneRules.Install(b, themB, new WorldSample
        {
            HandSlots = handSlots, DeckSlots = deckSlots, SecretSlots = null, DeckOrder = null, SecretOrder = null,
            ArchetypeIndex = 0, VersionIndex = 0, Redrawn = 0, ProvenanceRedrawn = 0, Residual = 0, KeepShort = 0,
            ResidualEntityIds = Array.Empty<int>(),
        });
        // 发现来的生成牌：同样的来路（发现者的本职业可达面），真牌不同——两边各放一张，公开证据不变。
        Provenance discover = new Provenance(ProvenanceKind.Discover, 0);
        List<Card> pool = ProvenancePools.PoolFor(a, themA, discover).Where(HiddenZoneRules.DefinitionSwappable).ToList();
        Check(pool.Count >= 2, $"the discover pool offers at least two cards ({pool.Count})");
        AddGenerated(themA, pool[0].Id, discover);
        AddGenerated(themB, pool[pool.Count - 1].Id, discover);
        Check(Observation.Build(a, actorA, legalA).Bytes().SequenceEqual(Observation.Build(b, actorB, legalB).Bytes()),
            "the root's observation is byte-identical after permuting the opponent's hidden cards");
        float[] belief = UniformBelief(themA);
        var archetypesA = new Dictionary<int, int>();
        var archetypesB = new Dictionary<int, int>();
        var versionsA = new Dictionary<int, int>();
        var versionsB = new Dictionary<int, int>();
        var firstHandA = new Dictionary<string, int>(StringComparer.Ordinal);
        var firstHandB = new Dictionary<string, int>(StringComparer.Ordinal);
        int provenanceSlots = 0, same = 0;
        for (ulong seed = 1; seed <= 300; seed++)
        {
            WorldSample one = WorldSampler.Sample(a, themA, belief, null, seed, strictPool: true, out WorldAccount accountA);
            WorldSample two = WorldSampler.Sample(b, themB, belief, null, seed, strictPool: true, out WorldAccount accountB);
            if (SameWorld(one, two) && accountA.Summary() == accountB.Summary()) same++;
            archetypesA[one.ArchetypeIndex] = archetypesA.GetValueOrDefault(one.ArchetypeIndex) + 1;
            archetypesB[two.ArchetypeIndex] = archetypesB.GetValueOrDefault(two.ArchetypeIndex) + 1;
            versionsA[one.VersionIndex] = versionsA.GetValueOrDefault(one.VersionIndex) + 1;
            versionsB[two.VersionIndex] = versionsB.GetValueOrDefault(two.VersionIndex) + 1;
            string first = one.HandSlots[0]?.Id ?? "-", firstB = two.HandSlots[0]?.Id ?? "-";
            firstHandA[first] = firstHandA.GetValueOrDefault(first) + 1;
            firstHandB[firstB] = firstHandB.GetValueOrDefault(firstB) + 1;
            provenanceSlots += accountA.Hand.Provenance;
            Check(accountA.Failure == null && accountB.Failure == null, $"seed {seed}: both draws are solvable ({accountA.Summary()} / {accountB.Summary()})");
        }
        Check(same == 300, $"permuting the opponent's hidden cards leaves every seed's world unchanged ({same} of 300)");
        Check(archetypesA.Count == archetypesB.Count && archetypesA.All(pair => archetypesB.GetValueOrDefault(pair.Key) == pair.Value)
            && versionsA.Count == versionsB.Count && versionsA.All(pair => versionsB.GetValueOrDefault(pair.Key) == pair.Value)
            && firstHandA.Count == firstHandB.Count && firstHandA.All(pair => firstHandB.GetValueOrDefault(pair.Key) == pair.Value),
            $"the archetype, version and first-slot distributions match over 300 seeds ({string.Join(", ", firstHandA.OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value))})");
        Check(provenanceSlots == 300 && firstHandA.Count > 1,
            $"the generated card is a provenance slot in every world and the dealt hand varies ({provenanceSlots} provenance slots, {firstHandA.Count} distinct first cards)");
    }

    // ---- ③ 按来源分配：生成牌从来路池重抽、不占牌表的池；来路池不可用的按牌表有放回抽（严格）/ 留真牌（兼容）----
    private static void GeneratedCardsComeFromTheirSource(DeckList boarlock, DeckList mage)
    {
        (Game game, Controller actor, List<PlayerTask> _) = Decision(boarlock, boarlock, 11);
        Controller them = Other(game, actor);
        int row = RowOf(them, boarlock.Archetype);
        Check(row >= 0, "the boarlock archetype is a candidate of the opponent's class");
        float[] belief = OneHotBelief(them, row);
        WorldSampler.Sample(game, them, belief, null, 5, strictPool: true, out WorldAccount before);
        Check(before.Hand.Provenance == 0 && before.PoolSize >= before.Demand,
            $"the opening hand holds no generated card and the pool covers the demand ({before.Summary()})");

        // 三张生成牌：发现来的（池 = 发现者的本职业可达面）、写死的一张、复制自己手牌的（池 = 对方自己的手牌，根方看不见）。
        Provenance discover = new Provenance(ProvenanceKind.Discover, 0);
        List<Card> discoverPool = ProvenancePools.PoolFor(game, them, discover).Where(HiddenZoneRules.DefinitionSwappable).ToList();
        Check(discoverPool.Count >= 2, $"the discover pool offers choices ({discoverPool.Count})");
        Card fixedCard = Cards.FromId("CS2_168");
        AddGenerated(them, discoverPool[^1].Id, discover);
        AddGenerated(them, "CS2_029", new Provenance(ProvenanceKind.Fixed, fixedCard.AssetId));
        IPlayable fromHand = AddGenerated(them, "CS2_023", new Provenance(ProvenanceKind.FromHand));
        Check(them.HandZone.Count == before.Hand.Known + before.Hand.Deal + 3, "three generated cards joined the hand");
        WorldSample sample = WorldSampler.Sample(game, them, belief, null, 5, strictPool: true, out WorldAccount account);
        Check(account.Hand.Provenance == 3 && account.Hand.Deal == before.Hand.Deal && account.Hand.Known == before.Hand.Known
            && account.Hand.Residual == 0 && account.ProvenanceRedrawn == 2 && account.ProvenanceFallback == 1,
            $"three generated cards are provenance slots: two redraw from their pools, the own-hand copy (private pool) is drawn with replacement from the version list ({account.Summary()})");
        Check(account.Demand == before.Demand && account.PoolSize >= account.Demand && account.Failure == null && sample.KeepShort == 0 && sample.Residual == 0,
            $"generated cards do not consume the version pool: the demand is unchanged ({account.Summary()})");
        Check(before.Demand + 3 > before.PoolSize,
            $"without allocation by source the three generated cards would have made every version pool short ({before.Demand} + 3 > {before.PoolSize})");
        int discoverSlot = them.HandZone.Count - 3, fixedSlot = them.HandZone.Count - 2, copySlot = them.HandZone.ToArray().IndexOf(fromHand);
        Check(sample.HandSlots[discoverSlot] != null && discoverPool.Any(card => card.Id == sample.HandSlots[discoverSlot].Id),
            $"the discovered slot holds a card from the discover pool ({sample.HandSlots[discoverSlot]?.Id})");
        Check(sample.HandSlots[fixedSlot]?.Id == "CS2_168", $"the fixed-provenance card redraws as that one card ({sample.HandSlots[fixedSlot]?.Id})");
        var versionCards = new HashSet<string>(Archetypes.VersionLists(account.ArchetypeIndex)[account.VersionIndex].Cards.Select(r => r.Id), StringComparer.Ordinal);
        Check(sample.HandSlots[copySlot] != null && versionCards.Contains(sample.HandSlots[copySlot].Id),
            $"the own-hand copy slot is drawn from the version list, not from the opponent's own hand ({sample.HandSlots[copySlot]?.Id})");
        Installs(game, them, sample, 5);

        // 逐种子：重抽的始终在来路池里、有放回抽的始终在版本牌表里、不带放回发出的槽恰等于需求且不超过版本的重数（扣账在 ④ 另核）。
        for (ulong seed = 6; seed < 70; seed++)
        {
            WorldSample draw = WorldSampler.Sample(game, them, belief, null, seed, strictPool: true, out WorldAccount acc);
            Check(acc.Hand.Provenance == 3 && acc.ProvenanceRedrawn == 2 && acc.ProvenanceFallback == 1 && acc.Failure == null && draw.KeepShort == 0 && draw.Residual == 0,
                $"seed {seed}: the account is stable across seeds ({acc.Summary()})");
            Check(draw.HandSlots[discoverSlot] != null && discoverPool.Any(card => card.Id == draw.HandSlots[discoverSlot].Id)
                && draw.HandSlots[fixedSlot]?.Id == "CS2_168" && draw.HandSlots[copySlot] != null,
                $"seed {seed}: provenance slots stay inside their pools");
            var chosen = Archetypes.VersionLists(acc.ArchetypeIndex)[acc.VersionIndex];
            var chosenCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var r in chosen.Cards) chosenCounts[r.Id] = chosenCounts.GetValueOrDefault(r.Id) + r.Count;
            Card[] withoutReplacement = draw.HandSlots.Where((card, i) => card != null && i != discoverSlot && i != fixedSlot && i != copySlot)
                .Concat(draw.DeckSlots).Concat(draw.SecretSlots).Where(card => card != null).ToArray();
            var dealtCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Card card in withoutReplacement) dealtCounts[card.Id] = dealtCounts.GetValueOrDefault(card.Id) + 1;
            Check(withoutReplacement.Length == acc.Demand && dealtCounts.All(pair => pair.Value <= chosenCounts.GetValueOrDefault(pair.Key)),
                $"seed {seed}: the without-replacement slots are exactly the demand and no card exceeds its version multiplicity ({withoutReplacement.Length} slots; {string.Join(",", dealtCounts.Where(pair => pair.Value > 1).Select(pair => pair.Key + "=" + pair.Value))})");
        }
        // 兼容模式照旧：三张生成牌都从真实来路池重抽（复制自己手牌的那种读的是对方真实手牌——那是 --allow-private-pool 的口径）。
        IReadOnlyList<string> list = boarlock.Cards.Select(card => card.Id).ToList();
        WorldSample legacy = WorldSampler.Sample(game, them, belief, list, 5, false, out WorldAccount legacyAccount);
        Check(!legacyAccount.StrictPool && legacyAccount.Hand.Provenance == 3 && legacyAccount.ProvenanceFallback == 0 && legacy.ProvenanceRedrawn == 3,
            $"compat mode redraws every generated card from its real pool, the own-hand copy included ({legacyAccount.Summary()})");

        // 奥秘区的来路（带奥秘的牌表：人质法师）：开局来的奥秘从牌表的奥秘发；随机卡牌来路（池过滤出奥秘）从池里的奥秘重抽；
        // 来路池里没有奥秘（写死一张随从）严格模式按牌表的奥秘有放回抽、兼容模式留真牌。
        (Game mageGame, Controller mageActor, List<PlayerTask> _) = Decision(mage, mage, 11);
        Controller mageThem = Other(mageGame, mageActor);
        int mageRow = RowOf(mageThem, mage.Archetype);
        Check(mageRow >= 0, "the mage archetype is a candidate of its own class");
        Check(Runner.Act(mageGame, EndTurnTask.Any(mageActor)), "the actor ends the turn");
        int open = OpenHandSlot(mageThem);
        Check(open >= 0, "the opponent holds an unknown opening card to turn into the secret");
        SwapHand(mageGame, mageThem, open, Cards.FromId("MAW_006"));
        MechanicProof.Mana(mageThem, 10);
        PlayFor(mageGame, mageThem, "MAW_006");
        Check(mageThem.SecretZone.Count == 1, "the secret sits in the secret zone");
        Spell plain = HiddenZoneRules.InstallableSecretSlots(mageThem.SecretZone)[0];
        Check(HiddenZoneRules.ProvenanceOf(plain).IsOpening, "a played secret keeps its opening provenance");
        float[] mageBelief = OneHotBelief(mageThem, mageRow);
        WorldSample withSecret = WorldSampler.Sample(mageGame, mageThem, mageBelief, null, 9, strictPool: true, out WorldAccount secretAccount);
        Check(secretAccount.Secret.Deal == 1 && secretAccount.Secret.Provenance == 0 && secretAccount.PoolSize >= secretAccount.Demand
            && withSecret.SecretSlots[0] != null && withSecret.SecretSlots[0].IsSecret,
            $"an opening secret is dealt a secret from the version pool ({withSecret.SecretSlots[0]?.Id}; {secretAccount.Summary()})");
        var versions = Archetypes.VersionLists(secretAccount.ArchetypeIndex);
        var versionSecrets = new HashSet<string>(versions[secretAccount.VersionIndex].Cards.Where(r => Loads(r.Id) && Cards.FromId(r.Id).IsSecret).Select(r => r.Id), StringComparer.Ordinal);
        Check(versionSecrets.Count >= 1 && versionSecrets.Contains(withSecret.SecretSlots[0].Id),
            $"the dealt secret belongs to the chosen version list ({withSecret.SecretSlots[0]?.Id}; version secrets {string.Join("/", versionSecrets)})");
        Installs(mageGame, mageThem, withSecret, 9);

        var spellPool = new Provenance(ProvenanceKind.RandomCard, 0, ((int)CardType.SPELL & 0xFF) | (((int)CardClass.MAGE & 0xFF) << 8), 0);
        HiddenZoneRules.SetProvenance(plain, spellPool);
        List<Card> mageSecrets = ProvenancePools.PoolFor(mageGame, mageThem, spellPool).Where(c => HiddenZoneRules.DefinitionSwappable(c) && c.IsSecret).ToList();
        Check(mageSecrets.Count >= 1, $"the random-card pool filters down to secrets ({mageSecrets.Count})");
        WorldSample generated = WorldSampler.Sample(mageGame, mageThem, mageBelief, null, 9, strictPool: true, out WorldAccount generatedAccount);
        Check(generatedAccount.Secret.Provenance == 1 && generatedAccount.Secret.Deal == 0 && generatedAccount.ProvenanceFallback == 0
            && generated.SecretSlots[0] != null && mageSecrets.Any(c => c.Id == generated.SecretSlots[0].Id),
            $"a generated secret redraws inside its provenance pool's secrets ({generated.SecretSlots[0]?.Id}; {generatedAccount.Summary()})");
        Installs(mageGame, mageThem, generated, 9);

        HiddenZoneRules.SetProvenance(plain, new Provenance(ProvenanceKind.Fixed, fixedCard.AssetId));
        WorldSample fallback = WorldSampler.Sample(mageGame, mageThem, mageBelief, null, 9, strictPool: true, out WorldAccount fallbackAccount);
        Check(fallbackAccount.Secret.Provenance == 1 && fallbackAccount.Secret.Deal == 0 && fallbackAccount.ProvenanceFallback == 1
            && fallback.SecretSlots[0] != null && fallback.SecretSlots[0].IsSecret && fallback.SecretSlots[0].Id != "CS2_168"
            && versionSecrets.Contains(fallback.SecretSlots[0].Id),
            $"a secret whose provenance pool holds no secret is drawn with replacement from the version's secrets ({fallback.SecretSlots[0]?.Id}; {fallbackAccount.Summary()})");
        Installs(mageGame, mageThem, fallback, 9);

        IReadOnlyList<string> mageList = mage.Cards.Select(card => card.Id).ToList();
        WorldSample legacyEmpty = WorldSampler.Sample(mageGame, mageThem, mageBelief, mageList, 9, false, out WorldAccount legacyEmptyAccount);
        Check(!legacyEmptyAccount.StrictPool && legacyEmptyAccount.Secret.Provenance == 1 && legacyEmptyAccount.ProvenanceFallback == 0 && legacyEmpty.SecretSlots[0] == null,
            $"compat mode keeps the true card when the provenance pool is empty ({legacyEmptyAccount.Summary()})");
        HiddenZoneRules.SetProvenance(plain, spellPool);
        WorldSample legacySecret = WorldSampler.Sample(mageGame, mageThem, mageBelief, mageList, 9, false, out WorldAccount legacySecretAccount);
        Check(legacySecretAccount.Secret.Provenance == 1 && legacySecretAccount.ProvenanceRedrawn == 1 && legacySecret.SecretSlots[0] != null
            && mageSecrets.Any(c => c.Id == legacySecret.SecretSlots[0].Id),
            $"compat mode redraws a generated secret from its real pool ({legacySecret.SecretSlots[0]?.Id}; {legacySecretAccount.Summary()})");
    }

    private static void TransformedCardInDeckKeepsItsSource(DeckList boarlock)
    {
        (Game game, Controller actor, List<PlayerTask> _) = Decision(boarlock, boarlock, 11);
        Controller them = Other(game, actor);
        float[] belief = OneHotBelief(them, RowOf(them, boarlock.Archetype));
        WorldSampler.Sample(game, them, belief, null, 5, strictPool: true, out WorldAccount before);

        // 来源本身也在一费桶里。真实变形和世界重抽都须排除它，不能拿变形后的定义当固定来路。
        IPlayable source = Entity.FromCard(them, Cards.FromId("SW_075"));
        Card wisp = Cards.FromId("CS2_231");
        IPlayable target = AddGenerated(them, wisp.Id, new Provenance(ProvenanceKind.Fixed, wisp.AssetId));
        Check(new TransformMinionTask(EntityType.TARGET, 1).Process(game, them, source, target, new TaskStack())
            == TaskState.COMPLETE, "the hand transform completes");
        IPlayable changed = them.HandZone.Single(card => card.Id == target.Id);
        them.DeckZone.Add(them.HandZone.Remove(changed), -1);
        int slot = Array.FindIndex(them.DeckZone.ToArray(), card => card.Id == changed.Id);
        Provenance origin = HiddenZoneRules.ProvenanceOf(changed);
        Check(slot >= 0 && origin.Kind == ProvenanceKind.Transform && origin.P1 == 1 && origin.P2 == source.Card.AssetId,
            "the shuffled card carries the cost bucket and the excluded source");

        var seen = new HashSet<string>();
        for (ulong seed = 1; seed <= 32; seed++)
        {
            WorldSample draw = WorldSampler.Sample(game, them, belief, null, seed, strictPool: true, out WorldAccount account);
            Check(account.Deck.Provenance == 1 && account.ProvenanceRedrawn == 1 && account.ProvenanceFallback == 0
                && account.Demand == before.Demand && !account.Degraded,
                $"seed {seed}: the transformed deck card redraws outside the opening pool ({account.Summary()})");
            Card pick = draw.DeckSlots[slot];
            Check(pick != null && pick.Type == CardType.MINION && pick.Cost == 1 && !pick.IsSameCardAs(source.Card),
                $"seed {seed}: the transform redraw is a different one-cost minion ({pick?.Id})");
            seen.Add(pick.Id);
            Game world = game.CloneForSimulation((long)seed);
            Controller clone = world.Player1.PlayerId == them.PlayerId ? world.Player1 : world.Player2;
            HiddenZoneRules.Install(world, clone, draw);
            IPlayable installed = clone.DeckZone.Single(card => card.Id == changed.Id);
            Check(installed.Card.Id == pick.Id && HiddenZoneRules.ProvenanceOf(installed).Equals(origin),
                $"seed {seed}: the installed entity keeps its transform source after deck reordering");
        }
        Check(seen.Count > 1, "the transformed card is resampled instead of keeping the real hidden definition");
    }

    // ---- ④ 已知牌只扣一次；公开的牌按重数扣；发出去的不超过版本的重数 ----
    private static void PublicCopiesDoNotSpendOpeningCards(DeckList boarlock)
    {
        (Game game, Controller actor, List<PlayerTask> _) = Decision(boarlock, boarlock, 11);
        Controller them = Other(game, actor);
        Check(Runner.Act(game, EndTurnTask.Any(actor)), "the opponent can play a generated spell");
        MechanicProof.Mana(them, 10);
        Card spell = Cards.FromId("ICC_041");
        int slot = OpenHandSlot(them);
        SwapHand(game, them, slot, spell);
        IPlayable original = them.HandZone.ToArray()[slot];
        HiddenZoneRules.SetKnownToOpponent(original);
        IPlayable known = Generic.Copy(them, them.Hero, original, Zone.HAND);
        HiddenZoneRules.SetKnownToOpponent(known);
        IPlayable positioned = Generic.Copy(them, them.Hero, original, Zone.HAND);
        HiddenZoneRules.SetPositionKnownToOpponent(positioned);

        // 另一张复制牌打出后同时出现在历史和墓地。同名实体里只有原件来自起始牌表。
        SwapDeck(game, them, 0, spell);
        IPlayable cast = Generic.Copy(them, them.Hero, them.DeckZone.First(), Zone.HAND);
        float[] belief = OneHotBelief(them, RowOf(them, boarlock.Archetype));
        WorldSampler.Sample(game, them, belief, null, 5, strictPool: true, out WorldAccount hidden);
        Check(hidden.Hand.Provenance == 1 && hidden.ProvenanceFallback == 1 && hidden.ProvenanceRedrawn == 0,
            "a hidden FromDeck copy never samples the private deck");
        PlayerTask action = Runner.Legal(game).OfType<PlayCardTask>().FirstOrDefault(t => t.Source.Id == cast.Id);
        Check(action != null && Runner.Act(game, action), "the generated spell is played by entity id");
        Check(them.PlayHistory.Any(play => play.SourceId == cast.Id) && them.GraveyardZone.Any(card => card.Id == cast.Id)
            && HiddenZoneRules.ProvenanceOf(cast).Kind == ProvenanceKind.FromDeck
            && HiddenZoneRules.ProvenanceOf(known).Kind == ProvenanceKind.FromHand,
            "the two public copies retain their generation sources");
        Check(Archetypes.ObservableIds(actor).Contains((Observation.ZoneTheirPlayed, spell.Id, false)),
            "the played copy remains visible in the opponent's observation");
        WorldSample sample = WorldSampler.Sample(game, them, belief, null, 5, strictPool: true, out WorldAccount account);
        int copies = account.PublicDeductions.Where(pair => pair.Id == spell.Id).Sum(pair => pair.Count);
        Check(copies == 1 && account.Deducted == 1 && account.Demand == 29 && !account.Degraded,
            $"only the known opening spell spends a copy, not the marked or played copies ({copies} public deductions, {account.Summary()})");
        Installs(game, them, sample, 5);

        // 原牌打出后再变形，实体的当前来路已变。副本和原局都应按出牌时的身份扣账。
        Card minion = Cards.FromId("SW_075");
        SwapHand(game, them, OpenHandSlot(them), minion);
        PlayFor(game, them, minion.Id);
        IPlayable played = them.BoardZone.Single(card => card.Card.Id == minion.Id);
        IPlayable transformed = Generic.ChangeEntity(them, played, Cards.FromId("CS2_120"), removeEnchantments: true);
        Check(!HiddenZoneRules.ProvenanceOf(transformed).IsOpening, "the effect replaced the opening minion's provenance");
        Game clone = game.CloneForSimulation(42);
        Controller opponent = clone.Player1.PlayerId == them.PlayerId ? clone.Player1 : clone.Player2;
        WorldSampler.Sample(clone, opponent, belief, null, 5, strictPool: true, out WorldAccount after);
        Check(after.PublicDeductions.Contains((minion.Id, 1)) && after.PublicDeductions.Contains((spell.Id, 1))
            && after.PublicDeductions.All(pair => pair.Id != transformed.Card.Id),
            "a cloned play history charges the original played minion and ignores the generated spell");
    }

    private static void KnownCardsAreDeductedOnce(DeckList boarlock)
    {
        (Game game, Controller actor, List<PlayerTask> _) = Decision(boarlock, boarlock, 11);
        Controller them = Other(game, actor);
        int row = RowOf(them, boarlock.Archetype);
        Check(row >= 0, "the boarlock archetype is a candidate of the opponent's class");
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);
        IReadOnlyList<Archetypes.VersionListInfo> versions = Archetypes.VersionLists(Archetypes.IndexOf(candidates[row].Name));
        string x = candidates[row].CardIds.First(id => Loads(id) && versions.Any(v => v.Cards.Any(r => r.Id == id && r.Count >= 2)));
        // 墓地里一张 X（公开）、身份标记在暗区的一张 X（公开）：公开证据里 X 恰好 2 张。30 张守恒：牌库顶那张换成 X 移进墓地，
        // 暗区少一张（手牌 3 张发的 + 牌库 25 张），不凭空添牌——添了牌的需求会顶过池，那就成了 ⑤ 的无解而不是这里的扣账。
        int slot = OpenHandSlot(them);
        Check(slot >= 0, "the opponent holds an unknown opening card to mark");
        IPlayable known = them.HandZone.ToArray()[slot];
        SwapHand(game, them, slot, Cards.FromId(x));
        HiddenZoneRules.SetKnownToOpponent(known);
        SwapDeck(game, them, 0, Cards.FromId(x));
        IPlayable grave = them.DeckZone.Remove(them.DeckZone.ToArray()[0]);
        them.GraveyardZone.Add(grave);
        Check(known.Card.Id == x && grave.Card.Id == x && HiddenZoneRules.KnownToOpponent(known) && them.DeckZone.Count == 25,
            "the marked hand card is X and known to the opponent, a second X sits in the graveyard, the deck lost one card");
        float[] belief = OneHotBelief(them, row);
        int deductedTwice = 0, withinMultiplicity = 0, keptKnown = 0, solvable = 0;
        for (ulong seed = 1; seed <= 64; seed++)
        {
            WorldSample sample = WorldSampler.Sample(game, them, belief, null, seed, strictPool: true, out WorldAccount account);
            (string Id, int Count) shown = account.PublicDeductions.FirstOrDefault(pair => pair.Id == x);
            if (shown == (x, 2)) deductedTwice++;
            if (account.Failure != null) continue;
            solvable++;
            var chosen = Archetypes.VersionLists(account.ArchetypeIndex)[account.VersionIndex];
            var chosenCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            int expectedDeducted = 0;
            foreach (var r in chosen.Cards)
            {
                chosenCounts[r.Id] = chosenCounts.GetValueOrDefault(r.Id) + r.Count;
                expectedDeducted += Math.Min(r.Count, account.PublicDeductions.Where(pair => pair.Id == r.Id).Sum(pair => pair.Count));
            }
            if (account.Deducted == expectedDeducted && account.VersionSize == account.Deducted + account.Unswappable + account.PoolSize
                && account.VersionSize == chosen.Cards.Sum(r => r.Count)) withinMultiplicity++;
            if (sample.HandSlots[slot] == null) keptKnown++;
            var dealtCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Card card in sample.HandSlots.Concat(sample.DeckSlots).Concat(sample.SecretSlots))
            {
                if (card == null) continue;
                dealtCounts[card.Id] = dealtCounts.GetValueOrDefault(card.Id) + 1;
                Check(chosenCounts.ContainsKey(card.Id), $"seed {seed}: {card.Id} is dealt from the chosen version list");
            }
            Check(dealtCounts.All(pair => pair.Value <= chosenCounts.GetValueOrDefault(pair.Key)),
                $"seed {seed}: no card exceeds its version multiplicity ({string.Join(",", dealtCounts.Where(pair => pair.Value > 1).Select(pair => pair.Key + "=" + pair.Value))})");
        }
        Check(deductedTwice == 64, $"the known card is deducted exactly once per entity: graveyard + marked hand = 2 ({deductedTwice} of 64)");
        Check(solvable == 64, $"every strict draw stays solvable with a marked card ({solvable} of 64)");
        Check(withinMultiplicity == 64, $"the account's deductions equal the per-row clamp against the chosen version in every draw ({withinMultiplicity} of 64)");
        Check(keptKnown == 64, $"the identity-marked card keeps its true card in every world ({keptKnown} of 64)");
    }

    // ---- ⑤ 人工构造无解：结构化异常 + 搜索全部作废 + 策略回退带账本 + 首项合法动作不标成答案 + 整局隔离 ----
    private static void UnsolvableIsStructuredAndIsolated(DeckList boarlock)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(boarlock, boarlock, 11);
        Controller them = Other(game, actor);
        string meta = DeckList.FindFile(MetaFile);
        string path = Path.GetTempFileName();
        var policy = new MctsPolicy(new BeliefStub(UniformBelief(them)), 11, 4) { StrictPool = true };
        try
        {
            File.WriteAllText(path, "{\"archetypes\":[]}");
            Archetypes.Load(path);
            try
            {
                WorldSampler.Sample(game, them, null, null, 7, strictPool: true, out _);
                Check(false, "strict sampling with no candidate rows must throw WorldUnsolvableException");
            }
            catch (WorldUnsolvableException ex)
            {
                Check(ex.Reason == WorldUnsolvableReason.NoCandidates && ex.Message.Contains("public pool"),
                    $"no candidate rows is a structured NoCandidates failure ({ex.Message})");
                Check(ex.Account.Hand.Deal + ex.Account.Deck.Deal == them.HandZone.Count + them.DeckZone.Count - 1
                    && ex.Account.Hand.Known == 1 && ex.Account.Failure == WorldUnsolvableReason.NoCandidates,
                    $"the failure's account counts the real slots ({ex.Account.Summary()})");
            }
            var search = new Search(game, actor, legal, new BeliefStub(UniformBelief(them)), 11, 4, strictPool: true);
            while (!search.Done) search.Step();
            Check(search.Completed == 0 && search.Voided == 16 && search.WorldUnsolvable == 16 && search.SampleFailures == 0
                && search.InstallFailures == 16 && search.ChosenIndex == -1 && search.WorldAccount?.Failure == WorldUnsolvableReason.NoCandidates,
                $"every attempt is voided as unsolvable and the search names no action ({search.VoidBreakdown}, unsolvable {search.WorldUnsolvable})");

            PlayerTask task = policy.Choose(game, actor, legal);
            Check(ReferenceEquals(task, legal[0]) && policy.Fallbacks == 1 && policy.WorldUnsolvedDecisions == 1 && policy.LastChosen == -1
                && policy.LastFallback == "public pool cannot fill the hidden slots (NoCandidates)" && policy.LastWorldFailure == WorldUnsolvableReason.NoCandidates,
                $"the policy falls back with the structured reason ({policy.LastFallback})");
            Check(policy.LastImprovedCounts.Length == legal.Count && policy.LastImprovedCounts.All(v => v == 0)
                && policy.LastVisitCounts.All(v => v == 0) && policy.LastRootVisits == 0 && float.IsNaN(policy.LastValue),
                "the fallback decision carries all-zero visit counts: the first legal action is not marked as the search's answer");

            // 样本层面：这一局记 SearchFallback，决定的访问数全 0、答案是 -2（访问分布），不指向 0 号动作。
            using var stream = new MemoryStream();
            var mcts = new MctsPolicy(new BeliefStub(UniformBelief(them)), 11, 4) { StrictPool = true };
            using var recorder = new RecordingPolicy(1, mcts, new SampleWriter(stream), null, null, null,
                visits: (_, _, legal) => mcts.LastImprovedCounts);
            GameResult result = Runner.Play(game, recorder, new GreedyPolicy(6), maxActions: 1);
            recorder.CompleteGame(result);
            recorder.Finish(0, 0);
            stream.Position = 0;
            SampleGame recorded = SampleSet.Read(stream).Games.Single();
            Check(recorded.Quality.HasFlag(SampleQuality.SearchFallback) && recorded.Decisions.Count == 1,
                $"the whole record is marked SearchFallback after one unsolvable decision ({recorded.Quality})");
            SampleDecision decision = recorded.Decisions[0];
            Check(decision.Label == -2 && decision.Visits != null && decision.Visits.All(v => v == 0),
                $"the recorded decision's answer is an all-zero visit distribution, not the first action (label {decision.Label}, visits [{string.Join(",", decision.Visits ?? Array.Empty<int>())}])");
        }
        finally
        {
            Archetypes.Load(meta);
            File.Delete(path);
        }

        // 对手暗区比任何一套版本都大：池族的淘汰（池空/池短/奥秘不够）不再抛 WorldUnsolvableException，降级到池
        // 最大的尽力版本，差额按它自己的牌表行有放回抽补（奥秘从该版本的奥秘清单抽）。世界仍然忠实于对方牌表：
        // 补出的牌只来自被选版本的清单，绝不来自真实手牌/牌库；公开扣减与不带放回的发牌照旧；同种子逐槽确定性不变；
        // 只有候选行为空、或候选连一套版本牌表都没有时仍抛异常走回退。
        var mine = ProofScaffold.SmokeDeck("HERO_07", "mine", ("CS2_168", 8));
        var large = ProofScaffold.SmokeDeck("HERO_07", "large", ("CS2_168", 50));
        Game big = Runner.NewGame(new GameSpec(mine, large, 17) { Shuffled = false });
        Controller themBig = big.Player2;
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(themBig.Hero.Card.Class);
        int small = candidates.ToList().FindIndex(c => Archetypes.VersionLists(Archetypes.IndexOf(c.Name)).All(v => v.Cards.Sum(r => r.Count) <= 30));
        Check(small >= 0, "the fixture class has a short public archetype");
        var oneHot = new float[Observation.MaxCandidates];
        for (int i = 0; i < candidates.Count; i++) oneHot[i] = i == small ? 1 : 1e-7f;
        WorldSample degraded = WorldSampler.Sample(big, themBig, oneHot, null, 7, strictPool: true, out WorldAccount degradeAccount);
        Check(degradeAccount.Failure == null && degradeAccount.Degraded && degradeAccount.PoolSize < degradeAccount.Demand
            && degradeAccount.Drops.Any(drop => drop.Reason == WorldDrop.PoolShort && drop.Detail.EndsWith("<" + degradeAccount.Demand)),
            $"an oversized hidden zone degrades instead of throwing and keeps the pool<demand drop ({degradeAccount.Summary()})");
        int expectedBest = 0;
        foreach (Archetypes.Entry entry in candidates)
            foreach (var version in Archetypes.VersionLists(Archetypes.IndexOf(entry.Name)))
                expectedBest = Math.Max(expectedBest, version.Cards.Sum(r => Loads(r.Id) ? r.Count : 0));
        Check(degradeAccount.PoolSize == expectedBest,
            $"the degraded draw picked the largest-pool candidate ({degradeAccount.PoolSize} cards; the class best is {expectedBest})");
        Check(degradeAccount.DegradedSlots == degradeAccount.Demand - degradeAccount.PoolSize && degraded.KeepShort == 0,
            $"every slot beyond the pool was filled from the version list ({degradeAccount.DegradedSlots} degraded slots; {degradeAccount.Summary()})");
        var bestRows = Archetypes.VersionLists(degradeAccount.ArchetypeIndex)[degradeAccount.VersionIndex].Cards;
        var bestCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var r in bestRows) bestCounts[r.Id] = bestCounts.GetValueOrDefault(r.Id) + r.Count;
        var degradedCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Card card in degraded.HandSlots.Concat(degraded.DeckSlots).Concat(degraded.SecretSlots))
        {
            if (card == null) continue;
            Check(bestCounts.ContainsKey(card.Id), $"{card.Id} was dealt from the chosen version list, never from the true hidden zones");
            degradedCounts[card.Id] = degradedCounts.GetValueOrDefault(card.Id) + 1;
        }
        Check(degradedCounts.Sum(pair => pair.Value) == degradeAccount.Demand && degradeAccount.Demand > degradeAccount.VersionSize
            && degradedCounts.Any(pair => pair.Value > bestCounts.GetValueOrDefault(pair.Key)),
            $"with-replacement fills repeat cards beyond the version's multiplicity ({degradeAccount.Demand} slots against a"
            + $" {degradeAccount.VersionSize}-card list; {string.Join(",", degradedCounts.Where(pair => pair.Value > bestCounts.GetValueOrDefault(pair.Key)).Select(pair => pair.Key + "=" + pair.Value))})");
        WorldSample again = WorldSampler.Sample(big, themBig, oneHot, null, 7, strictPool: true, out WorldAccount againAccount);
        Check(SameWorld(degraded, again) && degradeAccount.Summary() == againAccount.Summary(),
            "the same seed draws the same degraded world slot by slot");
        Installs(big, themBig, degraded, 7);

        var bigPolicy = new MctsPolicy(new BeliefStub(oneHot), 17, 2) { StrictPool = true };
        PlayerTask bigTask = bigPolicy.Choose(big, big.Player1, Runner.Legal(big));
        Check(bigTask != null && bigPolicy.Fallbacks == 0 && bigPolicy.WorldUnsolvedDecisions == 0 && bigPolicy.LastChosen >= 0
            && bigPolicy.InstallFailures == 0,
            $"the policy answers the degraded decision without a fallback (chose #{bigPolicy.LastChosen})");
        var bigSearch = new Search(big, big.Player1, Runner.Legal(big), new BeliefStub(oneHot), 17, 2, strictPool: true);
        while (!bigSearch.Done) bigSearch.Step();
        Check(bigSearch.Completed > 0 && bigSearch.Voided == 0 && bigSearch.WorldUnsolvable == 0 && bigSearch.SampleFailures == 0
            && bigSearch.InstallFailures == 0 && bigSearch.WorldAccount?.Degraded == true
            && bigSearch.WorldDrops.Keys.Any(key => key.Contains("PoolShort")),
            $"the search completes degraded worlds and still reports the pool-short drops ({bigSearch.VoidBreakdown};"
            + $" drops {string.Join(" | ", bigSearch.WorldDrops.Keys)})");
    }

    // ---- ⑥ --world-audit：每个抽世界的尝试一行账（模拟号、账本、三个区逐槽的卡牌 ID）；关着是空表 ----
    private static void AuditLinesPerAttempt(DeckList boarlock)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(boarlock, boarlock, 11);
        float[] belief = UniformBelief(Other(game, actor));
        var quiet = new Search(game, actor, legal, new BeliefStub(belief), 5, 6, strictPool: true);
        while (!quiet.Done) quiet.Step();
        Check(quiet.AuditLines.Count == 0 && quiet.Completed == 6, "without --world-audit no audit line is collected");
        Search.WorldAudit = true;
        try
        {
            var loud = new Search(game, actor, legal, new BeliefStub(belief), 5, 6, strictPool: true);
            while (!loud.Done) loud.Step();
            Check(loud.Completed == 6 && loud.AuditLines.Count == 6 && loud.WorldLog.Count == 6,
                $"one audit line per attempt ({loud.AuditLines.Count} lines, {loud.WorldLog.Count} records)");
            Check(loud.AuditLines.All(line => line.StartsWith("sim ") && line.Contains("S=") && line.Contains("pub=") && line.Contains("H:") && line.Contains(" D:") && line.Contains(" S:")),
                $"every audit line carries the account and the three zones' slot ids (first: {loud.AuditLines[0]})");
            Check(loud.WorldLog.All(record => record.Account != null && record.Slots != null && record.Slots.Contains("H:")),
                "the world records carry the account and, under --world-audit, the slot ids");
            Check(loud.WorldDrops.Count == 0 && loud.WorldUnsolvable == 0 && loud.InstallFailures == 0,
                $"a clean search records no drop and no failure ({string.Join(" | ", loud.FaultLog)})");
            Console.WriteLine("world sampler audit line: " + loud.AuditLines[0]);
        }
        finally
        {
            Search.WorldAudit = false;
        }
    }

    private static void PlayFor(Game game, Controller player, string id)
    {
        PlayerTask task = Runner.Legal(game).FirstOrDefault(t => t is PlayCardTask play && play.Source?.Card.Id == id);
        Check(task != null, "legal play missing: " + id);
        Check(Runner.Act(game, task), "legal play rejected: " + id);
    }

    /// <summary>belief 桩：logits 全 0（先验均匀）、值恒 0.5、不拒答，belief 构造时给（抽世界场景用，不起 ONNX）。</summary>
    private sealed class BeliefStub : IEvaluator
    {
        private readonly float[] _belief;

        public BeliefStub(float[] belief) => _belief = belief;

        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
                results[i] = new EvaluatorResult
                {
                    Logits = new float[Math.Max(1, batch[i].ActionCount)], Value = 0.5f, WinNow = 0f, LoseSoon = 0f,
                    Keep = new float[10], Belief = _belief, Unseen = 0,
                };
            return results;
        }

        void IDisposable.Dispose() { }
    }
}
