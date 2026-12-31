using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 网络策略在模拟器这一边的接线（sim/league/NeuralPolicy.cs 走 sim/league/Evaluator.cs 的 OnnxEvaluator）：
// 13 个输入怎么按格式 3 打包（状态 171 行、动作 512 行、九份卡组画像 deck_num/deck_valid）、输出怎么按模型元数据的
// outputs 读（logits 与动作张量对齐、只读前 ActionCount 个，value/win_now/lose_soon/keep/belief/route/unseen 各归各；
// route 的宽是元数据 route_classes，不硬编码 8）、只在动作行里挑、换牌怎么合成一个决定（合不出先退「全留」）、
// 不硬答的时候退回合法清单的第一项并且计数、模型自带的词表和引擎这边的一张一张对（对不上报出第一处不同的位置）、
// 「没见过的卡」的拒答开关（默认开，关掉照常评估）、同一个模型同一个种子打出来同一局、一批一次推理和逐条推理是同一个数。
// 用的是 tests/league-tools/data/tiny-evaluator.onnx（tools/league/train/fixture.py 生成的、没有网络的小模型，
// V2 第 7 步起的新约定 fixture：元数据带 outputs（v2 的八个）、route_classes=4、head_set=v2；旧一格的
// tiny-policy.onnx 留给 game-log proof 钉旧装载路径）：每个动作行的分数就是动作的种类编号，
// value/win_now/lose_soon 随状态在 0.5 附近微变，换牌全留（keep = 手牌行的 valid 加一），belief 是 deck_valid
// 的归一化，「没见过的卡」数的是 card 等于 -2 的行（恒为 0，所以拒答分支在 fixture 上只会走到通过的那一边；
// unseen>0 的退回由对拍轮的真模型验证）。真模型和训练器那边的对拍是另一件事（tools/league/train/parity.py）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class NeuralPolicyProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Model()
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        string model = Path.Combine(root, "tests", "league-tools", "data", "tiny-evaluator.onnx");
        Check(File.Exists(model), "the tiny evaluator fixture is in the tree (" + model + ")");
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
        // proofs 不需要 GPU（AGENTS.md），这里的批 vs 单对拍容差（1e-5）只在 CPU 提供者下成立：CUDA 的批
        // GEMM 归约序不同，route 头会差到 4.7e-4（常驻容器全局 SOLOSTONE_ORT_DEVICE=cuda 时整段红）。进程里
        // 显式钉回 CPU，跑完还原。
        string savedDevice = Environment.GetEnvironmentVariable("SOLOSTONE_ORT_DEVICE");
        Environment.SetEnvironmentVariable("SOLOSTONE_ORT_DEVICE", "cpu");
        try
        {
            Run2();
        }
        finally { Environment.SetEnvironmentVariable("SOLOSTONE_ORT_DEVICE", savedDevice); }
    }

    private static void Run2()
    {
        string model = Model();
        Archetypes.Load(DeckList.FindFile(MetaFile));
        WithoutAModelItRefuses(model);
        VocabularyCheck();
        using (var evaluator = new OnnxEvaluator(model)) MetadataSurface(evaluator);
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        DeckList other = decks.First(deck => deck.Id != boarlock.Id && deck.Archetype.Contains("Warrior", StringComparison.OrdinalIgnoreCase) && deck.Cards.All(card => card.Implemented));
        (int decisions, int fallbacks, int unfinished) = SameModelPlaysTheSameGame(boarlock, other, model);
        TooManyActionsAreTruncated(model);
        MctsOverflowDecisionsCounted(model);
        RepeatGuard(model);
        UnseenSwitch(model, boarlock, other);
        BatchEqualsSingle(model, boarlock, other);
        Check(decisions > 60, $"the neural policy decided often enough to mean something ({decisions})");
        Console.WriteLine($"PASS league neural policy: the inputs are packed in the format 3 tensors (171 state rows, 512 action rows,"
            + $" nine deck profiles) through the evaluator and the outputs the model's metadata lists are read so that only action rows are picked, a mulligan becomes one keep decision,"
            + $" a missing model is refused, the model's vocabulary is checked against the engine's and a mismatch names the first differing position,"
            + $" more legal actions than the cap are truncated and counted, not refused (the mcts policy counts them too),"
            + $" an action the model keeps picking is taken away after {NeuralPolicy.RepeatLimit} times in a turn,"
            + $" the same model with the same seeds plays the same games whether or not unseen cards are refused,"
            + $" and one batched evaluation equals the decisions evaluated one at a time;"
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

    // 词表核对（OnnxEvaluator.CheckVocabulary，Session 装载时拿模型的元数据调的就是它）：两边全对不抛；
    // 差一张抛 InvalidOperationException，消息含 card vocab differs at / arch vocab differs at、位置和两边各是什么；
    // 一方到头了在共同长度那里报；空词表（旧模型没有元数据）在 0 处报。
    private static void VocabularyCheck()
    {
        string[] cards = CardIndex.Ids.ToArray();
        string[] archs = Archetypes.Table.Select(entry => entry.Name).ToArray();
        Check(cards.Length > 0 && archs.Length > 0, "both vocabularies are there to compare against");
        string passed = null;
        try { OnnxEvaluator.CheckVocabulary(cards, archs); }
        catch (Exception error) { passed = error.Message; }
        Check(passed == null, "the engine's own vocabularies pass the check" + (passed == null ? "" : " (" + passed + ")"));
        int at = cards.Length / 2;
        string[] wrong = (string[])cards.Clone();
        wrong[at] = "PROOF_NOT_A_CARD";
        string cardError = ThrowsMessage(() => OnnxEvaluator.CheckVocabulary(wrong, archs));
        Check(cardError != null && cardError.Contains($"card vocab differs at {at}") && cardError.Contains("PROOF_NOT_A_CARD") && cardError.Contains(cards[at]),
            $"a differing card is reported at its position {at} with both sides named ({cardError})");
        string[] shorter = cards.Take(cards.Length - 1).ToArray();
        string lengthError = ThrowsMessage(() => OnnxEvaluator.CheckVocabulary(shorter, archs));
        Check(lengthError != null && lengthError.Contains($"card vocab differs at {cards.Length - 1}") && lengthError.Contains(cards.Length.ToString()),
            $"a shorter card vocabulary is reported where the model's list ends ({lengthError})");
        string[] wrongArch = (string[])archs.Clone();
        wrongArch[0] = "Not An Archetype";
        string archError = ThrowsMessage(() => OnnxEvaluator.CheckVocabulary(cards, wrongArch));
        Check(archError != null && archError.Contains("arch vocab differs at 0") && archError.Contains("Not An Archetype") && archError.Contains(archs[0]),
            $"a differing archetype is reported at its position with both sides named ({archError})");
        string emptyError = ThrowsMessage(() => OnnxEvaluator.CheckVocabulary(Array.Empty<string>(), Array.Empty<string>()));
        Check(emptyError != null && emptyError.Contains("card vocab differs at 0"),
            $"a model without vocabulary metadata (an old file) is refused at the first card ({emptyError})");
    }

    // 元数据三件套（评估器装载时读）：outputs 列出这次导出的输出（fixture 是 v2 的八个，次序照训练器 model.py 的
    // OUTPUTS）、route_classes 是路线头的宽（今天 4）、head_set 是头集的名字。输出表和 route 的宽从这几条来，
    // 不假设八输出、不假设 route 是 8 列。
    private static void MetadataSurface(OnnxEvaluator evaluator)
    {
        Check(evaluator.Outputs.SequenceEqual(new[] { "logits", "value", "win_now", "lose_soon", "keep", "belief", "route", "unseen" }),
            "the fixture's outputs metadata lists the eight outputs in the trained order (" + string.Join("/", evaluator.Outputs) + ")");
        Check(evaluator.RouteClasses == 4, "route_classes comes from the metadata (the route head's width, " + evaluator.RouteClasses + ")");
        Check(evaluator.HeadSet == "v2", "head_set names the trained head set (" + evaluator.HeadSet + ")");
    }

    // 同一个小模型、同样的种子，两个策略实例各打一遍三局：每局的结果一样。顺便检查接线：挑的总是种类编号最大的动作，
    // 换牌全留，胜率读得到，没有退回。Session 装载时核对元数据的词表，这里用的是重生成后带元数据的 fixture。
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
    // 诊断位记下 ActionLimit，模型的胜率照报，不算退回。动作清单照 league-evaluator 的「200 个动作」摆法
    // （过回合、投降交替）放大到 512 以上，选中的下标必须还在编进去的前 512 行里，且 legal[index] 就是交回的任务；
    // 截断的决定数记在 OverflowDecisions。
    private static void TooManyActionsAreTruncated(string model)
    {
        var game = LeagueCardsProof.NewGame(true, "CS2_200");
        var policy = new NeuralPolicy(model, 1);
        List<PlayerTask> many = Enumerable.Range(0, Observation.MaxActions + 30)
            .Select(i => i % 2 == 0 ? (PlayerTask)EndTurnTask.Any(game.Player1) : ConcedeTask.Any(game.Player1)).ToList();
        PlayerTask task = policy.Choose(game, game.Player1, many);
        Check(task != null && (task is EndTurnTask || task is ConcedeTask) && many.Contains(task),
            "more legal actions than the cap are answered with one of the legal actions");
        int index = many.FindIndex(option => ReferenceEquals(option, task));
        Check(index >= 0 && index < Observation.MaxActions,
            $"the chosen index stays inside the {Observation.MaxActions} packed action rows ({index} of {many.Count})");
        Check(index >= 0 && ReferenceEquals(many[index], task), "legal[index] is the task the policy returned");
        Check(!policy.LastWasFallback && policy.Fallbacks == 0, "a truncated action list is not a fallback");
        Check(policy.Decisions == 1 && policy.OverflowDecisions == 1,
            $"the truncated decision is counted ({policy.OverflowDecisions} of {policy.Decisions})");
        Check((policy.LastOverflowReasons & ObservationOverflow.ActionLimit) != 0, "the truncation is counted as a diagnostic");
        Check(policy.LastValue > 0f && policy.LastValue < 1f, "a truncated decision still reports the model's value (" + policy.LastValue + ")");

        var quiet = new NeuralPolicy(model, 1);
        var small = LeagueCardsProof.NewGame(true, "CS2_200");
        quiet.Choose(small, small.Player1, new List<PlayerTask> { EndTurnTask.Any(small.Player1), ConcedeTask.Any(small.Player1) });
        Check(quiet.Decisions == 1 && quiet.OverflowDecisions == 0, "an action list inside the cap is not counted as truncated");
    }

    // mcts 策略的 OverflowDecisions 和 NeuralPolicy 同一条条件（搜索的根观察用过滤后的合法清单建，
    // 动作多过 512 就记一次）；选中的动作仍是合法清单里的一项。
    private static void MctsOverflowDecisionsCounted(string model)
    {
        var game = LeagueCardsProof.NewGame(true, "CS2_200");
        using var evaluator = new OnnxEvaluator(model);
        var policy = new MctsPolicy(evaluator, 1, 1);
        List<PlayerTask> many = Enumerable.Range(0, Observation.MaxActions + 1)
            .Select(i => i % 2 == 0 ? (PlayerTask)EndTurnTask.Any(game.Player1) : ConcedeTask.Any(game.Player1)).ToList();
        PlayerTask task = policy.Choose(game, game.Player1, many);
        Check(task != null && many.Contains(task), "the mcts policy answers a truncated list with a legal action");
        Check(policy.Decisions == 1 && policy.OverflowDecisions == 1,
            $"the mcts policy counts the truncated decision ({policy.OverflowDecisions} of {policy.Decisions})");
        var other = LeagueCardsProof.NewGame(true, "CS2_200");
        PlayerTask ordinary = policy.Choose(other, other.Player1,
            new List<PlayerTask> { EndTurnTask.Any(other.Player1), ConcedeTask.Any(other.Player1) });
        Check(ordinary != null && policy.Decisions == 2 && policy.OverflowDecisions == 1,
            "an action list inside the cap does not add to the mcts overflow count");
    }

    // 护栏：同一个回合里，一种动作挑够了 RepeatLimit 次就不再给它挑，换另一种；只剩这一种（挂着的选择）时照原样给；换一局重新数。
    // 两个动作都只是拿来挑，不做。拿和记走 RepeatGuard（NeuralPolicy 只把 RepeatLimit 这个数字递给它）。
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
    // unseen>0 退回第一项并计数的那条分支由对拍轮的真模型走（fixture 不造它）。
    private static void UnseenSwitch(string model, DeckList boarlock, DeckList other)
    {
        Check(NeuralPolicy.RefuseUnseenCards, "refusing unseen cards is the default");
        var spec = new GameSpec(boarlock, other, 4, 4 % 2 + 1);
        var on = new NeuralPolicy(model, 4);
        GameResult onResult = Runner.Play(spec, new Checking(on), new GreedyPolicy(9), check: true);
        Check(on.Fallbacks == 0, "the switch on, the fixture model answers every decision without falling back");
        // 退回种类（日志和 advise 按它报原因）：策略头给分的决定不记种类、全在掩码线上的填充一次都没有。
        Check(on.LastFallbackKind == FallbackKind.None && on.PaddingPicks == 0,
            $"the fixture model's policy head picks every decision: no fallback kind ({on.LastFallbackKind}), no padding ({on.PaddingPicks})");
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

    // 一批一次推理和逐条推理是同一个数：一局里收 8 个不同的局面（OnOutput 把观察和它当时的结果一起存下来），
    // 两个途径各评一遍——一条一个 Evaluate、8 个一次 Evaluate——每个输出（logits 前 count 个、value、win_now、
    // lose_soon、keep、belief、route、unseen）和策略当时拿到的比，最大差不超过 1e-5。
    private static void BatchEqualsSingle(string model, DeckList boarlock, DeckList other)
    {
        var saved = new List<(Observation Observation, EvaluatorResult Result)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int seed = 5; seed <= 9 && saved.Count < 8; seed++)
        {
            var policy = new NeuralPolicy(model, seed);
            policy.OnOutput = (observation, result) =>
            {
                if (seen.Add(Convert.ToBase64String(observation.Bytes()))) saved.Add((observation, result));
            };
            Runner.Play(new GameSpec(boarlock, other, seed, seed % 2 + 1), policy, new GreedyPolicy(seed * 3 + 1), check: true);
        }
        Check(saved.Count >= 8, $"the games produced enough distinct decisions to compare ({saved.Count})");
        var taken = saved.Take(8).ToArray();
        using var evaluator = new OnnxEvaluator(model);
        for (int i = 0; i < taken.Length; i++)
        {
            EvaluatorResult single = evaluator.Evaluate(new[] { taken[i].Observation })[0];
            SameOutputs(taken[i].Result, single, $"decision {i} re-evaluated one at a time");
        }
        EvaluatorResult[] batched = evaluator.Evaluate(taken.Select(entry => entry.Observation).ToArray());
        Check(batched.Length == taken.Length, "the batch returns one result per observation");
        for (int i = 0; i < taken.Length; i++)
            SameOutputs(taken[i].Result, batched[i], $"decision {i} of the batch");
    }

    // 两份结果的每个输出都一样：logits 前面那截、三个状态值、三个向量的每一格、unseen。
    private static void SameOutputs(EvaluatorResult expected, EvaluatorResult actual, string what)
    {
        Check(expected.Logits.Length == actual.Logits.Length,
            what + ": the logits have the same length (" + expected.Logits.Length + " against " + actual.Logits.Length + ")");
        Check(Worst(expected.Logits, actual.Logits) <= 1e-5f,
            what + ": the logits agree within 1e-5 (worst " + Worst(expected.Logits, actual.Logits) + ")");
        Check(Math.Abs(expected.Value - actual.Value) <= 1e-5f,
            what + ": the value agrees within 1e-5 (" + expected.Value + " against " + actual.Value + ")");
        Check(Math.Abs(expected.WinNow - actual.WinNow) <= 1e-5f,
            what + ": win_now agrees within 1e-5 (" + expected.WinNow + " against " + actual.WinNow + ")");
        Check(Math.Abs(expected.LoseSoon - actual.LoseSoon) <= 1e-5f,
            what + ": lose_soon agrees within 1e-5 (" + expected.LoseSoon + " against " + actual.LoseSoon + ")");
        Check(expected.Keep.Length == Observation.MaxHand && actual.Keep.Length == Observation.MaxHand,
            what + ": keep has ten entries (" + expected.Keep.Length + " against " + actual.Keep.Length + ")");
        Check(Worst(expected.Keep, actual.Keep) <= 1e-5f, what + ": keep agrees within 1e-5 (worst " + Worst(expected.Keep, actual.Keep) + ")");
        Check(expected.Belief.Length == Observation.MaxCandidates && actual.Belief.Length == Observation.MaxCandidates,
            what + ": belief has eight entries (" + expected.Belief.Length + " against " + actual.Belief.Length + ")");
        Check(Worst(expected.Belief, actual.Belief) <= 1e-5f, what + ": belief agrees within 1e-5 (worst " + Worst(expected.Belief, actual.Belief) + ")");
        Check(expected.Route.Length == actual.Route.Length,
            what + ": the route width agrees (" + expected.Route.Length + " against " + actual.Route.Length + ")");
        Check(Worst(expected.Route, actual.Route) <= 1e-5f, what + ": route agrees within 1e-5 (worst " + Worst(expected.Route, actual.Route) + ")");
        Check(expected.Unseen == actual.Unseen,
            what + ": the unseen count agrees (" + expected.Unseen + " against " + actual.Unseen + ")");
    }

    private static float Worst(float[] expected, float[] actual)
    {
        float worst = 0;
        for (int i = 0; i < expected.Length; i++) worst = Math.Max(worst, Math.Abs(expected[i] - actual[i]));
        return worst;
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
            Check(_inner.LastValue > 0f && _inner.LastValue < 1f, "the model's value reaches the policy (" + _inner.LastValue + ")");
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
