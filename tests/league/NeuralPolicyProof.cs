using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 网络策略在模拟器这一边的接线（sim/league/NeuralPolicy.cs）：编码怎么摆进格式 3 的输入张量（状态 171 行、动作 512 行、
// 九份卡组画像 deck_num/deck_valid）、输出怎么读（动作的分数在 171 个状态行之后的那段）、只在动作行里挑、换牌怎么合成一个决定、
// 不硬答的时候退回贪心并且计数、模型自带的词表和引擎这边的一张一张对（对不上报出第一处不同的位置）、
// 「没见过的卡」的拒答开关（默认开，关掉照常评估）、同一个模型同一个种子打出来同一局。
// 用的是 tests/league-tools/data/tiny-policy.onnx（tools/league/train/fixture.py 生成的、没有网络的小模型；格式 3 的 fixture
// 由主代理重生成，带 card_vocab/arch_vocab 元数据之后这些场景才过）：每个动作行的分数就是动作的种类编号，胜率恒为 0.5，
// 换牌全留，「没见过的卡」数的是 card 等于 -2 的行（恒为 0，所以拒答分支在 fixture 上只会走到通过的那一边；
// unseen>0 的退回由对拍轮的真模型验证）。真模型和训练器那边的对拍是另一件事（tools/league/train/parity.py）。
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

    // 调一段该抛 InvalidOperationException 的代码，拿回它的消息；没抛或抛错了把情况写进返回值。
    private static string ThrowsMessage(Action action)
    {
        try { action(); return null; }
        catch (InvalidOperationException error) { return error.Message; }
        catch (Exception error) { return "not an InvalidOperationException: " + error.GetType().Name + " " + error.Message; }
    }

    [GroupProof("league-neural-policy")]
    internal static void Run()
    {
        string model = Model();
        Archetypes.Load(DeckList.FindFile(MetaFile));
        WithoutAModelItRefuses(model);
        VocabularyCheck();
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        DeckList other = decks.First(deck => deck.Id != boarlock.Id && deck.Archetype.Contains("Warrior", StringComparison.OrdinalIgnoreCase) && deck.Cards.All(card => card.Implemented));
        (int decisions, int fallbacks, int unfinished) = SameModelPlaysTheSameGame(boarlock, other, model);
        TooManyActionsAreTruncated(model);
        RepeatGuard(model);
        UnseenSwitch(model, boarlock, other);
        Check(decisions > 60, $"the neural policy decided often enough to mean something ({decisions})");
        Console.WriteLine($"PASS league neural policy: the inputs are packed in the format 3 tensors (171 state rows, 512 action rows,"
            + $" nine deck profiles) and the outputs are read so that only action rows are picked, a mulligan becomes one keep decision,"
            + $" a missing model is refused, the model's vocabulary is checked against the engine's and a mismatch names the first differing position,"
            + $" more legal actions than the cap are truncated and counted, not refused,"
            + $" an action the model keeps picking is taken away after {NeuralPolicy.RepeatLimit} times in a turn,"
            + $" and the same model with the same seeds plays the same games whether or not unseen cards are refused;"
            + $" {decisions} decisions, {fallbacks} fallbacks, {unfinished} of 3 games not finished");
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

    // 词表核对（NeuralPolicy.CheckVocabulary，Session 装载时拿模型的元数据调的就是它）：两边全对不抛；
    // 差一张抛 InvalidOperationException，消息含 card vocab differs at / arch vocab differs at、位置和两边各是什么；
    // 一方到头了在共同长度那里报；空词表（旧模型没有元数据）在 0 处报。
    private static void VocabularyCheck()
    {
        string[] cards = CardIndex.Ids.ToArray();
        string[] archs = Archetypes.Table.Select(entry => entry.Name).ToArray();
        Check(cards.Length > 0 && archs.Length > 0, "both vocabularies are there to compare against");
        string passed = null;
        try { NeuralPolicy.CheckVocabulary(cards, archs); }
        catch (Exception error) { passed = error.Message; }
        Check(passed == null, "the engine's own vocabularies pass the check" + (passed == null ? "" : " (" + passed + ")"));
        int at = cards.Length / 2;
        string[] wrong = (string[])cards.Clone();
        wrong[at] = "PROOF_NOT_A_CARD";
        string cardError = ThrowsMessage(() => NeuralPolicy.CheckVocabulary(wrong, archs));
        Check(cardError != null && cardError.Contains($"card vocab differs at {at}") && cardError.Contains("PROOF_NOT_A_CARD") && cardError.Contains(cards[at]),
            $"a differing card is reported at its position {at} with both sides named ({cardError})");
        string[] shorter = cards.Take(cards.Length - 1).ToArray();
        string lengthError = ThrowsMessage(() => NeuralPolicy.CheckVocabulary(shorter, archs));
        Check(lengthError != null && lengthError.Contains($"card vocab differs at {cards.Length - 1}") && lengthError.Contains(cards.Length.ToString()),
            $"a shorter card vocabulary is reported where the model's list ends ({lengthError})");
        string[] wrongArch = (string[])archs.Clone();
        wrongArch[0] = "Not An Archetype";
        string archError = ThrowsMessage(() => NeuralPolicy.CheckVocabulary(cards, wrongArch));
        Check(archError != null && archError.Contains("arch vocab differs at 0") && archError.Contains("Not An Archetype") && archError.Contains(archs[0]),
            $"a differing archetype is reported at its position with both sides named ({archError})");
        string emptyError = ThrowsMessage(() => NeuralPolicy.CheckVocabulary(Array.Empty<string>(), Array.Empty<string>()));
        Check(emptyError != null && emptyError.Contains("card vocab differs at 0"),
            $"a model without vocabulary metadata (an old file) is refused at the first card ({emptyError})");
    }

    // 同一个小模型、同样的种子，两个策略实例各打一遍三局：每局的结果一样。顺便检查接线：挑的总是种类编号最大的动作，
    // 换牌全留，胜率读得到，没有退回贪心。Session 装载时核对元数据的词表，这里用的是重生成后带元数据的 fixture。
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

    // 合法动作超过上限（512）：截断是诊断、不是门（格式 3 的规矩）——决定照答，挑的是编进去的那一段里的一个，
    // 诊断位记下 ActionLimit，模型的胜率照报，不算退回。
    private static void TooManyActionsAreTruncated(string model)
    {
        var game = LeagueCardsProof.NewGame(true, "CS2_200");
        var policy = new NeuralPolicy(model, 1);
        List<PlayerTask> many = Enumerable.Range(0, Observation.MaxActions + 30).Select(_ => (PlayerTask)EndTurnTask.Any(game.Player1)).ToList();
        PlayerTask task = policy.Choose(game, game.Player1, many);
        Check(task is EndTurnTask && many.Contains(task), "more legal actions than the cap are answered with one of the packed actions");
        Check(!policy.LastWasFallback && policy.Fallbacks == 0, "a truncated action list is not a fallback");
        Check((policy.LastOverflowReasons & ObservationOverflow.ActionLimit) != 0, "the truncation is counted as a diagnostic");
        Check(policy.LastValue == 0.5f, "a truncated decision still reports the model's value");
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

    // 「没见过的卡」的拒答开关：默认开着；关掉照常评估。fixture 的 unseen 数的是 card 等于 -2 的行、恒为 0，
    // 所以开关在两个位置上打的都是同一局：这里钉住的是开关存在、默认开、关掉不改变评估；
    // unseen>0 退回贪心并计数的那条分支由对拍轮的真模型走（fixture 不造它）。
    private static void UnseenSwitch(string model, DeckList boarlock, DeckList other)
    {
        Check(NeuralPolicy.RefuseUnseenCards, "refusing unseen cards is the default");
        var spec = new GameSpec(boarlock, other, 4, 4 % 2 + 1);
        var on = new NeuralPolicy(model, 4);
        GameResult onResult = Runner.Play(spec, new Checking(on), new GreedyPolicy(9), check: true);
        Check(on.Fallbacks == 0, "the switch on, the fixture model answers every decision without falling back");
        NeuralPolicy.RefuseUnseenCards = false;
        GameResult offResult;
        try
        {
            var off = new NeuralPolicy(model, 4);
            offResult = Runner.Play(spec, new Checking(off), new GreedyPolicy(9), check: true);
            Check(off.Fallbacks == 0, "the switch off, the policy still answers every decision of the fixture model");
        }
        finally { NeuralPolicy.RefuseUnseenCards = true; }
        Check(onResult.Winner == offResult.Winner && onResult.Turns == offResult.Turns && onResult.Actions == offResult.Actions && onResult.Finished == offResult.Finished,
            "the switch does not change the same-seed game while the model never reports an unseen card");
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
