using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 网络策略在模拟器这一边的接线（sim/league/NeuralPolicy.cs）：编码怎么摆进模型的输入、输出怎么读、只在动作行里挑、
// 换牌怎么合成一个决定、不硬答的时候退回贪心并且计数、同一个模型同一个种子打出来同一局。
// 用的是 tests/league-tools/data/tiny-policy.onnx（tools/league/train/fixture.py 生成的、没有网络的小模型）：
// 每个动作行的分数就是动作的种类编号，胜率恒为 0.5，换牌全留。真模型和训练器那边的对拍是另一件事（tools/league/train/parity.py）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class NeuralPolicyProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Model()
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        string model = Path.Combine(root, "tests", "league-tools", "data", "tiny-policy.onnx");
        Check(File.Exists(model), "the tiny policy model is in the tree (" + model + ")");
        return model;
    }

    [GroupProof("league-neural-policy")]
    internal static void Run()
    {
        string model = Model();
        WithoutAModelItRefuses(model);
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        DeckList other = decks.First(deck => deck.Id != boarlock.Id && deck.Archetype.Contains("Warrior", StringComparison.OrdinalIgnoreCase) && deck.Cards.All(card => card.Implemented));
        (int decisions, int fallbacks, int unfinished) = SameModelPlaysTheSameGame(boarlock, other, model);
        TooManyActionsFallBack(model);
        RepeatGuard(model);
        Check(decisions > 60, $"the neural policy decided often enough to mean something ({decisions})");
        Console.WriteLine($"PASS league neural policy: the inputs are packed and the outputs read so that only action rows are picked, a mulligan"
            + $" becomes one keep decision, a missing model is refused, too many legal actions fall back to the greedy policy and are counted,"
            + $" an action the model keeps picking is taken away after {NeuralPolicy.RepeatLimit} times in a turn,"
            + $" and the same model with the same seeds plays the same games; {decisions} decisions, {fallbacks} fallbacks,"
            + $" {unfinished} of 3 games not finished");
    }

    private static void WithoutAModelItRefuses(string model)
    {
        bool refused = false;
        try { Policies.Create("neural", 1); }
        catch (ArgumentException) { refused = true; }
        Check(refused, "the neural policy without a model file is refused when it is created");
        refused = false;
        try { new NeuralPolicy(Path.Combine(Path.GetDirectoryName(model), "no-such-model.onnx"), 1); }
        catch (Exception error) when (error is not Proof.Failure) { refused = true; }
        Check(refused, "a model file that is not there is refused when it is created");
    }

    // 同一个小模型、同样的种子，两个策略实例各打一遍三局：每局的结果一样。顺便检查接线：挑的总是种类编号最大的动作，
    // 换牌全留，胜率读得到，没有退回贪心。
    private static (int Decisions, int Fallbacks, int Unfinished) SameModelPlaysTheSameGame(DeckList boarlock, DeckList other, string model)
    {
        int decisions = 0, fallbacks = 0, unfinished = 0;
        for (int seed = 1; seed <= 3; seed++)
        {
            var policy = new NeuralPolicy(model, seed);
            var spec = new GameSpec(boarlock, other, seed, seed % 2 + 1);
            GameResult one = Runner.Play(spec, new Checking(policy), new GreedyPolicy(seed * 2 + 1), check: true);
            GameResult two = Runner.Play(spec, new NeuralPolicy(model, seed), new GreedyPolicy(seed * 2 + 1), check: true);
            Check(one.Winner == two.Winner && one.Turns == two.Turns && one.Actions == two.Actions && one.Finished == two.Finished,
                $"seed {seed}: the same model plays the same game twice ({one.Winner}/{one.Turns}/{one.Actions} against {two.Winner}/{two.Turns}/{two.Actions})");
            Check(policy.Decisions > 0, $"seed {seed}: the neural policy made decisions");
            decisions += policy.Decisions;
            fallbacks += policy.Fallbacks;
            if (!one.Finished) unfinished++;
        }
        Check(fallbacks == 0, $"the tiny model answers every decision ({fallbacks} fallbacks)");
        return (decisions, fallbacks, unfinished);
    }

    private static void TooManyActionsFallBack(string model)
    {
        var game = LeagueCardsProof.NewGame(true, "CS2_200");
        var policy = new NeuralPolicy(model, 1);
        List<PlayerTask> many = Enumerable.Range(0, Observation.MaxActions + 30).Select(_ => (PlayerTask)EndTurnTask.Any(game.Player1)).ToList();
        PlayerTask task = policy.Choose(game, game.Player1, many);
        Check(policy.LastWasFallback && policy.Fallbacks == 1 && task is EndTurnTask, "more legal actions than the cap fall back to the greedy policy, once, and it is counted");
        Check(float.IsNaN(policy.LastValue), "a fallback reports no value");
    }

    // 护栏：同一个回合里，一种动作挑够了 RepeatLimit 次就不再给它挑，换另一种；只剩这一种（挂着的选择）时照原样给；换一局重新数。
    // 两个动作都只是拿来挑，不做。
    private static void RepeatGuard(string model)
    {
        var game = LeagueCardsProof.NewGame(true, "CS2_200");
        var policy = new NeuralPolicy(model, 1);
        var legal = new List<PlayerTask> { EndTurnTask.Any(game.Player1), ConcedeTask.Any(game.Player1) };
        PlayerTask first = policy.Choose(game, game.Player1, legal);
        for (int i = 2; i <= NeuralPolicy.RepeatLimit; i++)
            Check(policy.Choose(game, game.Player1, legal) == first, $"decision {i} of the turn: the model still gets its pick");
        Check(policy.Guarded == 0, "nothing is taken away up to the limit");
        PlayerTask later = policy.Choose(game, game.Player1, legal);
        Check(later != null && later != first && legal.Contains(later) && policy.Guarded == 1,
            $"after {NeuralPolicy.RepeatLimit} times the same action is not offered again in this turn");
        for (int i = 0; i < 4; i++)
            Check(policy.Choose(game, game.Player1, legal) == later, "the other action keeps being offered");
        Check(policy.Guarded == 5, "each decision that lost an action is counted (" + policy.Guarded + ")");
        Check(policy.Choose(game, game.Player1, new List<PlayerTask> { first }) == first && policy.Guarded == 5,
            "a choice whose only options are over the limit is answered anyway");
        var other = LeagueCardsProof.NewGame(true, "CS2_200");
        PlayerTask again = policy.Choose(other, other.Player1, new List<PlayerTask> { EndTurnTask.Any(other.Player1), ConcedeTask.Any(other.Player1) });
        Check(again.PlayerTaskType == first.PlayerTaskType && policy.Guarded == 5, "another game counts from zero");
    }

    private sealed class Checking : IPolicy
    {
        private readonly NeuralPolicy _inner;
        public Checking(NeuralPolicy inner) => _inner = inner;
        public string Name => "checking " + _inner.Name;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            PlayerTask task = _inner.Choose(game, player, legal);
            Check(task != null && legal.Contains(task), "the neural policy names a legal action");
            Check(_inner.LastValue == 0.5f, "the model's value reaches the policy (" + _inner.LastValue + ")");
            if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            {
                Observation observation = Observation.Build(game, player, legal);
                Check(!_inner.LastWasFallback && task is ChooseTask pick && pick.Choices.Count == observation.Hand,
                    $"the mulligan keeps every hand row ({(task is ChooseTask kept ? kept.Choices.Count : -1)} of {observation.Hand})");
            }
            else if (!_inner.LastWasFallback)
                Check(task.PlayerTaskType == legal.Max(option => option.PlayerTaskType),
                    $"the tiny model's pick is the action with the highest task type ({task.PlayerTaskType} of {string.Join("/", legal.Select(option => option.PlayerTaskType))})");
            return task;
        }
    }
}
