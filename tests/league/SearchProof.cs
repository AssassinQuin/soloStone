using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 蒙特卡洛树搜索对象化（sim/league/Search.cs + MctsPolicy.cs，value-network V2 第 3 步，设计表 2026-12-17 §8）：
// 树由策略头的先验引导（PUCT），叶子由价值截断，没有 rollout。这里钉住：
// 同一个种子和模拟数建出同一棵树、选同一个动作，一局 mcts 内战打两遍结果逐项相同；
// 候选访问数的和 = 根的访问数；fixture 的分数是动作的种类码，访问数向种类码最大的动作倾斜；
// 根价值和候选价值都在 0..1；评估器恒抛 → 每次模拟作废、整个决定退回合法清单第一项并记 "game clone failed"；
// 叶子报「没见过的卡」→ 值按 0.5 回传并计数；换牌走评估器的换牌头（fixture 全留）；
// 一回合里同一种动作挑满 NeuralPolicy.RepeatLimit 次后不再给它挑（护栏和 NeuralPolicy 同一条规则）。
// 评估器用 tests/league-tools/data/tiny-policy.onnx（tools/league/train/fixture.py 生成的、没有网络的小模型，
// 主代理重生成后的格式 3 fixture）：logits = 动作行的种类码，value 随状态行微变（都在 0.5 附近），keep 全留，unseen 恒 0。
// 拒答和作废的路径用本文件里的 IEvaluator 桩直接配 Search 测（fixture 造不出它们）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SearchProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Simulations = 16;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Model()
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        string model = Path.Combine(root, "tests", "league-tools", "data", "tiny-policy.onnx");
        Check(File.Exists(model), "the tiny policy model is in the tree (" + model + ")");
        return model;
    }

    [GroupProof("league-search")]
    internal static void Run()
    {
        string model = Model();
        Archetypes.Load(DeckList.FindFile(MetaFile));
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        SameSeedPlaysTheSameGame(boarlock, model);
        (Game game, Controller actor, List<PlayerTask> legal) = RealDecision(boarlock, 11);
        PriorsAndValueRange(game, actor, legal, model);
        Refusals(game, actor, legal, model);
        MulliganKeepsEverything(boarlock, model);
        RepeatGuard(model);
        Console.WriteLine("PASS league search: the mcts policy drives the pinned Search (policy-head priors, value-truncated leaves, no rollouts);"
            + " the same seed and simulation count rebuilt the same tree and the same mirror game twice;"
            + " candidate visits add up to the root's visits and the kind-code priors steered the pick to the highest kind code;"
            + " root and candidate values stay in 0..1;"
            + " an evaluator that always throws voids every simulation and the policy falls back to the first legal action with \"game clone failed\";"
            + " leaves that report unseen cards are backed up as 0.5 and counted;"
            + " the mulligan keeps the whole hand through the evaluator's keep head;"
            + $" and the repeat guard stops offering the same action after {NeuralPolicy.RepeatLimit} picks in one turn");
    }

    // 同种子同决定：一局 mcts 内战（fixture 模型，两边都是 mcts，16 次模拟）打两遍（策略、种子全部一样，每遍新建），
    // 赢家、回合数、动作数相同。
    private static void SameSeedPlaysTheSameGame(DeckList deck, string model)
    {
        var spec = new GameSpec(deck, deck, Seed: 7, FirstPlayer: 1);
        GameResult one = Mirror(spec, model);
        GameResult two = Mirror(spec, model);
        Check(one.Finished && two.Finished, $"both mirror games finished ({one.Error ?? "-"} / {two.Error ?? "-"})");
        Check(one.Winner == two.Winner && one.Turns == two.Turns && one.Actions == two.Actions,
            $"the same seed and policies played the same game twice ({one.Winner}/{one.Turns}/{one.Actions} against {two.Winner}/{two.Turns}/{two.Actions})");
        Check(one.Actions > 10, $"the mirror game ran long enough to mean something ({one.Actions} actions)");
    }

    private static GameResult Mirror(GameSpec spec, string model)
    {
        // 直接按钉住的构造签名建（Policies.Create 的 mcts 分支也是这一个签名）。
        IPolicy first = new MctsPolicy(new OnnxEvaluator(model), spec.Seed * 7919 + 1, Simulations);
        IPolicy second = new MctsPolicy(new OnnxEvaluator(model), spec.Seed * 7919 + 2, Simulations);
        return Runner.Play(spec, first, second);
    }

    // 一局真对局走到第一回合的可搜索决定（换牌两边全留、法力顶满），供 Search 直接构造。
    private static (Game Game, Controller Actor, List<PlayerTask> Legal) RealDecision(DeckList deck, int seed)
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
        MechanicProof.Mana(actor, 10);   // 法力顶满：手上的牌都出得起，决定清单足够长
        legal = Runner.Legal(game);
        Check(legal.Count > 1, $"the decision point has more than one legal action ({legal.Count})");
        return (game, actor, legal);
    }

    // 先验生效 + 值域 + 树级确定性：Search 直接构造在真对局的决定点上（fixture 模型）。
    private static void PriorsAndValueRange(Game game, Controller actor, List<PlayerTask> legal, string model)
    {
        var search = new Search(game, actor, legal, new OnnxEvaluator(model), 11, Simulations);
        while (!search.Done) search.Step();
        int[] visits = search.VisitCounts;
        Check(visits.Length == legal.Count, "the visit counts are laid out in the legal order");
        Check(visits.Sum() == search.Completed,
            $"candidate visits add up to the root's ({visits.Sum()} against {search.Completed} completed simulations)");
        Check(search.Completed == Simulations && search.Voided == 0,
            $"every simulation completed ({search.Completed} of {Simulations}, {search.Voided} voided)");
        Check(search.RefusedLeaves == 0, "the fixture model refuses no leaf");
        int chosen = search.ChosenIndex;
        Check(chosen >= 0 && chosen < legal.Count, "the search chose a legal action");
        PlayerTask pick = legal[chosen];
        Check((int)pick.PlayerTaskType == legal.Max(option => (int)option.PlayerTaskType),
            $"the kind-code priors steered the visits to the highest kind code ({pick.PlayerTaskType} of "
            + string.Join("/", legal.Select(option => option.PlayerTaskType).Distinct().OrderBy(x => x)) + ")");
        foreach (float mean in search.MeanValues)
            Check(float.IsNaN(mean) || mean is >= 0f and <= 1f, "every candidate's mean value is in 0..1 or unset");
        Check(search.RootValue is >= 0f and <= 1f, $"the root value is in 0..1 ({search.RootValue})");
        Check(search.CloneMs >= 0 && search.TreeMs >= 0 && search.EvalMs >= 0, "the phase counters are readable");

        // 同一个种子和模拟数再来一次：同一棵树、同一个动作。
        var again = new Search(game, actor, legal, new OnnxEvaluator(model), 11, Simulations);
        while (!again.Done) again.Step();
        Check(again.ChosenIndex == chosen && again.VisitCounts.SequenceEqual(visits) && again.RootValue == search.RootValue,
            "the same seed and simulation count rebuilt the same tree and picked the same action");
    }

    // 拒答与作废：评估器恒抛（每次模拟作废，整个决定退回第一项）、恒报 unseen（叶子按 0.5 回传并计数）。
    // fixture 造不出这两条，桩直接配 Search（也包一层 MctsPolicy 钉退回）。
    private static void Refusals(Game game, Controller actor, List<PlayerTask> legal, string model)
    {
        var voided = new Search(game, actor, legal, new ThrowingEvaluator(), 3, 4);
        for (int i = 0; i < 4 && !voided.Done; i++) voided.Step();
        Check(voided.Completed == 0 && voided.Voided == 4,
            $"an evaluator that always throws voids every simulation ({voided.Completed} completed, {voided.Voided} voided)");
        Check(float.IsNaN(voided.RootValue), "a search without output reports no root value");
        Check(voided.ChosenIndex == -1, "a search without output names no action");

        var policy = new MctsPolicy(new ThrowingEvaluator(), 3, 4);
        PlayerTask task = policy.Choose(game, actor, legal);
        Check(ReferenceEquals(task, legal[0]) && policy.Fallbacks == 1 && policy.LastFallback == "game clone failed" && policy.LastChosen == -1,
            $"a decision whose simulations all voided falls back to the first legal action ({policy.LastFallback})");
        Check(policy.Decisions == 1 && policy.LastRootVisits == 0 && float.IsNaN(policy.LastValue)
            && policy.LastVisitCounts.All(visits => visits == 0) && policy.LastMeanValues.All(value => float.IsNaN(value)),
            "a voided decision leaves every candidate at zero visits, no root visits and no value");

        var refused = new Search(game, actor, legal, new UnseenEvaluator(), 3, 4);
        while (!refused.Done) refused.Step();
        Check(refused.Completed == 4 && refused.Voided == 0, "an unseen-reporting evaluator still completes every simulation");
        Check(refused.RefusedLeaves > 0, $"the refused leaves are counted ({refused.RefusedLeaves})");
        // 前提钉住：一次完成的模拟恰好评估一个叶子（终局、死路、400 步截断这三条出口都不走评估，直接按
        // 真实结果或平局回传）。RefusedLeaves == Completed 说明四次模拟全部停在拒答叶子上，没有一次从
        // 别的出口完成——下面的 RootValue == 0.5 才是「拒答的 0.5 回传到了根」，而不是带进了 1/0 的巧合平均。
        Check(refused.RefusedLeaves == refused.Completed,
            $"every simulation ended at a refused leaf, none at a terminal state, a dead end or the step cap ({refused.RefusedLeaves} of {refused.Completed})");
        Check(refused.RootValue == 0.5f, $"the refused leaves' 0.5 reaches the root value ({refused.RootValue})");
    }

    // 换牌走换牌头：fixture 全留 → mcts 的换牌决定留整手；不搜索、不退回。
    private static void MulliganKeepsEverything(DeckList deck, string model)
    {
        Game game = Runner.NewGame(new GameSpec(deck, deck, Seed: 5, FirstPlayer: 1));
        Controller pending = game.Player2.Choice?.ChoiceType == ChoiceType.MULLIGAN ? game.Player2 : game.Player1;
        List<PlayerTask> legal = Runner.Legal(game);
        var policy = new MctsPolicy(new OnnxEvaluator(model), 5, Simulations);
        PlayerTask task = policy.Choose(game, pending, legal);
        int hand = Observation.Build(game, pending, legal).Hand;
        Check(task is ChooseTask keep && keep.Choices.Count == hand,
            $"the mulligan keeps every hand row ({(task as ChooseTask)?.Choices.Count ?? -1} of {hand})");
        Check(policy.Fallbacks == 0 && policy.LastFallback == null && policy.Decisions == 0,
            "a mulligan is answered by the keep head without a search and without a fallback");
    }

    // 护栏：一回合里同一种动作挑满 NeuralPolicy.RepeatLimit 次后不再给它挑（换另一种），换一局重新数。
    // 动作都只是拿来挑，不做。
    private static void RepeatGuard(string model)
    {
        var game = LeagueCardsProof.NewGame(true, MechanicProof.Ogre);
        MechanicProof.Mana(game.Player1, 10);   // 手上的牌出得起、技能用得起：决定清单里有真动作可认
        var policy = new MctsPolicy(new OnnxEvaluator(model), 1, Simulations);
        List<PlayerTask> legal = Runner.Legal(game);
        Check(legal.Count > 1, $"the scenario has more than one legal action ({legal.Count})");
        PlayerTask first = policy.Choose(game, game.Player1, legal);
        Check(first != null && legal.Contains(first), "the search names a legal action");
        for (int i = 2; i <= NeuralPolicy.RepeatLimit; i++)
            Check(policy.Choose(game, game.Player1, legal) == first, $"decision {i} of the turn still picks the same action");
        PlayerTask later = policy.Choose(game, game.Player1, legal);
        Check(later != null && later != first && legal.Contains(later),
            $"after {NeuralPolicy.RepeatLimit} times one action is not picked again in this turn");
        for (int i = 0; i < 3; i++)
            Check(policy.Choose(game, game.Player1, legal) == later, "the other action keeps being picked");
        var other = LeagueCardsProof.NewGame(true, MechanicProof.Ogre);
        MechanicProof.Mana(other.Player1, 10);
        PlayerTask again = policy.Choose(other, other.Player1, Runner.Legal(other));
        Check(again != null && again.PlayerTaskType == first.PlayerTaskType, "another game counts from zero");
    }

    /// <summary>恒抛异常的评估器桩：每一次叶子评估都作废这一次模拟。</summary>
    private sealed class ThrowingEvaluator : IEvaluator
    {
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch) =>
            throw new InvalidOperationException("the stub evaluator refuses every leaf");

        void IDisposable.Dispose() { }
    }

    /// <summary>恒报「没见过的卡」的评估器桩：分数全 0（先验均匀），值恒 0.5，unseen 恒 1。</summary>
    private sealed class UnseenEvaluator : IEvaluator
    {
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            int count = Math.Max(1, batch[0].ActionCount);
            return new[]
            {
                new EvaluatorResult { Logits = new float[count], Value = 0.5f, WinNow = 0f, LoseSoon = 0f,
                    Keep = new float[10], Belief = new float[8], Route = new float[8], Unseen = 1 }
            };
        }

        void IDisposable.Dispose() { }
    }
}
