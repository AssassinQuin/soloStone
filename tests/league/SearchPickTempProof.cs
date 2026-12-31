using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 终选温度采样（sim/league/Search.cs 的 SOLOSTONE_PICK_TEMP / SOLOSTONE_PICK_TEMP_MOVES 门控开关，缺省关；
// search-pick-temp）：τ>0 时终选从原始访问分布 p_i ∝ visits^(1/τ) 抽一个（τ=1 纯按访问比例；τ→0 逼近访问
// 最大者），MOVES>0 时只对每局前 N 个该座位的决定生效。这里钉住：① τ=0（关）时逐位回到 argmax 路径——
// Gumbel 关的回退路径上从公开读数复算「访问最多、并列按先验高」的终选并逐位对上，同种子两次全同；
// τ=1e-9（极限）落在访问最大者上（Gumbel 开关两路都钉）；② τ=1 时终选动作的经验分布（160 个种子的
// 独立抽签汇总）在访问分布的期望周围 10σ 之内、ΣS = 种子数、零访问的动作一次都不被抽中（合法集外/
// 支持集外永不被选中）、抽中的动作不止一个（不是变相 argmax）；③ 窗口——Search 级 MoveIndex ≥ MOVES
// 逐位回到 argmax、窗口内同种子重放同一签；MctsPolicy 的接线：按局数好的决定号 k 传给搜索，搜索种子是
// MctsPolicy.DecisionSeed(座位种子, k)（随机流按决定分开：同一局里两个形状相同的根不再吃同一份噪声和同一支签），
// 窗口内（k &lt; MOVES）的终选等于以这个派生种子独立建搜索、MoveIndex = k 重放的那一签，窗外等于同种子搜索的 argmax；
// ④ 签在第一次读 ChosenIndex 时抽一次并缓存（同一实例读两次同一个动作）；⑤ 没有产出（全部模拟作废）时温度路径
// 也回 -1。样本答案（改进策略量化计数）的合同不动——开关只换终选。场景用评估器桩（不起 ONNX）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SearchPickTempProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Simulations = 16;
    private const int EmpiricalSeeds = 160;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("search-pick-temp")]
    internal static void Run()
    {
        string meta = DeckList.FindFile(MetaFile);
        Archetypes.Load(meta);
        DeckList boarlock = DeckList.AllFromMetaFile(meta).First(deck => deck.Id == CommandLine.Boarlock);
        TempOffIsTheArgmaxBaseline(boarlock);
        TinyTempLandsOnTheVisitLeader(boarlock);
        EmpiricalMatchesTheVisitDistribution(boarlock);
        MovesWindowGatesTheTemperature(boarlock);
        Console.WriteLine("PASS search-pick-temp: with the pick temperature off (or tau=0) the final pick stays bitwise"
            + " the argmax path (recomputed from public readings on the fallback path, byte-identical reruns);"
            + " tau->0 lands on the most-visited action on both gumbel modes; tau=1 over 160 seeds samples the visit"
            + " distribution within ten sigma of its expectation with every draw inside the visited support"
            + " (zero-visit actions are never picked) and more than one action drawn;"
            + " the moves window keeps the sampled picks inside the first N decisions of the seat's game and the argmax"
            + " outside (search-level and through the mcts policy's per-game counter, each decision searching under its"
            + " own derived seed), the draw is cached across reads,"
            + " and a search without output still names no action");
    }

    // ① τ 关（0）逐位等于 argmax：Gumbel 关的回退路径上复算「访问最多、并列按先验高、再同取清单靠前」；
    // 同种子两次逐位同；全部模拟作废时温度开着也回 -1。
    private static void TempOffIsTheArgmaxBaseline(DeckList deck)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(deck, 11);
        WithPick(0, 0, () => WithGumbel(false, () =>
        {
            LeagueSim.Search one = RunSearch(game, actor, legal, 111);
            LeagueSim.Search two = RunSearch(game, actor, legal, 111);
            int[] visits = one.RawVisitCounts;
            int chosen = one.ChosenIndex;
            Check(one.RootPriors.SequenceEqual(two.RootPriors) && two.ChosenIndex == chosen,
                "tau=0 reruns the same tree and the same pick");
            int best = -1, bestVisits = 0;
            float bestPrior = -1f;
            for (int i = 0; i < visits.Length; i++)
            {
                if (visits[i] <= 0) continue;
                if (visits[i] > bestVisits || (visits[i] == bestVisits && one.RootPriors[i] > bestPrior))
                {
                    bestVisits = visits[i];
                    bestPrior = one.RootPriors[i];
                    best = i;
                }
            }
            Check(chosen == best,
                $"tau=0 stays the argmax pick with the prior tie-break ({chosen} against {best})");
        }));
        // 没有产出（评估器全抛）时温度开着也回 -1：退回的合同不被采样破坏。
        WithPick(1, 0, () => WithGumbel(false, () =>
        {
            var voided = new LeagueSim.Search(game, actor, legal, new ThrowingEvaluator(), 3, 4) { WaveSize = 1 };
            for (int i = 0; i < 4 && !voided.Done; i++) voided.Step();
            Check(voided.Completed == 0 && voided.ChosenIndex == -1,
                "a search without output names no action even with the temperature on");
        }));
    }

    // ② τ→0 极限：τ=1e-9 的签落在访问最大者上（Gumbel 开、关两路都钉；访问并列时取其一即可）。
    private static void TinyTempLandsOnTheVisitLeader(DeckList deck)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(deck, 11);
        foreach (bool gumbel in new[] { true, false })
            WithPick(1e-9, 0, () => WithGumbel(gumbel, () =>
            {
                LeagueSim.Search search = RunSearch(game, actor, legal, 222);
                int[] raw = search.RawVisitCounts;
                int chosen = search.ChosenIndex;
                Check(chosen >= 0 && chosen < legal.Count,
                    $"tau 1e-9 (gumbel {gumbel}) names a legal action ({chosen} of {legal.Count})");
                Check(raw[chosen] == raw.Max(),
                    $"tau 1e-9 (gumbel {gumbel}) lands on a most-visited action ({raw[chosen]} of max {raw.Max()})");
            }));
    }

    // ③ τ=1 的经验分布：160 个种子（同决定点、各自整棵树）各抽一签，汇总后按动作比对访问分布的期望——
    // |S−E| ≤ 10√E + 5（E 是各树访问比例的期望和；二项式方差 ≤ E，10σ 对抖动留足余量）；E=0 的动作一次
    // 都不被抽中（支持集外永不被选中）；每个签都在带访问的动作上、在合法清单里、同一实例读两次同一签；
    // 抽中的动作不止一个（不是变相 argmax）。
    private static void EmpiricalMatchesTheVisitDistribution(DeckList deck)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(deck, 11);
        WithPick(1, 0, () =>
        {
            SampleArm(game, actor, legal, 7000, gumbel: true, minDistinct: 3);    // Gumbel 开（缺省）：候选集内的访问分布
            SampleArm(game, actor, legal, 7500, gumbel: false, minDistinct: 2);   // 回退路径：全部合法动作上的访问分布
        });
    }

    private static void SampleArm(Game game, Controller actor, List<PlayerTask> legal, int firstSeed, bool gumbel, int minDistinct)
    {
        var drawn = new int[legal.Count];
        var expected = new double[legal.Count];
        var distinct = new HashSet<int>();
        WithGumbel(gumbel, () =>
        {
            for (int s = 0; s < EmpiricalSeeds; s++)
            {
                LeagueSim.Search search = RunSearch(game, actor, legal, firstSeed + s);
                int[] raw = search.RawVisitCounts;
                int visits = raw.Sum();
                Check(visits == search.Completed && visits > 0,
                    $"seed {firstSeed + s}: the raw visits cover every completed simulation ({visits} of {search.Completed})");
                int chosen = search.ChosenIndex;
                int repeat = search.ChosenIndex;   // 签的缓存：同一实例读两次同一个动作
                Check(chosen >= 0 && chosen < legal.Count && raw[chosen] > 0 && chosen == repeat,
                    $"seed {firstSeed + s}: the pick is a cached, visited, legal action (chosen {chosen}, visits {raw[chosen]})");
                drawn[chosen]++;
                distinct.Add(chosen);
                for (int i = 0; i < legal.Count; i++) expected[i] += (double)raw[i] / visits;
            }
        });
        Check(drawn.Sum() == EmpiricalSeeds,
            $"every seed drew exactly one action ({drawn.Sum()} of {EmpiricalSeeds}, gumbel {gumbel})");
        for (int i = 0; i < legal.Count; i++)
        {
            if (expected[i] == 0)
                Check(drawn[i] == 0,
                    $"action {i} (gumbel {gumbel}) sits outside the visit support and is never picked");
            else
                Check(Math.Abs(drawn[i] - expected[i]) <= 10 * Math.Sqrt(expected[i]) + 5,
                    $"action {i} (gumbel {gumbel}) draws near its visit share ({drawn[i]} drawn against {expected[i]:G2} expected"
                    + $", bound {10 * Math.Sqrt(expected[i]) + 5:G1})");
        }
        Check(distinct.Count >= minDistinct,
            $"the picks spread over several actions (gumbel {gumbel}: {distinct.Count} distinct, not a disguised argmax)");
    }

    // ④ 窗口：Search 级——MOVES=2 时 MoveIndex 0/1 各自重放同一个签，MoveIndex ≥ 2 逐位回到 argmax；
    // MctsPolicy 的接线——同一局里数好的决定号 k 传给搜索，搜索种子是 MctsPolicy.DecisionSeed(座位种子, k)
    // （随机流按决定分开：以前每个决定都拿座位种子原样进搜索，同一局里形状相同的根吃同一份噪声和同一支签，
    // 所以旧合同是「第 1 个决定重放第 0 个决定的那一签」；现在每个决定各有一棵树、一支签，对照搜索必须用
    // 同一个派生种子建）：窗口内（0/1）的终选等于以 DecisionSeed(444, k) 独立建搜索、MoveIndex = k 重放的签，
    // 窗外（2）等于以 DecisionSeed(444, 2) 建的搜索的 argmax。
    private static void MovesWindowGatesTheTemperature(DeckList deck)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(deck, 11);

        int argmax = default, insideFirst = default, insideSecond = default, insideRepeat = default, outside = default;
        WithPick(1, 2, () => WithGumbel(false, () =>
        {
            WithPick(0, 0, () => argmax = RunSearch(game, actor, legal, 333).ChosenIndex);   // τ=0 的 argmax 基线
            insideFirst = RunAt(game, actor, legal, 333, moveIndex: 0).ChosenIndex;
            insideSecond = RunAt(game, actor, legal, 333, moveIndex: 1).ChosenIndex;
            insideRepeat = RunAt(game, actor, legal, 333, moveIndex: 0).ChosenIndex;
            outside = RunAt(game, actor, legal, 333, moveIndex: 2).ChosenIndex;
        }));
        Check(insideFirst == insideRepeat,
            $"the in-window draw replays the same pick for the same seed ({insideFirst} against {insideRepeat})");
        Check(outside == argmax,
            $"outside the moves window the pick is bitwise the argmax ({outside} against {argmax})");

        // 随机流的粒度：MctsPolicy 的第 k 个决定用 DecisionSeed(座位种子, k) 建搜索——第 0 个决定就是座位种子
        // （只做一个决定的调用方逐位不变），之后每个决定一个新种子。
        Check(MctsPolicy.DecisionSeed(444, 0) == 444
            && MctsPolicy.DecisionSeed(444, 1) != 444
            && MctsPolicy.DecisionSeed(444, 1) != MctsPolicy.DecisionSeed(444, 2),
            "the policy derives a distinct search seed per decision (decision 0 keeps the seat seed)");

        // MctsPolicy 接线：温度座位同一局里三个决定占号 0/1/2——静态旗标在整个驱动段保持开着（静态是进程级的），
        // 关旗标的对照在嵌套的 WithPick(0,0) 里跑。
        // 签在旗标作用域内读：ChosenIndex 抽签按当时的静态旗标走路径，作用域外读会对非 Gumbel 树走 Gumbel 路（无候选，-1）。
        int outsideArgmax = default;
        int insidePick0 = default, insidePick1 = default;
        WithPick(1, 2, () => WithGumbel(false, () =>
        {
            insidePick0 = RunAt(game, actor, legal, MctsPolicy.DecisionSeed(444, 0), moveIndex: 0).ChosenIndex;
            insidePick1 = RunAt(game, actor, legal, MctsPolicy.DecisionSeed(444, 1), moveIndex: 1).ChosenIndex;
            WithPick(0, 0, () => outsideArgmax = RunSearch(game, actor, legal, MctsPolicy.DecisionSeed(444, 2)).ChosenIndex);
        }));
        PlayerTask pick0 = null, pick1 = null, pick2 = null, mirrored = null;
        int lastChosen = default;
        WithPick(1, 2, () => WithGumbel(false, () =>
        {
            var on = new MctsPolicy(new KindEvaluator(), 444, Simulations);
            pick0 = on.Choose(game, actor, legal);
            pick1 = on.Choose(game, actor, legal);
            pick2 = on.Choose(game, actor, legal);
            lastChosen = on.LastChosen;
            // 关温度的对照走同一个决定号：第 2 个决定同样用 DecisionSeed(444, 2) 建 argmax 搜索。
            WithPick(0, 0, () =>
            {
                var off = new MctsPolicy(new KindEvaluator(), 444, Simulations);
                off.Choose(game, actor, legal);
                off.Choose(game, actor, legal);
                mirrored = off.Choose(game, actor, legal);
            });
        }));
        Check(IndexIn(legal, pick0) == insidePick0,
            $"the policy's first decision carries the in-window sample ({IndexIn(legal, pick0)} against {insidePick0})");
        Check(IndexIn(legal, pick1) == insidePick1,
            $"the policy's second decision carries the in-window sample of its own seed ({IndexIn(legal, pick1)} against {insidePick1})");
        Check(IndexIn(legal, pick2) == outsideArgmax,
            $"the policy's third decision is outside the window and picks the argmax ({IndexIn(legal, pick2)} against {outsideArgmax})");
        Check(lastChosen == IndexIn(legal, pick2),
            "the policy's LastChosen restates the final pick");
        Check(ReferenceEquals(mirrored, pick2),
            "a policy with the temperature off picks the same action on the same decision number outside the window");
    }

    // —— 场景帮手 ——

    /// <summary>旗标卫生：临时改温度配置，跑完（抛了也一样）还原——静态配置是进程级的，后面的场景不吃残留。</summary>
    private static void WithPick(double temp, int moves, Action scenario)
    {
        double saveTemp = Search.PickTemp;
        int saveMoves = Search.PickTempMoves;
        Search.PickTemp = temp;
        Search.PickTempMoves = moves;
        try { scenario(); }
        finally
        {
            Search.PickTemp = saveTemp;
            Search.PickTempMoves = saveMoves;
        }
    }

    /// <summary>旗标卫生：临时切 Gumbel（温度 proof 的回退路臂），跑完还原。</summary>
    private static void WithGumbel(bool on, Action scenario)
    {
        bool save = Search.Gumbel;
        Search.Gumbel = on;
        try { scenario(); }
        finally { Search.Gumbel = save; }
    }

    /// <summary>在真对局的决定点上建一次带温度配置的搜索（评估器桩、16 模拟、顺序波），推进到完成。</summary>
    private static LeagueSim.Search RunAt(Game game, Controller actor, List<PlayerTask> legal, int seed, int moveIndex)
    {
        var search = new LeagueSim.Search(game, actor, legal, new KindEvaluator(), seed, Simulations)
        {
            WaveSize = Simulations,
            PickTempMoveIndex = moveIndex,
        };
        while (!search.Done) search.Step();
        Check(search.Completed == Simulations && search.Voided == 0,
            $"the temperature scenario completed every simulation ({search.Completed} of {Simulations}, {search.Voided} voided)");
        return search;
    }

    private static LeagueSim.Search RunSearch(Game game, Controller actor, List<PlayerTask> legal, int seed) =>
        RunAt(game, actor, legal, seed, moveIndex: 0);

    /// <summary>一局真对局走到第一回合的可搜索决定（换牌两边全留、法力顶满），供 Search 直接构造。</summary>
    private static (Game Game, Controller Actor, List<PlayerTask> Legal) Decision(DeckList deck, int seed)
    {
        Game game = Runner.NewGame(new GameSpec(deck, deck, Seed: seed, FirstPlayer: 1));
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

    private static int IndexIn(IReadOnlyList<PlayerTask> legal, PlayerTask task)
    {
        for (int i = 0; i < legal.Count; i++)
            if (ReferenceEquals(legal[i], task)) return i;
        return -1;
    }

    /// <summary>logits 随动作行下标变化的评估器桩（值随动作数微变，让各子分得开），不起 ONNX。</summary>
    private sealed class KindEvaluator : IEvaluator
    {
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
            {
                int count = Math.Max(1, batch[i].ActionCount);
                var logits = new float[count];
                float value = 0.25f + 0.05f * (count % 4);
                for (int a = 0; a < count; a++) logits[a] = 0.4f * (a % 5) - 0.8f;
                results[i] = new EvaluatorResult
                {
                    Logits = logits, Value = value, WinNow = value, LoseSoon = value,
                    Keep = new float[10], Belief = new float[Observation.MaxCandidates], Unseen = 0,
                };
            }
            return results;
        }

        void IDisposable.Dispose() { }
    }

    /// <summary>恒抛异常的评估器桩：每一次模拟都作废（温度开着时的退回合同）。</summary>
    private sealed class ThrowingEvaluator : IEvaluator
    {
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch) =>
            throw new InvalidOperationException("the stub evaluator refuses every leaf");

        void IDisposable.Dispose() { }
    }
}
