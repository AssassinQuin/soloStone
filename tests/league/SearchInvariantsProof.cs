using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 搜索的不变值 proof（优化计划 2026-12-19，Task 1、3、4 共用；设计 docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md 第 3.2 节）：
// ③ 虚拟损失守恒——下行每占一条边（slot.VirtualLosses.Add）都恰好撤一次，作废和故障的槽也不例外；
// Search 每波收尾后查一遍，proof 里读两个座位的累计计数（正常恒为 0）。
// 场景一：带世界的 mcts（tiny-evaluator.onnx、16 模拟、对手真实主牌表）打 6 局，两个座位的 VirtualLossLeft 都是 0。
// 场景二：故障注入——第 k 次评估抛异常的评估器（k 取 3、5、9）各打 2 局，制造「评估失败」的槽（results == null 那条路），
// 虚拟损失照撤、VirtualLossLeft 仍是 0，且 EvalFailures > 0（注入确实走到了那条路）。
// ⑥（Task 4）：先验和、价值域、对手 Q 翻转——
// 场景三：不抽世界的搜索（theirTrueList == null），根上孩子的先验和在 1 ± 1e-4；根还没展开时 RootPriorSum 是 0，
// 同一个子节点视图（RootChildren）在建子后和合法清单同序；
// 场景四：抽世界的搜索打印根先验和的分布（最小、最大、偏出 1 的个数）——已知偏差：采样的世界里对不上的根动作
// 没有子也不重归一，这里不断言范围，只如实记下读数；
// 场景五：256 份真实对局观察交 tiny-evaluator 评估，Value / WinNow / LoseSoon 都在 [0, 1]（模型有这些头时）；
// 场景六：对手行动的根子——先手走一步 END_TURN 之后轮到对手，以先手为根方、对手的合法清单建搜索，根的孩子
// ActorId 全是对手；每步推进前用公开读数（RootChildren 的 Visits / ValueSum / Prior / ActorId 和 Completed）
// 照 SelectForSlot 的 Q/U 公式重算应选中的子，与这一步访问数涨 1 的子对上；对手子取 1 − 平均值（值桩给 0.25，
// 0.5 翻转看不出来），并钉住至少一步翻转公式与不翻转公式给出不同的选择。
// 没覆盖：克隆失败、装世界失败的路径没有现成的注入口。检查信息用英文。
// ⑨（Task 7）：区域不变量在搜索的每个克隆上成立，也在世界装进副本之后成立——
// 场景七：把 Search.AfterClone 指到 Invariants.Check，带世界的 mcts 打 6 局，每次克隆后和每次装世界后的调用都没违例，
// 且克隆/装后两次调用确实都发生了（调用数 ≥ 2 × 装进副本的世界数）；
// 场景八：普通对局直接 CloneForSimulation 再照 Search 的装法装一个采样世界，Invariants.Check 两次都为空。
// ①（round-6 Gumbel 根目标，场景九）：Gumbel 开（缺省）时根在候选集内 sequential halving——原始候选访问数逐模拟
// 恰好一子（和 = 根访问数），VisitCounts 是改进策略的量化计数（每动作 ≥ 1、和 ≥ 合法数、单值 ≤ 256），
// ImprovedPolicy 和为 1，终选落在合法清单里，同种子两次逐位相同；场景六（对手 Q 翻转）钉的是 Q/U 选择合同，
// 跑在 SOLOSTONE_GUMBEL=0 的回退路径上（Gumbel 开时根选择走 halving，不由 Q/U 公式预测）。
internal static class SearchInvariantsProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Simulations = 16;
    private const int Games = 6;
    private const int ValueObservations = 256;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Root() => Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));

    private static string Model() => Path.Combine(Root(), "tests", "league-tools", "data", "tiny-evaluator.onnx");

    // 第 k 次评估抛异常的评估器：制造「评估失败」的槽（Search 里 results == null 的那条路），看虚拟损失撤不撤。
    private sealed class FlakyEvaluator : IEvaluator
    {
        private readonly IEvaluator _inner;
        private int _calls;
        private readonly int _throwsAt;
        public FlakyEvaluator(IEvaluator inner, int throwsAt) { _inner = inner; _throwsAt = throwsAt; }
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch) => ++_calls == _throwsAt ? throw new InvalidOperationException("injected") : _inner.Evaluate(batch);
        public void Dispose() => _inner.Dispose();
    }

    // 包着贪心的策略：每个决定先留一份观察再让贪心选（和 EvalBatchProof 的取样同法，换牌不留）。
    private sealed class Capture : IPolicy
    {
        private readonly GreedyPolicy _inner;
        public readonly List<Observation> Seen = new();
        public string Name => "capture";
        public Capture(int seed) => _inner = new GreedyPolicy(seed);
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            if (player.Choice?.ChoiceType != ChoiceType.MULLIGAN) Seen.Add(Observation.Build(game, player, legal));
            return _inner.Choose(game, player, legal);
        }
    }

    // 叶值随叶子的动作数微变的评估器桩：logits 全 0（先验均匀）、状态值 0.25 + 0.05×(动作数 % 4)。
    // 恒值桩（2026-12-22 SelectForSlot 的 FPU 修复前）在「每个子都被探过、均值全等」时翻转前后选同一个子，
    // 1 − Q 翻转观察不到；叶值随叶子变，各子的均值才分得开，翻转才改变应选的子。
    private sealed class ValueStub : IEvaluator
    {
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
            {
                int count = Math.Max(1, batch[i].ActionCount);
                float value = 0.25f + 0.05f * (count % 4);
                results[i] = new EvaluatorResult { Logits = new float[count], Value = value, WinNow = value, LoseSoon = value,
                    Keep = new float[10], Belief = new float[8], Unseen = 0 };
            }
            return results;
        }
        void IDisposable.Dispose() { }
    }

    // 一局真对局走到第一回合的可搜索决定（两边换牌全留、法力顶满），供 Search 直接构造。
    private static (Game Game, Controller Actor, List<PlayerTask> Legal) Decision(DeckList mine, DeckList theirs, int seed)
    {
        Game game = Runner.NewGame(new GameSpec(mine, theirs, Seed: seed, FirstPlayer: 1));
        for (int i = 0; i < 3; i++)
        {
            if (game.Player1.Choice?.ChoiceType != ChoiceType.MULLIGAN && game.Player2.Choice?.ChoiceType != ChoiceType.MULLIGAN) break;
            List<PlayerTask> options = Runner.Legal(game);
            Check(Runner.Act(game, options.OfType<ChooseTask>().OrderByDescending(task => task.Choices.Count).First()),
                "the keep-all mulligan is accepted by the engine");
        }
        List<PlayerTask> legal = Runner.Legal(game);
        Controller actor = legal[0].Controller;
        Check(actor.Choice == null, "the decision point carries no open choice");
        MechanicProof.Mana(actor, 10);   // 法力顶满：决定清单足够长
        legal = Runner.Legal(game);
        Check(legal.Count > 1, $"the decision point has more than one legal action ({legal.Count})");
        return (game, actor, legal);
    }

    [GroupProof("league-search-invariants")]
    internal static void Run()
    {
        string meta = DeckList.FindFile(MetaFile);
        Archetypes.Load(meta);
        var decks = DeckList.AllFromMetaFile(meta);
        DeckList mine = decks.First(deck => deck.Id == "953d43b55ac7"), theirs = decks.First(deck => deck.Id == "067cbecd0b99");
        string model = Model();
        Check(File.Exists(model), "the tiny evaluator fixture is in the tree (" + model + ")");
        IReadOnlyList<string> mineList = mine.Cards.Select(card => card.Id).ToList();
        IReadOnlyList<string> theirsList = theirs.Cards.Select(card => card.Id).ToList();

        // ③ 带世界的 mcts 内战 6 局：每个可搜索的决定都抽世界、走波次，两个座位的虚拟损失都守恒。
        int searched = 0;
        for (int game = 0; game < Games; game++)
        {
            int seed = 61001 + game;
            var first = new MctsPolicy(new OnnxEvaluator(model), seed * 7919 + 1, Simulations, theirsList);
            var second = new MctsPolicy(new OnnxEvaluator(model), seed * 7919 + 2, Simulations, mineList);
            Runner.Play(new GameSpec(mine, theirs, seed, 1), first, second);
            foreach (MctsPolicy seat in new[] { first, second })
            {
                searched += seat.Decisions;
                Check(seat.VirtualLossLeft == 0,
                    $"game {seed}: seat {seat.Name} leaves no virtual loss (left {seat.VirtualLossLeft}, decisions {seat.Decisions})");
            }
        }
        Check(searched > 0, $"the six worlds games searched at least one decision ({searched})");

        // ③ 故障注入：评估器抛异常 → results == null，这一波的槽全部作废，走过的虚损失照撤。
        foreach (int throwsAt in new[] { 3, 5, 9 })
            for (int game = 0; game < 2; game++)
            {
                int seed = 62000 + throwsAt * 10 + game;
                var first = new MctsPolicy(new FlakyEvaluator(new OnnxEvaluator(model), throwsAt), seed * 7919 + 1, Simulations, theirsList);
                var second = new MctsPolicy(new FlakyEvaluator(new OnnxEvaluator(model), throwsAt), seed * 7919 + 2, Simulations, mineList);
                Runner.Play(new GameSpec(mine, theirs, seed, 1), first, second);
                int failures = first.EvalFailures + second.EvalFailures;
                Check(first.VirtualLossLeft == 0 && second.VirtualLossLeft == 0,
                    $"throwing at evaluation {throwsAt} (seed {seed}): no virtual loss is left (seat 1 {first.VirtualLossLeft}, seat 2 {second.VirtualLossLeft})");
                Check(failures > 0,
                    $"throwing at evaluation {throwsAt} (seed {seed}): the injected throw reached the failed-evaluation path"
                    + $" (eval failures {failures}, root eval failed slots {first.RootEvalFailedSlots + second.RootEvalFailedSlots})");
                Check(first.Decisions + second.Decisions > 0,
                    $"throwing at evaluation {throwsAt} (seed {seed}): the seats still searched ({first.Decisions + second.Decisions} decisions)");
            }

        // ⑥ 不抽世界：每个合法动作都建子，先验和是 1（±1e-4）。
        PriorSumWithoutWorlds(model, mine, theirs);

        // ⑥ 抽世界：先验和分布如实打印，不断言（已知偏差：对不上的根动作不重归一）。
        PriorSumWithWorlds(model, mine, theirs, theirsList);

        // ⑮ 建子唯一性：单波满槽（WaveSize = Simulations）是同叶重复到达的最坏形态，任何节点下不得有同 Key 孩子。
        ChildKeysStayUnique(model, mine, theirs, theirsList);

        // ⑥ 价值域：256 份观察，Value / WinNow / LoseSoon 都在 [0, 1]。
        ValueDomain(model, mine, theirs);

        // ⑥ 对手 Q 翻转：根下的子都是对手行动，公开读数重算的 Q/U 选择和搜索推进选中一致。
        OpponentChildrenFlipQ(mine, theirs);

        // ① Gumbel 根目标的量化合同（round-6）。
        GumbelQuantizedCountsMatchTheRawTree(mine, theirs);

        // ⑨ 区域不变量在搜索的每个克隆上成立，也在世界装进副本之后成立。
        int zoneViolations = ZoneInvariantsOnClones(model, mine, theirs, theirsList, mineList);

        Console.WriteLine("PASS league search invariants: single-wave full-slot collisions never re-expand an already-expanded leaf; virtual losses are conserved across every wave (six worlds mcts games leave no loss on either seat;"
            + " an evaluator that throws at evaluations 3, 5 and 9 voids the wave and still removes every virtual loss, with EvalFailures > 0);"
            + " root priors without sampled worlds sum to one, the with-worlds prior-sum distribution is printed (not asserted),"
            + " state outputs stay in 0..1 over 256 observations, and opponent-action root children select through the 1 - Q flip (recomputed from public readings);"
            + $" zone invariants hold on every simulation clone and after a world is installed (AfterClone hook, {zoneViolations} violations;"
            + " a direct clone plus sampled-world install also checks clean); under the gumbel root the raw candidate visits still add up"
            + " to the root's while the quantized improved-policy counts keep mass on every legal action, the improved policy sums to one,"
            + " and the same seed rebuilds all of it identically");
    }

    // ⑮ 展开唯一性：波内多个槽可以前后停在同一个未展开叶上（展开全在波末收尾），收尾建子必须去重——
    // 非 keyed 已展开不重挂，keyed 已展开按 Key 取并集（同 Key 子共存是设计内行为：同名牌同键）。单波满槽是最坏形态，
    // 跑完断言 DuplicateExpansions == 0。
    private static void ChildKeysStayUnique(string model, DeckList mine, DeckList theirs, IReadOnlyList<string> theirsList)
    {
        using var evaluator = new OnnxEvaluator(model);
        int runs = 0;
        // 非 keyed：单波 16 槽全量碰撞（对手表传 null → Search 不抽世界）。
        {
            var (game, actor, legal) = Decision(mine, theirs, 11);
            var search = new Search(game, actor, legal, evaluator, 11 * 7919 + 1, Simulations) { WaveSize = Simulations };
            while (!search.Done) search.Step();
            Check(search.Completed == Simulations && search.Voided == 0,
                $"non-keyed single wave completes ({search.Completed} of {Simulations}, {search.Voided} voided)");
            Check(search.RootChildren.Count == legal.Count,
                $"non-keyed: every legal action has exactly one root child ({search.RootChildren.Count} of {legal.Count})");
            Check(search.DuplicateExpansions == 0,
                $"non-keyed: the leaf was never re-expanded as a whole ({search.DuplicateExpansions})");
            runs++;
        }
        // keyed 抽世界：三个种子各跑一次单波满槽。
        foreach (int decisionSeed in new[] { 11, 12, 13 })
        {
            var (game, actor, legal) = Decision(mine, theirs, decisionSeed);
            IReadOnlyList<string> theirList = actor.PlayerId == 1 ? theirsList : mine.Cards.Select(card => card.Id).ToList();
            var search = new Search(game, actor, legal, evaluator, 90000 + decisionSeed * 100 + 1, Simulations, theirList)
            { WaveSize = Simulations };
            while (!search.Done) search.Step();
            Check(search.Completed == Simulations && search.Voided == 0,
                $"keyed seed {decisionSeed}: single wave completes ({search.Completed} of {Simulations}, {search.Voided} voided)");
            Check(search.DuplicateExpansions == 0,
                $"keyed seed {decisionSeed}: the leaf was never re-expanded as a whole ({search.DuplicateExpansions})");
            runs++;
        }
        Check(runs == 4, $"the child-uniqueness scenario ran all four searches ({runs})");
    }

    // ⑥ 先验和（不抽世界）：Search 根的孩子建好后 RootPriorSum 为 1；根展开前是 0。
    private static void PriorSumWithoutWorlds(string model, DeckList mine, DeckList theirs)
    {
        using var evaluator = new OnnxEvaluator(model);
        int searches = 0;
        foreach (int seed in new[] { 11, 12, 13 })
        {
            var (game, actor, legal) = Decision(mine, theirs, seed);
            var search = new Search(game, actor, legal, evaluator, seed * 7919 + 1, Simulations) { WaveSize = 1 };
            Check(search.RootPriorSum == 0 && search.RootChildren.Count == 0, "the root has no children before the first descent");
            while (!search.Done) search.Step();
            Check(search.Completed == Simulations && search.Voided == 0,
                $"seed {seed}: every simulation completed without worlds ({search.Completed} of {Simulations}, {search.Voided} voided)");
            Check(search.RootChildren.Count == legal.Count,
                $"seed {seed}: every legal action has a root child ({search.RootChildren.Count} of {legal.Count})");
            double sum = search.RootPriorSum;
            Check(sum >= 1.0 - 1e-4 && sum <= 1.0 + 1e-4,
                $"seed {seed}: without sampled worlds the root priors sum to one ({sum:G10})");
            searches++;
        }
        Check(searches > 0, "the no-world prior-sum scenario searched at least one decision");
    }

    // ⑥ 先验和（抽世界）：如实打印最小、最大；对不上的根动作没有子也不重归一，不断言范围。
    private static void PriorSumWithWorlds(string model, DeckList mine, DeckList theirs, IReadOnlyList<string> theirsList)
    {
        using var evaluator = new OnnxEvaluator(model);
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        int samples = 0, outside = 0, worlds = 0;
        foreach (int decisionSeed in new[] { 11, 12, 13 })
        {
            var (game, actor, legal) = Decision(mine, theirs, decisionSeed);
            // 先手 1 拿 mine 牌表，对手 2 拿 theirs 牌表；根方是对手时真牌表换成 mine。
            IReadOnlyList<string> theirList = actor.PlayerId == 1 ? theirsList : mine.Cards.Select(card => card.Id).ToList();
            for (int k = 0; k < 6; k++)
            {
                var search = new Search(game, actor, legal, evaluator, 90000 + decisionSeed * 100 + k, Simulations, theirList)
                { WaveSize = Simulations };
                while (!search.Done) search.Step();
                worlds += search.WorldsSampled;
                double sum = search.RootPriorSum;
                min = Math.Min(min, sum);
                max = Math.Max(max, sum);
                if (Math.Abs(sum - 1.0) > 1e-4) outside++;
                samples++;
            }
        }
        Check(samples > 0 && worlds > 0,
            $"the sampled-world prior-sum scenario ran ({samples} searches, {worlds} worlds sampled)");
        Console.WriteLine($"root prior sum with sampled worlds: {samples} searches, {worlds} worlds, min {min:F6}, max {max:F6},"
            + $" outside 1+-1e-4 {outside} (known deviation: unmatched root actions are not renormalized; not asserted)");
    }

    // ⑥ 价值域：和 EvalBatchProof 同法取 256 份观察，tiny-evaluator 的三个状态输出都在 [0, 1]。
    private static void ValueDomain(string model, DeckList mine, DeckList theirs)
    {
        var seen = new List<Observation>();
        for (int game = 0; game < Games; game++)
        {
            var first = new Capture(81001 + game * 2);
            var second = new Capture(81002 + game * 2);
            Runner.Play(new GameSpec(mine, theirs, 81001 + game, game % 2 + 1), first, second);
            seen.AddRange(first.Seen);
            seen.AddRange(second.Seen);
        }
        Check(seen.Count >= ValueObservations,
            $"the greedy games leave at least {ValueObservations} observations ({seen.Count})");
        List<Observation> sample = seen.Where((_, index) => index % (seen.Count / ValueObservations) == 0).Take(ValueObservations).ToList();
        using var evaluator = new OnnxEvaluator(model);
        EvaluatorResult[] results = evaluator.Evaluate(sample);
        Check(results.Length == sample.Count, $"the evaluator answered every observation ({results.Length} of {sample.Count})");
        float minValue = float.PositiveInfinity, maxValue = float.NegativeInfinity;
        float minWin = float.PositiveInfinity, maxWin = float.NegativeInfinity;
        float minLose = float.PositiveInfinity, maxLose = float.NegativeInfinity;
        for (int i = 0; i < results.Length; i++)
        {
            EvaluatorResult result = results[i];
            Check(!float.IsNaN(result.Value), $"observation {i}: the fixture provides the value head");
            foreach ((string head, float value) in new[] { ("value", result.Value), ("win_now", result.WinNow), ("lose_soon", result.LoseSoon) })
                Check(!float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f && value <= 1f,
                    $"observation {i}: {head} is in 0..1 ({value})");
            minValue = Math.Min(minValue, result.Value); maxValue = Math.Max(maxValue, result.Value);
            minWin = Math.Min(minWin, result.WinNow); maxWin = Math.Max(maxWin, result.WinNow);
            minLose = Math.Min(minLose, result.LoseSoon); maxLose = Math.Max(maxLose, result.LoseSoon);
        }
        Console.WriteLine($"state outputs over {results.Length} observations: value [{minValue:F3}, {maxValue:F3}],"
            + $" win_now [{minWin:F3}, {maxWin:F3}], lose_soon [{minLose:F3}, {maxLose:F3}]");
    }

    // ⑥ 对手 Q 翻转：先手走 END_TURN，以先手为根方、对手的合法清单建搜索——根的子全是对手行动。
    // 每步推进前用公开读数照 SelectForSlot 重算 Q/U（对手子 Q 取 1 − 平均值），和这一步访问数 +1 的子比对。
    // 这条 Q/U 合同在 SOLOSTONE_GUMBEL=0 的回退路径上钉（Gumbel 开时根选择走 halving，不由 Q/U 预测；
    // 1 − Q 翻转本身在非根 PUCT 和 Gumbel 终选的 completedQ 里都活着）。proof 自管还原。
    private static void OpponentChildrenFlipQ(DeckList mine, DeckList theirs)
    {
        bool saved = Search.Gumbel;
        Search.Gumbel = false;
        try { OpponentChildrenFlipQUnderPuct(mine, theirs); }
        finally { Search.Gumbel = saved; }
    }

    private static void OpponentChildrenFlipQUnderPuct(DeckList mine, DeckList theirs)
    {
        var (game, actor, legal) = Decision(mine, theirs, 11);
        PlayerTask endTurn = legal.OfType<EndTurnTask>().FirstOrDefault();
        Check(endTurn != null, "the opening decision offers END_TURN");
        Check(Runner.Act(game, endTurn), "the engine accepts END_TURN");
        Controller opponent = game.CurrentPlayer;
        Check(opponent.PlayerId != actor.PlayerId,
            $"after END_TURN the opponent is to act (root player {actor.PlayerId}, current player {opponent.PlayerId})");
        MechanicProof.Mana(opponent, 10);
        List<PlayerTask> opponentLegal = Runner.Legal(game);
        Check(opponentLegal.Count > 1, $"the opponent's decision has more than one legal action ({opponentLegal.Count})");
        Check(opponentLegal.All(task => task.Controller.PlayerId == opponent.PlayerId),
            "every legal action belongs to the opponent");

        // 叶值随叶子的动作数微变（ValueStub 桩）：恒值桩在「每个子都被探过、均值全等」时翻转前后选同一个子，
        // 1 − Q 翻转观察不到；叶值随叶子变，各子的均值才分得开，翻转才改变应选的子。
        using var stub = new ValueStub();
        var search = new Search(game, actor, opponentLegal, stub, 4242, Simulations) { WaveSize = 1, Exploration = 1.4 };
        Check(search.RootPriorSum == 0 && search.RootChildren.Count == 0, "the root has no children before the first descent");

        search.Step();   // 第一次模拟展开根，再在根上选第一个子
        Check(search.RootChildren.Count == opponentLegal.Count,
            $"the root expanded to the opponent's legal list ({search.RootChildren.Count} of {opponentLegal.Count})");
        Check(search.RootChildren.All(child => child.ActorId == opponent.PlayerId && child.ActorId != actor.PlayerId),
            "every root child is an opponent action");
        int[] visits = search.VisitCounts;
        Check(visits.Sum() == 1 && visits[0] == 1,
            "the first descent picks the first child when ties are broken by list order");

        int steps = 1, flippedSteps = 0;
        while (!search.Done)
        {
            IReadOnlyList<RootChildView> before = search.RootChildren;
            int[] beforeVisits = search.VisitCounts;
            int expected = PredictRootChild(search, before, actor.PlayerId, flip: true);
            int withoutFlip = PredictRootChild(search, before, actor.PlayerId, flip: false);
            search.Step();
            steps++;
            int[] afterVisits = search.VisitCounts;
            int moved = -1;
            for (int i = 0; i < afterVisits.Length; i++)
            {
                int delta = afterVisits[i] - beforeVisits[i];
                if (delta == 1)
                {
                    Check(moved == -1, $"step {steps}: exactly one root child gains a visit ({moved} and {i})");
                    moved = i;
                }
                else Check(delta == 0, $"step {steps}: root child {i} changed visits by {delta}");
            }
            Check(moved >= 0, $"step {steps}: one root child gained the visit ({moved})");
            Check(moved == expected,
                $"step {steps}: the opponent-aware Q/U formula picks child {expected}, the search visited {moved}");
            if (expected != withoutFlip) flippedSteps++;
        }
        Check(search.Completed == Simulations && search.Voided == 0,
            $"every simulation completed ({search.Completed} of {Simulations}, {search.Voided} voided)");
        Check(flippedSteps > 0,
            $"the 1 - Q flip changed the predicted pick on {flippedSteps} of {steps - 1} steps");
        // 对手子存的根方视角均值是回传值的平均：叶子 0.25 翻转后 0.75，平局/死路/截断回传 0.5，终局可能是 0 或 1；
        // 一个子树多次访问可以混出别的均值（例如 0.75 与 0.5 的 0.625），这里只要求落在 [0, 1] 且至少有一个远离 0.5。
        bool sawNonHalf = false;
        foreach (RootChildView child in search.RootChildren)
        {
            if (child.Visits == 0) continue;
            double mean = child.ValueSum / child.Visits;
            Check(mean >= 0.0 && mean <= 1.0,
                $"opponent child {child.ActionIndex} stores a root-perspective mean of {mean}, outside 0..1");
            if (Math.Abs(mean - 0.5) > 1e-9) sawNonHalf = true;
            if (child.Visits == 1)
            {
                bool isLeafValue = false;
                for (int k = 0; k < 4 && !isLeafValue; k++)
                {
                    // ValueStub 的全部可能叶值（0.25 + 0.05×(动作数%4)）：候选值照引擎的 float 运算路径算
                    //（先 float 减出翻转值，再抬到 double），容差放宽到 float 尾数级别——均值是 float 存的
                    // ValueSum 除出来的，1e-9 的 double 容差会差在表示位上。
                    float leaf = 0.25f + 0.05f * k;
                    float flipped = 1f - leaf;
                    isLeafValue = Math.Abs(mean - leaf) < 1e-6f || Math.Abs(mean - flipped) < 1e-6f;
                }
                Check(isLeafValue || Math.Abs(mean - 0.5) < 1e-9 || Math.Abs(mean) < 1e-9 || Math.Abs(mean - 1.0) < 1e-9,
                    $"opponent child {child.ActionIndex} with one visit stores {mean} (a stub leaf value or its flip, tie 0.5 or terminal 0/1)");
            }
        }
        Check(sawNonHalf, "at least one visited opponent child has a mean away from 0.5 so the flip is observable");
    }

    // ① Gumbel 根目标（round-6）的量化合同：Gumbel 开（缺省）时根在候选集内 halving，每个完成的模拟仍恰好访问
    // 一个根子——RawVisitCounts 的和 = 根访问数；VisitCounts 是改进策略的量化计数（每动作 ≥ 1、和 ≥ 合法数、
    // 单值 ≤ 256）；ImprovedPolicy 的和为 1；终选落在合法清单里；同种子两次逐位相同。
    private static void GumbelQuantizedCountsMatchTheRawTree(DeckList mine, DeckList theirs)
    {
        var (game, actor, legal) = Decision(mine, theirs, 11);
        var search = new Search(game, actor, legal, new OnnxEvaluator(Model()), 31337, Simulations) { WaveSize = Simulations };
        while (!search.Done) search.Step();
        Check(search.Completed == Simulations && search.Voided == 0,
            $"the gumbel scenario completed every simulation ({search.Completed} of {Simulations}, {search.Voided} voided)");
        int[] raw = search.RawVisitCounts;
        Check(raw.Sum() == search.Completed,
            $"candidate raw visits add up to the root's under the gumbel root ({raw.Sum()} against {search.Completed} completed simulations)");
        int[] quantized = search.VisitCounts;
        Check(quantized.Length == legal.Count && quantized.All(visit => visit >= 1) && quantized.Sum() >= legal.Count,
            $"the quantized improved-policy counts keep mass on every legal action (min {quantized.Min()}, sum {quantized.Sum()} over {legal.Count})");
        Check(quantized.Max() <= 256,
            $"no quantized count exceeds the 256 scale (max {quantized.Max()})");
        float[] policy = search.ImprovedPolicy;
        Check(policy.Length == legal.Count && policy.All(p => p >= 0f && p <= 1f) && policy.Sum() is > 0.99f and < 1.01f,
            $"the improved policy sums to one over the legal actions (sum {policy.Sum():G6})");
        int chosen = search.ChosenIndex;
        Check(chosen >= 0 && chosen < legal.Count,
            $"the gumbel final pick names a legal action ({chosen} of {legal.Count})");
        var again = new Search(game, actor, legal, new OnnxEvaluator(Model()), 31337, Simulations) { WaveSize = Simulations };
        while (!again.Done) again.Step();
        Check(again.VisitCounts.SequenceEqual(quantized) && again.ImprovedPolicy.SequenceEqual(policy) && again.ChosenIndex == chosen,
            "the same seed rebuilt the same quantized counts, improved policy and final pick");
    }

    // 照 Search.SelectForSlot 的两条铁则从公开读数重算应选中的根子：还有没访问过的子时按先验挑它们
    // （平票取清单靠前的——建子次序即清单序）；否则 Q + U，Q 是真值均值（同分先验高者优先，再同取清单靠前的）。
    // flip 为真时对手子取 1 − Q。预测发生在波间、单模拟一波：没有在飞的虚损失，真值均值就是 ValueSum/Visits，
    // FPU（父均值起底）覆盖不到——未访问的子走的是第一条铁则。
    private static int PredictRootChild(Search search, IReadOnlyList<RootChildView> children, int rootPlayerId, bool flip)
    {
        int untried = -1;
        float untriedPrior = -1f;
        double sqrtLog = Math.Sqrt(Math.Log(Math.Max(1, search.Completed)));
        double bestScore = double.NegativeInfinity;
        float bestPrior = -1f;
        int best = -1;
        foreach (RootChildView child in children)
        {
            if (child.Visits == 0)
            {
                if (child.Prior > untriedPrior) { untriedPrior = child.Prior; untried = child.ActionIndex; }
                continue;
            }
            double q = child.ValueSum / child.Visits;
            if (flip && child.ActorId != rootPlayerId) q = 1.0 - q;
            double u = search.Exploration * child.Prior * sqrtLog / (1 + child.Visits);
            double score = q + u;
            if (score > bestScore || (score == bestScore && child.Prior > bestPrior))
            {
                bestScore = score;
                bestPrior = child.Prior;
                best = child.ActionIndex;
            }
        }
        return untried >= 0 ? untried : best;
    }

    // ⑨ 带世界的 mcts 打 6 局：每次克隆后、每次装世界后的 AfterClone 调用都跑 Invariants.Check。
    // 返回违例数（0 才对）；顺便钉住两次调用都发生、装世界确实走过。再直接克隆＋装一个采样世界查一遍（不经搜索）。
    private static int ZoneInvariantsOnClones(string model, DeckList mine, DeckList theirs,
        IReadOnlyList<string> theirsList, IReadOnlyList<string> mineList)
    {
        int cloneCalls = 0, violationCount = 0, searched = 0, worlds = 0;
        var firstViolations = new List<string>();
        try
        {
            Search.AfterClone = game =>
            {
                cloneCalls++;
                IReadOnlyList<string> problems = Invariants.Check(game);
                violationCount += problems.Count;
                foreach (string problem in problems)
                    if (firstViolations.Count < 8) firstViolations.Add(problem);
            };
            for (int game = 0; game < Games; game++)
            {
                int seed = 63001 + game;
                var first = new MctsPolicy(new OnnxEvaluator(model), seed * 7919 + 1, Simulations, theirsList);
                var second = new MctsPolicy(new OnnxEvaluator(model), seed * 7919 + 2, Simulations, mineList);
                Runner.Play(new GameSpec(mine, theirs, seed, 1), first, second);
                searched += first.Decisions + second.Decisions;
                worlds += first.WorldsSampled + second.WorldsSampled;
            }
        }
        finally
        {
            Search.AfterClone = null;   // 失败也要把钩子置回 null
        }
        Check(searched > 0, $"the six zone-invariant games searched at least one decision ({searched})");
        Check(worlds > 0, $"the six zone-invariant games installed at least one sampled world ({worlds})");
        // 每个装进副本的世界在克隆后和装后各调一次钩子（没抽世界的槽只调克隆后那次）。
        Check(cloneCalls >= worlds * 2,
            $"the hook fired after every clone and every world install ({cloneCalls} calls for {worlds} worlds)");
        Check(violationCount == 0,
            $"zone invariants hold on every simulation clone and installed world ({violationCount} violations, {cloneCalls} calls)"
            + (firstViolations.Count == 0 ? "" : ": " + string.Join("; ", firstViolations)));
        Console.WriteLine($"zone invariants ⑨ over search: {cloneCalls} AfterClone calls ({worlds} sampled worlds, {searched} decisions),"
            + $" {violationCount} violations");

        ZoneInvariantsAfterWorldInstall(mine, theirs, theirsList);
        return violationCount;
    }

    // ⑨ 普通对局（不经搜索）：照 Search 的装法先克隆再抽世界装进副本，两次 Invariants.Check 都为空。
    private static void ZoneInvariantsAfterWorldInstall(DeckList mine, DeckList theirs, IReadOnlyList<string> theirsList)
    {
        var (game, actor, legal) = Decision(mine, theirs, 63001);
        Check(legal.Count > 0, "the direct clone scenario has a legal decision");
        Controller them = actor.PlayerId == 1 ? game.Player2 : game.Player1;
        IReadOnlyList<string> theirTrueList = actor.PlayerId == 1
            ? theirsList : mine.Cards.Select(card => card.Id).ToList();
        Game clone = game.CloneForSimulation(63001);
        IReadOnlyList<string> cloneProblems = Invariants.Check(clone);
        Check(cloneProblems.Count == 0,
            $"the fresh simulation clone satisfies the zone invariants ({cloneProblems.Count} problems: {string.Join("; ", cloneProblems)})");
        WorldSample sample = WorldSampler.Sample(game, them, null, theirTrueList, 63001UL);
        Controller cloneThem = clone.Player1.PlayerId == them.PlayerId ? clone.Player1 : clone.Player2;
        HiddenZoneRules.Install(clone, cloneThem, sample);
        IReadOnlyList<string> installedProblems = Invariants.Check(clone);
        Check(installedProblems.Count == 0,
            $"the clone with a sampled world installed satisfies the zone invariants ({installedProblems.Count} problems: {string.Join("; ", installedProblems)})");
        Console.WriteLine($"zone invariants ⑨ direct clone and install: {cloneProblems.Count} + {installedProblems.Count} problems");
    }
}
