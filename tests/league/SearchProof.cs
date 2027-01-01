using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 蒙特卡洛树搜索对象化（sim/league/Search.cs + MctsPolicy.cs，value-network V2 第 3 步，设计表 §8）：
// 树由策略头的先验引导（PUCT），叶子由价值截断，没有 rollout。这里钉住：
// 同一个种子和模拟数建出同一棵树、选同一个动作，一局 mcts 内战打两遍结果逐项相同；
// 候选原始访问数的和 = 根的访问数；fixture 的分数是动作的种类码，选择向种类码最大的动作倾斜；
// round-6 Gumbel 根目标（缺省开，SOLOSTONE_GUMBEL=0 回退）：根在 Gumbel-top-k 候选集内 sequential halving，
// 终选 argmax σ(logit+g+c_visit·completedQ)，VisitCounts 是改进策略的量化计数（每动作 ≥ 1、和 ≥ 合法数），
// RawVisitCounts 保留「和 = 根访问数」的原始合同；
// 根价值和候选价值都在 0..1；评估器恒抛 → 每次模拟作废、整个决定退回合法清单第一项并记 "leaf evaluation failed"；
// 不计有效票的出口：未见卡拒答叶不回传、不建子，根已剪时提前停止，仍可选时四倍尝试上限兜底，
// 策略退回记 "all leaves refused"、质量块带位；只有对手回合的叶子拒答时恰好那个根子 0 访问、标拒答，其余照常完成；
// 值不在 [0,1] → 那个槽作废计入 IllegalValues；步数线截断只计数不回传；守恒 Attempts == Completed + Refused + Dead + Truncated + Voided；
// V 模型的均匀先验计数；换牌走评估器的换牌头（fixture 全留）；
// 一回合里同一种动作挑满 NeuralPolicy.RepeatLimit 次后不再给它挑（护栏和 NeuralPolicy 同一条规则）。
// 评估器用 tests/league-tools/data/tiny-evaluator.onnx（tools/league/train/fixture.py 生成的、没有网络的小模型，
// V2 第 7 步起的新约定 fixture：元数据带 outputs、route_classes；旧一格的 tiny-policy.onnx 留给 game-log proof）：
// logits = 动作行的种类码，value 随状态行微变（都在 0.5 附近），keep 全留，unseen 恒 0。
// 拒答、作废和「只有价值头」的路径用本文件里的 IEvaluator 桩直接配 Search 测（fixture 造不出它们）。
// 抽世界（V2 第 5 步，search-world-sampling 设计，Search 构造器多收对手真实主牌表）：
// 同一个种子搜两次 WorldLog 逐条相同；对手暗区里候选并集内的牌任意换位、换成并集里别的牌，世界照旧（隔离）；
// 残差槽每个世界都是真牌（采样器不把牌放上去）；身份/位置标记的牌不重抽；belief 桩给 [0.1, 0.9] 两候选，
// 1,000 次模拟原型下标 1 的次数钉住确切数（采样器是固定的 splitmix64 流，确切可复现）；牌表发不满计 KeepShort；
// 只在第 2 套版本牌表里的牌被公开打出后第 1 套权重 0；世界 1 展开对手「打出 X」、世界 2 里 X 在别的槽，
// 下行按卡牌 ID 认出来、执行后「攻击」经路径映射对上；theirTrueList = null 时不抽世界（第 3 步行为逐字节不变）。
// 抽世界的场景都用 belief 桩（不起 ONNX，快）；其余 ONNX 场景用 tiny-evaluator fixture。
// 世界安装故障的金丝雀：无来路的衍生手牌 token（教派分歧的裂片）判残差留真牌、奥秘区的任务在
// 装填槽账之外（InstallableSecretSlots 与装填端同源）、装不进槽的类型（英雄牌——
// HiddenZoneRules.DefinitionSwappable）不进任何槽、来路重抽的池过同一份清单。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SearchProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Simulations = 16;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Model()
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        string model = Path.Combine(root, "tests", "league-tools", "data", "tiny-evaluator.onnx");
        Check(File.Exists(model), "the tiny evaluator fixture is in the tree (" + model + ")");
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
        SafetyChoice();
        ValueOnlyModelStillSearches(game, actor, legal);
        MulliganKeepsEverything(boarlock, model);
        RepeatGuard(model);
        IReadOnlyList<string> list = boarlock.Cards.Select(card => card.Id).ToList();
        WorldsAreReproducible(boarlock, list);
        HiddenSwapsDoNotMoveTheWorlds(boarlock, list);
        ResidualSlotsKeepTrueCards(list);
        IdentityMarkedHandKeepsCardMovesSlot(list);
        DerivedHandTokensStayResidual(boarlock, list);
        QuestSitsOutsideTheInstallAccount(boarlock, list);
        UnswappableTypesAreNeverDealt(boarlock, list);
        BeliefDistributionPinsTheArchetypes(boarlock, list);
        KeepShortCountsShortVersions(boarlock, list);
        PublicCardExcludesVersions(boarlock, list);
        CrossWorldIdentityFollowsThePath(list);
        NullListIsTheOldBehaviour(boarlock, list);
        Console.WriteLine("PASS league search: the mcts policy drives the pinned Search (policy-head priors, value-truncated leaves, no rollouts);"
            + " the same seed and simulation count rebuilt the same tree and the same mirror game twice;"
            + " candidate raw visits add up to the root's visits, the quantized improved-policy counts keep mass on every action,"
            + " and the kind-code priors steered the pick to the highest kind code;"
            + " root and candidate values stay in 0..1;"
            + " an evaluator that always throws voids every simulation and the policy falls back to the first legal action with \"leaf evaluation failed\";"
            + " leaves that report unseen cards are refused without a backup, pruned from later selection and counted,"
            + " attempts split into completed, refused, dead ends, truncations and voided, a refused turn end gets no visits while its sibling completes,"
            + " one illegal value voids exactly its own slot, and a one-step cap leaves every attempt without a vote;"
            + " a value-only model (V) searches anyway on uniform priors with the value head as the truncation value;"
            + " the mulligan keeps the whole hand through the evaluator's keep head;"
            + $" and the repeat guard stops offering the same action after {NeuralPolicy.RepeatLimit} picks in one turn;"
            + " with the opponent's true list the search samples a world into every simulation clone:"
            + " the same seed samples the same worlds twice, hidden cards inside the candidate union can be permuted or exchanged without moving the worlds,"
            + " residual slots keep their true cards, identity- and position-marked cards are not redrawn,"
            + " the belief head is the archetype distribution (the pinned exact count holds), a short version list counts as keep-short,"
            + " a public card excludes the version lists that lack it, and a played card is matched across worlds by card id and path map;"
            + " the world-install canaries hold: a derived hand token with no provenance (a Schism split) is recorded R"
            + " and keeps its true definition through the install, an opponent's quest sits outside the install account"
            + " (SecretSlots covers the plain-secret array and every world installs cleanly), and a card of a type the"
            + " install cannot relabel (a hero card in the candidate union) is never dealt, and never redrawn from a"
            + " provenance pool, into a slot;"
            + " without a true list nothing is sampled (the step-3 behaviour)");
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
    // 顺序波（WaveSize = 1）钉这个场景：fixture 的值近乎常数，一波虚损失会把访问摊平、Q 也分不出高低
    // ——「先验引导树」的语义用逐模拟推进钉；批评估的导向由真值模型从第二批波起靠 Q 兑现。
    private static void PriorsAndValueRange(Game game, Controller actor, List<PlayerTask> legal, string model)
    {
        var search = new Search(game, actor, legal, new OnnxEvaluator(model), 11, Simulations) { WaveSize = 1 };
        while (!search.Done) search.Step();
        int[] visits = search.VisitCounts;
        Check(visits.Length == legal.Count, "the visit counts are laid out in the legal order");
        // Gumbel 开（缺省）时 VisitCounts 是改进策略的量化计数（每动作 ≥ 1、和 ≥ 合法数）；「候选访问数和 = 根访问
        // 数」的原始合同挪到 RawVisitCounts 上（SOLOSTONE_GUMBEL=0 的回退路径下两者同值，断言两头都成立）。
        Check(search.RawVisitCounts.Sum() == search.Completed,
            $"candidate raw visits add up to the root's ({search.RawVisitCounts.Sum()} against {search.Completed} completed simulations)");
        Check(visits.All(visit => visit >= 1) && visits.Sum() >= legal.Count,
            $"the quantized improved-policy counts keep mass on every legal action (min {visits.Min()}, sum {visits.Sum()} over {legal.Count})");
        Check(search.Completed == Simulations && search.Voided == 0,
            $"every simulation completed ({search.Completed} of {Simulations}, {search.Voided} voided)");
        Check(search.RefusedLeaves == 0, "the fixture model refuses no leaf");
        int chosen = search.ChosenIndex;
        Check(chosen >= 0 && chosen < legal.Count, "the search chose a legal action");
        PlayerTask pick = legal[chosen];
        Check((int)pick.PlayerTaskType == legal.Max(option => (int)option.PlayerTaskType),
            $"the kind-code priors steered the pick to the highest kind code ({pick.PlayerTaskType} of "
            + string.Join("/", legal.Select(option => option.PlayerTaskType).Distinct().OrderBy(x => x)) + ")");
        foreach (float mean in search.MeanValues)
            Check(float.IsNaN(mean) || mean is >= 0f and <= 1f, "every candidate's mean value is in 0..1 or unset");
        Check(search.RootValue is >= 0f and <= 1f, $"the root value is in 0..1 ({search.RootValue})");
        Check(search.CloneMs >= 0 && search.TreeMs >= 0 && search.EvalMs >= 0, "the phase counters are readable");

        // 同一个种子和模拟数再来一次：同一棵树、同一个动作。
        var again = new Search(game, actor, legal, new OnnxEvaluator(model), 11, Simulations) { WaveSize = 1 };
        while (!again.Done) again.Step();
        Check(again.ChosenIndex == chosen && again.VisitCounts.SequenceEqual(visits) && again.RootValue == search.RootValue,
            "the same seed and simulation count rebuilt the same tree and picked the same action");
    }

    // 拒答与作废：评估器恒抛（每次模拟作废，整个决定退回第一项）、恒报 unseen（叶子拒答、不回传、剪出后续选择）、
    // 只有对手回合的叶子拒答（恰好一个根子剪掉）、值非法一次（那一个槽作废）、步数线截断（只计数）。
    // fixture 造不出这些，桩直接配 Search（也包一层 MctsPolicy 钉退回原因和质量块）。
    private static void Refusals(Game game, Controller actor, List<PlayerTask> legal, string model)
    {
        // 顺序波（WaveSize = 1）：这个场景钉「每次模拟都作废」的确切计数，一次调用一波的语义下
        // 4 次 Step 会跑 4 波×每波 4 槽＝16 次尝试——这里要的是旧的逐模拟语义。
        var voided = new Search(game, actor, legal, new ThrowingEvaluator(), 3, 4) { WaveSize = 1 };
        for (int i = 0; i < 4 && !voided.Done; i++) voided.Step();
        Check(voided.Completed == 0 && voided.Voided == 4,
            $"an evaluator that always throws voids every simulation ({voided.Completed} completed, {voided.Voided} voided)");
        Check(float.IsNaN(voided.RootValue), "a search without output reports no root value");
        Check(voided.ChosenIndex == -1, "a search without output names no action");

        var policy = new MctsPolicy(new ThrowingEvaluator(), 3, 4);
        PlayerTask task = policy.Choose(game, actor, legal);
        Check(ReferenceEquals(task, legal[0]) && policy.Fallbacks == 1 && policy.LastFallback == "leaf evaluation failed" && policy.LastChosen == -1,
            $"a decision whose simulations all voided falls back to the first legal action ({policy.LastFallback})");
        Check(policy.Decisions == 1 && policy.LastRootVisits == 0 && float.IsNaN(policy.LastValue)
            && policy.LastVisitCounts.All(visits => visits == 0) && policy.LastMeanValues.All(value => float.IsNaN(value)),
            "a voided decision leaves every candidate at zero visits, no root visits and no value");

        var sampled = new MctsPolicy(new ThrowingEvaluator(), 3, 4) { StrictPool = true };
        sampled.Choose(game, actor, legal);
        Check(sampled.LastFallback == "root evaluation failed", "sampled search evaluates the root before cloning");

        // 逐槽拒答每条根边，再用一次下行确认整根已剪。后续波不再克隆。
        var refused = new Search(game, actor, legal, new UnseenEvaluator(), 3, 4) { WaveSize = 1 };
        while (!refused.Done) refused.Step();
        Check(refused.RootUnseen, "an unseen-reporting root evaluation is recorded as a decision-level readout");
        Check(refused.Completed == 0 && refused.Voided == 0 && refused.DeadEnds == 0 && refused.Truncated == 0,
            $"an unseen-reporting evaluator completes nothing and voids nothing ({refused.Completed} completed, {refused.Voided} voided)");
        Check(refused.RootPruned && refused.Attempts == legal.Count + 1 && refused.RefusedSlots == refused.Attempts
            && refused.AlreadyRefusedAtRoot == 0, $"stop at root exhaustion ({refused.Attempts} attempts, {legal.Count} legal)");
        int stoppedAt = refused.Attempts;
        refused.Step();
        Check(refused.Attempts == stoppedAt && refused.VirtualLossLeft == 0, "a pruned root cannot allocate another slot");
        var wide = new Search(game, actor, legal, new UnseenEvaluator(), 3, 64) { WaveSize = 32 };
        wide.RunBatch(32);
        Check(wide.RootPruned && wide.RefusedSlots == wide.Attempts && wide.Attempts < 256
                && wide.AlreadyRefusedAtRoot < wide.WaveSize && wide.VirtualLossLeft == 0 && wide.Completed == 0,
            "finish the in-flight wave without starting a new wave after pruning");
        Check(refused.Attempts == refused.Completed + refused.RefusedSlots + refused.DeadEnds + refused.Truncated + refused.Voided,
            "attempts split into completed, refused, dead ends, truncations and voided");
        Check(refused.RawVisitCounts.Sum() == 0 && float.IsNaN(refused.RootValue) && refused.ChosenIndex == -1,
            "a fully refused search leaves no visits, no root value and no action");
        Check(refused.VisitCounts.All(visit => visit == 0),
            $"refused candidates get no improved-policy mass ({string.Join(",", refused.VisitCounts)})");
        Check(refused.RootChildren.Count(child => child.Refused) == Math.Min(16, refused.RootChildren.Count),
            $"every root candidate the search reached is marked refused ({refused.RootChildren.Count(child => child.Refused)} of {refused.RootChildren.Count})");

        var refusing = new MctsPolicy(new UnseenEvaluator(), 3, 4);
        PlayerTask refusedTask = refusing.Choose(game, actor, legal);
        Check(ReferenceEquals(refusedTask, legal[0]) && refusing.Fallbacks == 1 && refusing.LastFallback == "all leaves refused",
            $"a decision whose leaves all refuse falls back to the first legal action ({refusing.LastFallback})");
        DecisionQuality quality = refusing.LastQuality;
        const DecisionQualityFlags expected = DecisionQualityFlags.RefusedLeaf | DecisionQualityFlags.UnseenRoot | DecisionQualityFlags.Fallback;
        Check(quality.Attempts > 0 && quality.Attempts < 16 && quality.Completed == 0 && quality.Refused == quality.Attempts && quality.Voided == 0 && quality.Dead == 0
            && quality.RootUnseen && (quality.Flags & expected) == expected,
            $"the quality block carries the refusal accounting and its flags ({quality})");
        Check(refusing.RefusedLeaves == quality.Attempts && refusing.LastRootVisits == 0 && refusing.LastImprovedCounts.All(visits => visits == 0),
            "the policy aggregates the refused slots and writes zero visits for a fully refused decision");

        // 只有一个根候选通向拒答叶（回合结束 → 对手回合的叶子）：恰好那个根子 0 访问、标拒答，另一个照常完成。
        PlayerTask endTurn = legal.First(option => option.PlayerTaskType == PlayerTaskType.END_TURN);
        PlayerTask play = legal.First(option => option.PlayerTaskType == PlayerTaskType.PLAY_CARD);
        var two = new List<PlayerTask> { endTurn, play };
        var partial = new Search(game, actor, two, new OpponentTurnRefusesEvaluator(), 5, 4) { WaveSize = 1 };
        while (!partial.Done) partial.Step();
        Check(partial.RootChildren.Count == 2 && partial.RootChildren[0].Refused && partial.RootChildren[0].Visits == 0
            && !partial.RootChildren[1].Refused && partial.RootChildren[1].Visits > 0,
            $"the turn end's leaf is refused and pruned while the play's subtree keeps completing ({partial.RootChildren.Count} root children,"
            + $" visits {string.Join("/", partial.RootChildren.Select(child => child.Visits))})");
        Check(partial.RawVisitCounts[0] == 0 && partial.RawVisitCounts[1] == partial.Completed && partial.Completed > 0,
            $"only the play's subtree contributes visits ({partial.RawVisitCounts[0]}/{partial.RawVisitCounts[1]} for {partial.Completed} completed)");
        Check(partial.RefusedSlots > 0 && partial.DeadEnds == 0 && partial.Truncated == 0 && partial.Voided == 0
            && partial.Attempts == partial.Completed + partial.RefusedSlots,
            $"attempts split into completed and refused only ({partial.Attempts} = {partial.Completed} + {partial.RefusedSlots})");
        Check(partial.RootValue == 1f, $"every completed simulation is a root-actor leaf at value 1 ({partial.RootValue})");
        Check(partial.ChosenIndex == 1 && partial.VisitCounts[0] == 0 && partial.VisitCounts[1] > 0,
            $"the refused turn end gets no improved-policy mass and the play is chosen ({string.Join(",", partial.VisitCounts)}, chose {partial.ChosenIndex})");

        // 值非法一次（第三次调用：根评估之后的第一片叶子之外）：那一个槽作废、它的边剪掉、不投票；
        // 作废不占完成配额（Done 按完成数，Search.cs 的 4× 尝试上限兜底），所以补跑一次，4 次完成、5 次尝试。
        var illegal = new Search(game, actor, legal, new IllegalOnceEvaluator(), 9, 4) { WaveSize = 1 };
        while (!illegal.Done) illegal.Step();
        Check(illegal.IllegalValues == 1 && illegal.Voided == 1 && illegal.Completed == 4 && illegal.Attempts == 5,
            $"one illegal value voids exactly its own slot ({illegal.IllegalValues} illegal, {illegal.Voided} voided, {illegal.Completed} completed of {illegal.Attempts})");
        Check(illegal.Attempts == illegal.Completed + illegal.RefusedSlots + illegal.DeadEnds + illegal.Truncated + illegal.Voided
            && illegal.RootValue is >= 0f and <= 1f,
            $"the legal votes still reach the root and the attempts still split ({illegal.RootValue})");

        // 步数线截断：每次尝试走一步就到线，不回传。Gumbel 关掉跑这条——截断线盯的是步数合同，不是根目标的 halving；
        // 完成配额下不回传的出口不占配额，尝试上限（4×）兜底把循环收住。
        int savedSteps = Search.MaxDescentSteps;
        bool savedGumbel = Search.Gumbel;
        Search.MaxDescentSteps = 1;
        Search.Gumbel = false;
        try
        {
            var truncated = new Search(game, actor, legal, new ValueOnlyEvaluator(), 13, 4) { WaveSize = 1 };
            while (!truncated.Done) truncated.Step();
            // 每个根子截断一次，再用一次下行确认整根已剪。
            Check(truncated.Truncated == legal.Count && truncated.Completed == 0 && truncated.DeadEnds == 0 && truncated.Voided == 0
                    && truncated.RootPruned && truncated.RefusedSlots == 1 && truncated.Attempts == legal.Count + 1,
                $"the one-step cap backs nothing up: {truncated.Truncated} root children truncate once each,"
                + $" the pruned root refuses the remaining {truncated.RefusedSlots} of {truncated.Attempts} attempts, none completes");
            Check(float.IsNaN(truncated.RootValue) && truncated.RawVisitCounts.Sum() == 0, "truncated slots leave no value and no visits");
        }
        finally { Search.MaxDescentSteps = savedSteps; Search.Gumbel = savedGumbel; }
    }

    // V 模型（只有价值头，没有策略头）：先验按 Priors 的 null 路径给均匀，叶子的截断值仍是价值头——
    // 搜索和策略壳都照常产出（评估器那边的约定：win_now/lose_soon 缺席时跟着价值头走）。
    private static void ValueOnlyModelStillSearches(Game game, Controller actor, List<PlayerTask> legal)
    {
        var search = new Search(game, actor, legal, new ValueOnlyEvaluator(), 7, Simulations);
        while (!search.Done) search.Step();
        Check(search.Completed == Simulations && search.Voided == 0,
            $"a value-only model completes every simulation without a policy head ({search.Completed} of {Simulations}, {search.Voided} voided)");
        Check(search.ChosenIndex >= 0 && search.ChosenIndex < legal.Count, "the V model's search names a legal action");
        // V 模型没有 logit：候选按 Gumbel 噪声序选出、改进策略纯 σ（全 0 分数的 softmax 均匀），量化计数铺满每个动作。
        int[] counts = search.VisitCounts;
        Check(counts.All(visit => visit >= 1) && counts.Sum() >= legal.Count,
            $"the uniform priors still spread the improved-policy counts over every action (min {counts.Min()}, sum {counts.Sum()} of {legal.Count})");
        Check(search.RawVisitCounts.Sum() == search.Completed,
            $"the raw candidate visits still add up to the root's ({search.RawVisitCounts.Sum()} of {search.Completed})");
        Check(search.RootValue is >= 0f and <= 1f, $"the V model's root value is in 0..1 ({search.RootValue})");
        Check(search.UniformPriors > 0 && search.Attempts == search.Completed + search.RefusedSlots + search.DeadEnds + search.Truncated + search.Voided,
            $"the V model's null logits take the uniform-prior branch and it is counted ({search.UniformPriors} times); attempts still split exactly");
        var policy = new MctsPolicy(new ValueOnlyEvaluator(), 7, 4);
        PlayerTask task = policy.Choose(game, actor, legal);
        Check(legal.Contains(task) && policy.Fallbacks == 0 && policy.LastChosen >= 0,
            "the mcts policy answers a decision with the V model's search, no fallback");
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

    private static void SafetyChoice()
    {
        var game = LeagueCardsProof.NewGame(true, MechanicProof.Ogre);
        var me = game.Player1;
        new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(Cards.FromId("EX1_625t")).Process(game, me, me.Hero, null);
        MechanicProof.Mana(me, 2);
        var legal = Runner.Legal(game);
        var self = legal.Single(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER && task.Target == me.Hero);
        var face = legal.Single(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER && task.Target == me.Opponent.Hero);
        var end = legal.Single(task => task.PlayerTaskType == PlayerTaskType.END_TURN);
        var policy = new MctsPolicy(new ThrowingEvaluator(), 3, 4) { Safety = true };
        Check(policy.Choose(game, me, legal) == face && policy.LastChosen == -1 && policy.Fallbacks == 1
            && (policy.LastQuality.Flags & DecisionQualityFlags.Fallback) != 0,
            "a failed search can point damage at the enemy without claiming a successful tree choice");
        Check(policy.LastImprovedCounts.Length == legal.Count && policy.LastImprovedCounts.All(n => n == 0)
            && policy.LastVisitCounts.Length == legal.Count && policy.LastVisitCounts.Sum() == policy.LastRootVisits,
            "fallback keeps legal order and does not generate training targets");
        me.Hero.Health = 2;
        Check(SearchSafety.Select(me, legal, self, false) == face, "do not deal lethal damage to our hero");
        me.Hero.Armor = 1;
        Check(SearchSafety.Select(me, legal, self, false) == self, "a surviving self-hit remains a tree decision");
        me.Opponent.Hero.Health = 2;
        Check(SearchSafety.Select(me, legal, end, true) == face, "a partial refusal cannot hide obvious lethal");
        me.Opponent.Hero.Armor = 1;
        Check(SearchSafety.Select(me, legal, end, true) == end, "enemy armor invalidates lethal");
        MechanicProof.Mana(me, 1);
        MechanicProof.SetHand(me, "CS2_231");
        var board = Runner.Legal(game);
        Check(SearchSafety.Select(me, board, null, true).PlayerTaskType == PlayerTaskType.PLAY_CARD,
            "an unanswered search develops a minion instead of passing every turn");
    }

    // 护栏：一回合里同一种动作挑满 NeuralPolicy.RepeatLimit 次后不再给它挑（换另一种），换一局重新数。
    // 动作都只是拿来挑，不做。挑选用桩钉死（分数按动作行下标递减，先验的差距远大于 Gumbel 噪声）：MctsPolicy 的
    // 搜索种子按决定号变（MctsPolicy.DecisionSeed，同一个种子每个决定吃同一份噪声是旧合同的粒度），fixture 的种类码
    // 分数只差一两位，连挑二十四次不保证落同一个动作——护栏的合同是「同一种动作挑满就不再给」，不靠种子钉挑选。
    private static void RepeatGuard(string model)
    {
        var game = LeagueCardsProof.NewGame(true, MechanicProof.Ogre);
        MechanicProof.Mana(game.Player1, 10);   // 手上的牌出得起、技能用得起：决定清单里有真动作可认
        var policy = new MctsPolicy(new IndexOrderEvaluator(), 1, Simulations);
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

    // —— 抽世界（V2 第 5 步）——

    /// <summary>对手的真牌表：同一个种子搜两次，WorldLog 逐条相同（可复现），树的走向也相同；
    /// MctsPolicy 的同名读数和 WorldMs/世界计数聚合照旧报。</summary>
    private static void WorldsAreReproducible(DeckList boarlock, IReadOnlyList<string> list)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = RealDecision(boarlock, 11);
        float[] belief = UniformBelief(actor);
        var one = new Search(game, actor, legal, new BeliefStub(belief), 5, 12, list);
        var two = new Search(game, actor, legal, new BeliefStub(belief), 5, 12, list);
        while (!one.Done) one.Step();
        while (!two.Done) two.Step();
        Check(one.Completed == 12 && one.Voided == 0 && one.WorldsSampled == 12,
            $"every simulation sampled and installed a world ({one.Completed} completed, {one.WorldsSampled} worlds,"
            + $" {one.Voided} voided: {one.VoidBreakdown}; faults: {string.Join(" | ", one.FaultLog)})");
        SameWorlds(one, two, "the same seed samples the same worlds twice");
        Check(one.VisitCounts.SequenceEqual(two.VisitCounts) && one.ChosenIndex == two.ChosenIndex,
            "the same seed rebuilt the same tree over the sampled worlds");

        // 策略壳：构造器收真牌表，读数从搜索身上聚合（一次决定一个 Search，它的累计就是这个决定的）。
        var policy = new MctsPolicy(new BeliefStub(belief), 5, 4, list);
        policy.Choose(game, actor, legal);
        Check(policy.Decisions == 1 && policy.WorldsSampled == 4 && policy.InstallFailures == 0 && policy.LastWorldArch >= 0,
            $"the policy exposes the world readouts of its last search (worlds {policy.WorldsSampled}, arch {policy.LastWorldArch})");
        Check(policy.WorldMs >= 0 && policy.LastWorldRedraw >= 0 && policy.LastWorldResidual >= 0 && policy.LastWorldShort >= 0,
            "the policy's world phase and per-decision counters are readable");
    }

    /// <summary>隔离：对手暗区里候选并集内的牌任意换位、换成并集里别的牌，抽到的世界照旧
    /// （采样器读的是张数、位置、标记和来路，不是牌是哪张）。</summary>
    private static void HiddenSwapsDoNotMoveTheWorlds(DeckList boarlock, IReadOnlyList<string> list)
    {
        (Game a, Controller actorA, List<PlayerTask> legalA) = RealDecision(boarlock, 11);
        (Game b, Controller actorB, List<PlayerTask> legalB) = RealDecision(boarlock, 11);
        Controller themB = actorB.PlayerId == 1 ? b.Player2 : b.Player1;
        Controller themA = actorA.PlayerId == 1 ? a.Player2 : a.Player1;
        Check(themB.HandZone.Count == themA.HandZone.Count && themB.DeckZone.Count == themA.DeckZone.Count,
            "the two games start from the same position");
        // 手牌里【并集内的牌】循环换位、牌库前两张互换、第三张换成一张并集牌——只在并集内的实体上动：
        // 非并集的牌（后手的硬币这类残差槽）按实体留真牌，把它挪到别的实体上，世界就该变（残差实体是
        // 世界的一部分）；这条场景的「换位不挪世界」只对并集内的牌成立。
        IPlayable[] handEntities = themB.HandZone.ToArray();
        var movable = handEntities.Where(entity => list.Contains(entity.Card.Id, StringComparer.Ordinal)).ToList();
        Check(movable.Count >= 2, $"the scenario needs two union cards in hand ({movable.Count})");
        Card[] defs = movable.Select(entity => entity.Card).ToArray();
        var hand = new Card[handEntities.Length];
        for (int i = 0; i < movable.Count; i++)
            hand[handEntities.IndexOf(movable[i])] = defs[(i + 1) % movable.Count];   // 并集内循环移一位
        IPlayable[] deck = themB.DeckZone.ToArray();
        var deckSlots = new Card[deck.Length];
        deckSlots[0] = deck[1].Card;
        deckSlots[1] = deck[0].Card;
        deckSlots[2] = defs[0];   // 并集内的手牌换进牌库（两处都在并集内）
        InstallCards(b, themB, hand, deckSlots);
        float[] belief = UniformBelief(actorA);
        var one = new Search(a, actorA, legalA, new BeliefStub(belief), 5, 12, list);
        var two = new Search(b, actorB, legalB, new BeliefStub(belief), 5, 12, list);
        while (!one.Done) one.Step();
        while (!two.Done) two.Step();
        SameWorlds(one, two, "permuting and exchanging the opponent's hidden union cards does not move the worlds");
        Check(one.ProvenanceRedrawn == two.ProvenanceRedrawn && one.ResidualKept == two.ResidualKept
            && one.KeepShort == two.KeepShort && one.WorldsSampled == two.WorldsSampled,
            $"the world counters match after the swap (redraw {one.ProvenanceRedrawn}/{two.ProvenanceRedrawn},"
            + $" residual {one.ResidualKept}/{two.ResidualKept}, short {one.KeepShort}/{two.KeepShort})");
        Check(one.VisitCounts.SequenceEqual(two.VisitCounts), "the tree walks the same way over the untouched slots");
    }

    /// <summary>残差：真牌不在候选并集里的暗牌，采样器把槽报成残差、不放牌（世界里就是真牌），
    /// 每个世界的残差清单都带着那张牌的实体号。</summary>
    private static void ResidualSlotsKeepTrueCards(IReadOnlyList<string> list)
    {
        DeckList boarlock = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile)).First(deck => deck.Id == CommandLine.Boarlock);
        (Game game, Controller actor, List<PlayerTask> legal) = RealDecision(boarlock, 11);
        Controller them = actor.PlayerId == 1 ? game.Player2 : game.Player1;
        var union = new HashSet<string>();
        foreach (Archetypes.Entry candidate in Archetypes.ForClass(them.HeroClass))
            foreach (string id in candidate.CardIds) union.Add(id);
        string foreign = ForeignCardId(union);
        var hand = new Card[them.HandZone.Count];   // 其余槽 null = 不换
        hand[0] = Cards.FromId(foreign);
        InstallCards(game, them, hand);
        Check(them.HandZone[0].Card.Id == foreign, "the scenario put a card from outside the candidate union into the opponent's hand");

        WorldSample sample = WorldSampler.Sample(game, them, UniformBelief(actor), list, 7UL);
        Check(sample.ResidualEntityIds.Contains(them.HandZone[0].Id),
            $"the foreign card's slot is residual in the sampler's output ({foreign})");
        Check(sample.HandSlots[0] == null, "the sampler puts no card into a residual slot (the true card stays)");

        var search = new Search(game, actor, legal, new BeliefStub(UniformBelief(actor)), 7, 8, list);
        while (!search.Done) search.Step();
        Check(search.Completed == 8 && search.Voided == 0 && search.ResidualKept >= 8,
            $"every simulation kept the residual slot's true card ({search.ResidualKept} kept over 8 worlds)");
        foreach (WorldRecord record in search.WorldLog)
            Check(record.ResidualEntityIds.Contains(them.HandZone[0].Id),
                "the foreign card's entity is in every world's residual list");
    }

    /// <summary>身份/位置标记：标记在的暗牌不重抽（世界里就是那张）、也不是残差。手牌里的两种标记都留原槽
    /// ——「偷来的手牌槽位随机」这一条 WorldSampler 现在表达不了（Install 不换身份标记实体的定义、手牌不重排，
    /// 组 C 的注释记了），这条先按留原槽钉住，Install 能移的时候再放开。</summary>
    private static void IdentityMarkedHandKeepsCardMovesSlot(IReadOnlyList<string> list)
    {
        DeckList boarlock = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile)).First(deck => deck.Id == CommandLine.Boarlock);
        (Game game, Controller actor, List<PlayerTask> legal) = RealDecision(boarlock, 11);
        Controller them = actor.PlayerId == 1 ? game.Player2 : game.Player1;
        Check(them.HandZone.Count >= 3, $"the scenario needs at least three hand cards ({them.HandZone.Count})");
        IPlayable marked = them.HandZone[1];
        IPlayable positioned = them.HandZone[2];
        HiddenZoneRules.SetKnownToOpponent(marked);
        HiddenZoneRules.SetPositionKnownToOpponent(positioned);

        WorldSample sample = WorldSampler.Sample(game, them, UniformBelief(actor), list, 9UL);
        Check(sample.HandSlots[1] == null && sample.HandSlots[2] == null,
            "the marked hand cards' slots are not re-dealt (their true cards stay)"
            + $" — got slot 1 = {sample.HandSlots[1]?.Id ?? "(null)"} against true {marked.Card.Id}"
            + $", slot 2 = {sample.HandSlots[2]?.Id ?? "(null)"} against true {positioned.Card.Id}"
            + $", marked={HiddenZoneRules.KnownToOpponent(marked)}, positioned={HiddenZoneRules.PositionKnownToOpponent(positioned)}");
        Check(!sample.ResidualEntityIds.Contains(marked.Id) && !sample.ResidualEntityIds.Contains(positioned.Id),
            "marked cards are not residual");
        // 只有身份标记的手牌：槽位随机（设计第 3 节，被偷方不知道它在第几张）——HandOrder 把它挪走，
        // 位置标记在的原槽不动。直接对副本装一次，核对落位：身份标记的牌换到别的槽，位置标记的留在第 2 张。
        Check(sample.HandOrder != null && sample.HandOrder[2] == 2 && sample.HandOrder[1] != 1,
            "the hand order moves the identity-marked card and keeps the position-marked one");
        Game installed = game.CloneForSimulation(7);
        Controller themClone = installed.Player1.PlayerId == them.PlayerId ? installed.Player1 : installed.Player2;
        HiddenZoneRules.Install(installed, themClone, sample);
        int markedAt = -1;
        for (int i = 0; i < themClone.HandZone.Count; i++)
        {
            if (themClone.HandZone[i].Card.Id == marked.Card.Id) markedAt = i;
            if (i == 2) Check(themClone.HandZone[i].Card.Id == positioned.Card.Id,
                "the position-marked hand card stays in its true slot after the install");
        }
        Check(markedAt >= 0 && markedAt != 1,
            $"the identity-marked hand card lands at a random slot, not its true one (got {markedAt})");

        var search = new Search(game, actor, legal, new BeliefStub(UniformBelief(actor)), 9, 8, list);
        while (!search.Done) search.Step();
        Check(search.Completed == 8 && search.Voided == 0, "every simulation completed with the marked cards in place");
        foreach (WorldRecord record in search.WorldLog)
            Check(!record.ResidualEntityIds.Contains(marked.Id) && !record.ResidualEntityIds.Contains(positioned.Id),
                "the marked cards stay out of every world's residual list");
    }

    // —— 世界安装故障的金丝雀（三类）——
    // 这三个场景各钉住一类曾经靠故障重试兜底的安装失败：无来路的衍生手牌 token、
    // 奥秘区的任务不在装填槽账里、装不进槽的类型被发进槽。

    /// <summary>无来路的衍生手牌 token：教派分歧（CATA_306）进手裂成两半，两半由 ShatterRules 的
    /// NewHandCard 造出来，不带任何来路标记。钉住它们的去处：残差（记录类别 R）、采样器不发牌、
    /// Install 装完之后两半还是真牌、每个世界都装得上且残差清单带着实体号。</summary>
    private static void DerivedHandTokensStayResidual(DeckList boarlock, IReadOnlyList<string> list)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = RealDecision(boarlock, 11);
        Controller them = actor.PlayerId == 1 ? game.Player2 : game.Player1;
        // 裂片落在手的两个边缘（Split 的注释：左右的边缘让它们不挨着）；手里留一张别的牌隔开，
        // 空手会让两半相邻、StabilizeHand 当场又把它们合回去。
        LeagueCardsProof.SetHand(game, them, "CS2_168", "CATA_306");
        List<IPlayable> halves = them.HandZone.Where(c => c.Card.Id is "CATA_306t1" or "CATA_306t2").ToList();
        Check(halves.Count == 2, $"the schism split into two hand tokens ({halves.Count})");
        Check(halves.All(h => HiddenZoneRules.ProvenanceOf(h).IsOpening && !HiddenZoneRules.KnownToOpponent(h)),
            "the split halves carry no provenance and no mark (the derived hand token class)");

        WorldSample sample = WorldSampler.Sample(game, them, UniformBelief(actor), list, 17UL);
        foreach (IPlayable half in halves)
        {
            int slot = SlotOf(them, half);
            Check(sample.ResidualEntityIds.Contains(half.Id),
                $"the derived hand token {half.Card.Id} is recorded R (residual)");
            Check(sample.HandSlots[slot] == null,
                $"the sampler puts no card into the derived token's slot ({half.Card.Id})");
        }

        Game world = game.CloneForSimulation(31);
        Controller cloneThem = world.Player1.PlayerId == them.PlayerId ? world.Player1 : world.Player2;
        HiddenZoneRules.Install(world, cloneThem, sample);   // 不抛：衍生 token 的槽没有发牌
        foreach (IPlayable half in halves)
            Check(world.IdEntityDic[half.Id].Card.AssetId == half.Card.AssetId,
                $"the derived token {half.Card.Id} keeps its true definition in the installed world");

        legal = Runner.Legal(game);
        var search = new Search(game, actor, legal, new BeliefStub(UniformBelief(actor)), 17, 8, list);
        while (!search.Done) search.Step();
        Check(search.Completed == 8 && search.Voided == 0 && search.InstallFailures == 0,
            $"every world installed cleanly with the derived tokens in hand ({search.VoidBreakdown};"
            + $" faults: {string.Join(" | ", search.FaultLog)})");
        Check(search.ResidualKept >= 8, $"every world kept the derived tokens as residual ({search.ResidualKept})");
        foreach (WorldRecord record in search.WorldLog)
            foreach (IPlayable half in halves)
                Check(record.ResidualEntityIds.Contains(half.Id),
                    $"the derived token {half.Card.Id} is in every world's residual list");
    }

    /// <summary>奥秘区的账目：对手的任务（一决胜负 SW_039，现代任务位）不在装填的奥秘槽账里，普通奥秘
    /// 是唯一的槽。装填端只核 secret.Count、只换 secret[i]，采样器要是按 SecretZone 的枚举器记槽
    /// （任务也数一张），两边一比就是「SecretSlots holds N slots against M secrets」、整个世界作废。
    /// 槽账走引擎的 InstallableSecretSlots（普通奥秘数组），任务留在真身、装填不碰它，每个世界都装得上。</summary>
    private static void QuestSitsOutsideTheInstallAccount(DeckList boarlock, IReadOnlyList<string> list)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = RealDecision(boarlock, 11);
        Controller them = actor.PlayerId == 1 ? game.Player2 : game.Player1;
        Check(Runner.Act(game, EndTurnTask.Any(actor)), "the actor ends the turn");
        LeagueCardsProof.SetHand(game, them, "SW_039", "DMF_236");
        MechanicProof.Mana(them, 10);
        PlayFor(game, them, "SW_039");
        PlayFor(game, them, "DMF_236");
        Spell quest = them.SecretZone.ModernQuests.FirstOrDefault(q => q.Card.Id == "SW_039");
        Check(quest != null, "the quest sits in the modern-quest slot");
        Check(them.SecretZone.Count == 1, "the plain secret is the only installable secret slot");
        Check(Runner.Act(game, EndTurnTask.Any(them)), "they end the turn");
        MechanicProof.Mana(actor, 10);
        legal = Runner.Legal(game);

        Check(HiddenZoneRules.InstallableSecretSlots(them.SecretZone).Count == them.SecretZone.Count,
            "the engine's install account is the plain-secret array");
        WorldSample sample = WorldSampler.Sample(game, them, UniformBelief(actor), list, 23UL);
        Check(sample.SecretSlots.Length == them.SecretZone.Count,
            $"SecretSlots covers exactly the install account ({sample.SecretSlots.Length} against {them.SecretZone.Count})");
        Game world = game.CloneForSimulation(23);
        Controller cloneThem = world.Player1.PlayerId == them.PlayerId ? world.Player1 : world.Player2;
        HiddenZoneRules.Install(world, cloneThem, sample);   // 不抛：任务在场时槽账不再错位
        Spell installedQuest = world.IdEntityDic[quest.Id] as Spell;
        Check(installedQuest != null && installedQuest.Card.Id == "SW_039"
            && installedQuest.Zone == cloneThem.SecretZone,
            "the quest keeps its true card and its slot (install never touches it)");

        var search = new Search(game, actor, legal, new BeliefStub(UniformBelief(actor)), 23, 8, list);
        while (!search.Done) search.Step();
        Check(search.Completed == 8 && search.Voided == 0 && search.InstallFailures == 0,
            $"every world installs cleanly while a quest sits in the secret zone ({search.VoidBreakdown};"
            + $" faults: {string.Join(" | ", search.FaultLog)})");
    }

    /// <summary>装不进槽的类型：排除清单本身（英雄牌换不动定义、随从和法术换得动），以及两个行为面——
    /// 候选并集里的英雄牌（刀锋女王 SC_004，无标记、开局来路）判残差、留真牌；来路重抽的真实池
    /// （FromHand 池里有英雄牌时）也过同一份清单，抽出来的每张都装得进槽，世界逐种子装得上。</summary>
    private static void UnswappableTypesAreNeverDealt(DeckList boarlock, IReadOnlyList<string> list)
    {
        Check(!HiddenZoneRules.DefinitionSwappable(Cards.FromId("SC_004")),
            "the install exclusion list refuses a hero card (SC_004)");
        Check(HiddenZoneRules.DefinitionSwappable(Cards.FromId("CS2_168"))
            && HiddenZoneRules.DefinitionSwappable(Cards.FromId("DMF_236")),
            "minions and spells stay installable");

        (Game game, Controller actor, List<PlayerTask> legal) = RealDecision(boarlock, 11);
        Controller them = actor.PlayerId == 1 ? game.Player2 : game.Player1;
        LeagueCardsProof.SetHand(game, them, "SC_004", "CS2_168", "CS2_029");
        IPlayable hero = them.HandZone.First(c => c.Card.Type == CardType.HERO);
        Check(them.HandZone.Count >= 3, "the scenario's hand holds the hero and two more cards");
        WorldSample sample = WorldSampler.Sample(game, them, UniformBelief(actor), list, 41UL);
        int heroSlot = SlotOf(them, hero);
        Check(sample.HandSlots[heroSlot] == null, "the hero card's slot is not dealt");
        Check(sample.ResidualEntityIds.Contains(hero.Id), "the hero card is recorded R (residual)");
        Game world = game.CloneForSimulation(41);
        Controller cloneThem = world.Player1.PlayerId == them.PlayerId ? world.Player1 : world.Player2;
        HiddenZoneRules.Install(world, cloneThem, sample);
        Check(world.IdEntityDic[hero.Id].Card.Type == CardType.HERO,
            "the hero card keeps its true definition in the installed world");

        // 来路重抽的池：给一张普通手牌记 FromHand 来路（池 = 手里的牌，里面有英雄牌），每个种子的
        // 每个槽都不许装换不动的牌，且逐种子装得上；至少有一个种子真的发出了重抽（检查不空转）。
        IPlayable provenanceCard = them.HandZone.First(c => c.Card.Type != CardType.HERO);
        HiddenZoneRules.SetProvenance(provenanceCard, new Provenance(ProvenanceKind.FromHand));
        int provenanceSlot = SlotOf(them, provenanceCard);
        int dealtSeeds = 0;
        for (ulong seed = 0; seed < 64; seed++)
        {
            WorldSample redraw = WorldSampler.Sample(game, them, UniformBelief(actor), list, seed);
            for (int i = 0; i < redraw.HandSlots.Length; i++)
            {
                Card card = redraw.HandSlots[i];
                Check(card == null || HiddenZoneRules.DefinitionSwappable(card),
                    $"seed {seed}: hand slot {i} would install {(card == null ? "null" : card.Type + " " + card.Id)} the install cannot relabel");
            }
            if (redraw.HandSlots[provenanceSlot] != null) dealtSeeds++;
            Game w = game.CloneForSimulation((long)seed + 1);
            Controller wThem = w.Player1.PlayerId == them.PlayerId ? w.Player1 : w.Player2;
            HiddenZoneRules.Install(w, wThem, redraw);   // 每个种子都装得上
        }
        Check(dealtSeeds > 0, $"the FromHand redraw actually dealt into its slot in {dealtSeeds} of 64 seeds");
    }

    /// <summary>替非当前玩家打一张无目标牌（换牌阶段之外的 proof 布置用）：法力顶满、按来源找合法打出。</summary>
    private static void PlayFor(Game game, Controller player, string id)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        IPlayable source = player.HandZone.First(c => c.Card.Id == id);
        PlayerTask task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id);
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    /// <summary>一张手牌的槽位下标（采样器的槽号就是区里的次序）。</summary>
    private static int SlotOf(Controller them, IPlayable card)
    {
        for (int i = 0; i < them.HandZone.Count; i++)
            if (ReferenceEquals(them.HandZone[i], card)) return i;
        return -1;
    }

    /// <summary>信念头就是抽原型的分布：belief 桩给 [0.1, 0.9]（野猪术是候选行 0，高低地战士是候选行 1——
    /// 这里就按 warlock 候选行 0/1），1,000 次模拟里候选行 1 的次数钉住确切数。采样器是固定的 splitmix64 流，
    /// 同一个种子和模拟数下这个数逐位可复现——先钉住 ±5σ 的带和主导性，确切数由 PinnedArchetype1Count 钉死。</summary>
    private static void BeliefDistributionPinsTheArchetypes(DeckList boarlock, IReadOnlyList<string> list)
    {
        const int PinnedArchetype1Count = 901;   // 容器里第一次跑出来的确切数（波次 32，种子 13，1,000 次模拟）
        (Game game, Controller actor, List<PlayerTask> legal) = RealDecision(boarlock, 11);
        var belief = new float[Observation.MaxCandidates];
        belief[0] = 0.1f;
        belief[1] = 0.9f;
        var search = new Search(game, actor, legal, new BeliefStub(belief), 13, 1000, list);
        while (!search.Done) search.Step();
        Check(search.Completed == 1000 && search.Voided == 0, $"all 1,000 simulations completed ({search.Completed}, {search.Voided} voided)");
        Check(search.WorldLog.Count == 1000, $"every completed simulation left a world record ({search.WorldLog.Count})");
        // 世界记录里的原型下标是全局原型表的序号，不是候选行的下标：两行候选各自换算成全局序号再数。
        Controller them = actor.PlayerId == 1 ? game.Player2 : game.Player1;
        IReadOnlyList<Archetypes.Entry> rows = Archetypes.ForClass(them.Hero.Card.Class);
        Check(rows.Count >= 2, $"the opponent's class has the two weighted candidate rows ({rows.Count})");
        int index0 = Archetypes.IndexOf(rows[0].Name);
        int index1 = Archetypes.IndexOf(rows[1].Name);
        int count0 = search.WorldLog.Count(record => record.ArchetypeIndex == index0);
        int count1 = search.WorldLog.Count(record => record.ArchetypeIndex == index1);
        Check(count0 + count1 == 1000, $"every draw landed on one of the two weighted rows ({count0} + {count1} of 1000)");
        Check(count1 >= 852 && count1 <= 948, $"p=0.9 over 1,000 fixed-seed draws lands within five sigma of 900 ({count1})");
        Check(count1 > count0, $"the heavier row draws more often ({count1} against {count0})");
        if (PinnedArchetype1Count > 0)
            Check(count1 == PinnedArchetype1Count,
                $"the pinned exact count of archetype index 1 holds ({count1} against {PinnedArchetype1Count})");
        else
            Check(false,
                $"pin PinnedArchetype1Count in this file to {count1} (the sampler is a fixed splitmix64 stream, so the count is exact);"
                + " this scenario stays red until the constant is pinned");
    }

    /// <summary>发牌的边：手牌换成候选并集里的牌、牌库再塞一串并集里的牌，未知槽远超任何一套版本牌表
    /// 发得出来的量——每个世界的池都发不满，KeepShort 按槽计数，第二次跑出同一个数。</summary>
    private static void KeepShortCountsShortVersions(DeckList boarlock, IReadOnlyList<string> list)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = RealDecision(boarlock, 11);
        Controller them = actor.PlayerId == 1 ? game.Player2 : game.Player1;
        int row = BeliefRow(them, boarlock.Archetype);
        Check(row >= 0, "the boarlock archetype is a candidate of the opponent's class");
        int archIndex = Archetypes.IndexOf(boarlock.Archetype);
        Check(archIndex >= 0, "the meta file carries the boarlock archetype");
        // 池的上限：原型画像的牌数和各套版本牌表的总张数里最大的那个。
        Archetypes.Entry entry = Archetypes.ForClass(them.HeroClass)[row];
        int cap = entry.CardIds.Count;
        foreach (Archetypes.VersionListInfo version in Archetypes.VersionLists(archIndex))
        {
            int total = version.Cards.Sum(card => card.Count);
            if (total > cap) cap = total;
        }
        // 未知手牌换成并集里的牌，公开的额外手牌保持原位、牌库再塞 60 张：未知槽远超池（残差槽不占池，硬币这类表外牌另算）。
        var hand = new Card[them.HandZone.Count];
        for (int i = 0; i < hand.Length; i++)
            if (!HiddenZoneRules.KnownToOpponent(them.HandZone[i]))
                hand[i] = Cards.FromId(entry.CardIds[i % entry.CardIds.Count]);
        InstallCards(game, them, hand);
        for (int k = 0; k < 60; k++)
            Entity.FromCard(them, Cards.FromId(entry.CardIds[(k + 7) % entry.CardIds.Count]),
                new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, them.DeckZone);
        var warlockUnion = new HashSet<string>();
        foreach (Archetypes.Entry candidate in Archetypes.ForClass(them.HeroClass))
            foreach (string id in candidate.CardIds) warlockUnion.Add(id);
        int unknown = them.HandZone.Count + them.DeckZone.Count + them.SecretZone.Count;
        int outside = them.HandZone.Count(entity => !warlockUnion.Contains(entity.Card.Id))
            + them.DeckZone.Count(entity => !warlockUnion.Contains(entity.Card.Id))
            + them.SecretZone.Count(entity => !warlockUnion.Contains(entity.Card.Id));
        int demand = unknown - outside;
        int perSim = demand - cap;
        Check(perSim > 0, $"the hidden zones outsize every version pool by {perSim} slots (demand {demand}, cap {cap})");
        var search = new Search(game, actor, legal, new BeliefStub(OneHotBelief(them, row)), 21, 12, list);
        while (!search.Done) search.Step();
        Check(search.Completed == 12 && search.Voided == 0 && search.WorldsSampled == 12,
            "every simulation completed with a world installed");
        Check(search.KeepShort >= 12 * perSim,
            $"a pool that cannot fill the zones keeps short every simulation ({search.KeepShort} kept short, at least {12 * perSim})");
        var again = new Search(game, actor, legal, new BeliefStub(OneHotBelief(them, row)), 21, 12, list);
        while (!again.Done) again.Step();
        Check(again.KeepShort == search.KeepShort, $"keep-short is deterministic for the same seed ({search.KeepShort})");
    }

    /// <summary>版本牌表按公开的牌排除：挑一张只在一套版本牌表里的牌放进对手墓地（公开的牌），
    /// 抽到的每个世界都是含它的那套版本牌表（其余的权重 0），belief one-hot 只抽这一个原型。</summary>
    private static void PublicCardExcludesVersions(DeckList boarlock, IReadOnlyList<string> list)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = RealDecision(boarlock, 11);
        Controller them = actor.PlayerId == 1 ? game.Player2 : game.Player1;
        int row = BeliefRow(them, boarlock.Archetype);
        Check(row >= 0, "the boarlock archetype is a candidate of the opponent's class");
        int archIndex = Archetypes.IndexOf(boarlock.Archetype);
        IReadOnlyList<Archetypes.VersionListInfo> versions = Archetypes.VersionLists(archIndex);
        Check(versions.Count >= 2, $"the boarlock archetype has more than one version list ({versions.Count})");
        string unique = null;
        for (int v = 0; v < versions.Count && unique == null; v++)
            foreach ((string Id, int Count) card in versions[v].Cards)
            {
                int lists = versions.Count(other => other.Cards.Any(c => c.Id == card.Id));
                if (lists == 1) { unique = card.Id; break; }
            }
        Check(unique != null, "the version lists carry a card that only one of them has");
        Entity.FromCard(them, Cards.FromId(unique), new EntityData { [GameTag.ZONE] = (int)Zone.GRAVEYARD }, them.GraveyardZone);
        var search = new Search(game, actor, legal, new BeliefStub(OneHotBelief(them, row)), 17, 16, list);
        while (!search.Done) search.Step();
        Check(search.Completed == 16 && search.Voided == 0 && search.WorldLog.Count == 16,
            "every simulation completed and left a world record");
        foreach (WorldRecord record in search.WorldLog)
        {
            Check(record.ArchetypeIndex == archIndex,
                $"the one-hot belief draws only that archetype ({record.ArchetypeIndex} against {archIndex};"
                + " WorldRecord.ArchetypeIndex is pinned to the Archetypes table index)");
            Check(record.VersionIndex >= 0 && record.VersionIndex < versions.Count
                && versions[record.VersionIndex].Cards.Any(card => card.Id == unique),
                $"the public card {unique} excludes the version lists without it (drew version {record.VersionIndex})");
        }
    }

    /// <summary>动作身份（spec §9）：一局只有「结束回合」可做的小局，对手手里五张暗牌（X，主版本牌表里张数最多的
    /// 便宜能攻击的随从）。原地换牌下每个槽的实体号在所有世界里都一样，X 被发到哪个槽却每个世界不同：
    /// 树展开对手的「打出 X」；别的世界里 X 在别的槽（实体号不同），按卡牌 ID 认出来、打得出来，
    /// 它上场以后的「攻击」经路径映射（原型实体号 → 本世界实体号）对上。同一批模拟再跑一遍逐项相同。</summary>
    private static void CrossWorldIdentityFollowsThePath(IReadOnlyList<string> list)
    {
        // 两个座位都是术士英雄：候选行第一行是野猪术（18 套版本牌表）。牌表是食人魔，两边都打不出。
        var ogres = Enumerable.Repeat(Cards.FromId(MechanicProof.Ogre), 30).ToList();
        var game = new Game(new GameConfig
        {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroClass = CardClass.WARLOCK, Player2HeroClass = CardClass.WARLOCK,
            Player1Deck = ogres, Player2Deck = ogres,
        });
        game.StartGame();
        Controller first = game.Player1;
        Controller them = game.Player2;
        LeagueCardsProof.SetHand(game, first);   // 一号位空手：合法清单只剩结束回合
        MechanicProof.Mana(first, 0);            // 技能也用不起
        List<PlayerTask> legal = Runner.Legal(game);
        Check(legal.Count == 1, $"the forced decision has only the turn end ({legal.Count})");
        // 找一个有版本牌表、主版本牌表里有便宜能攻击的随从的候选行（belief one-hot 就压它）。X 取张数最多的
        // 那张：张数多，X 落进对手手里的世界才多（一张的牌，五个暗槽抽到它不到一成半）。
        Archetypes.Entry entry = null;
        int archIndex = -1, row = -1;
        IReadOnlyList<Archetypes.VersionListInfo> versions = Array.Empty<Archetypes.VersionListInfo>();
        Archetypes.VersionListInfo star = null;
        string x = null;
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.HeroClass);
        for (int r = 0; r < candidates.Count && entry == null; r++)
        {
            int index = Archetypes.IndexOf(candidates[r].Name);
            IReadOnlyList<Archetypes.VersionListInfo> lists = Archetypes.VersionLists(index);
            if (lists.Count == 0) continue;
            Archetypes.VersionListInfo best = lists.OrderByDescending(version => version.Games).First();
            string found = best.Cards
                .Where(card =>
                {
                    Card def = Cards.FromId(card.Id);
                    return def != null && def.Type == CardType.MINION && def.Cost <= 1 && def[GameTag.ATK] >= 1;
                })
                .OrderByDescending(card => card.Count).Select(card => card.Id).FirstOrDefault();
            if (found == null || best.Cards.Count < 6) continue;
            entry = candidates[r];
            archIndex = index;
            row = r;
            versions = lists;
            star = best;
            x = found;
        }
        Check(entry != null, "the scenario found a candidate archetype whose top version list carries a cheap attacking minion and other cards");
        // 对手开局手里五张暗牌（都是 X）。原地换牌下每个槽的实体号在所有世界里都一样，X 被发到哪个槽
        // 却每个世界不同——「同一个树节点、不同的实体号」只从这里来：一张暗牌时 X 永远在同一个实体上，
        // 路径映射恒等，计不到命中。
        LeagueCardsProof.SetHand(game, them, x, x, x, x, x);
        // 主版本牌表里其余的牌都放进对手的墓地（公开的牌）：缺这些牌的版本牌表被排除，X 稳在池里。
        int placed = 0;
        foreach ((string Id, int Count) card in star.Cards)
        {
            if (card.Id == x) continue;
            Entity.FromCard(them, Cards.FromId(card.Id), new EntityData { [GameTag.ZONE] = (int)Zone.GRAVEYARD }, them.GraveyardZone);
            placed++;
        }
        Check(placed == star.Cards.Count - 1,
            $"the scenario's graveyard holds the other public cards of that version list ({placed} of {star.Cards.Count - 1})");
        var theirList = new List<string>();
        foreach ((string Id, int Count) card in star.Cards)
            for (int i = 0; i < card.Count; i++) theirList.Add(card.Id);
        // 命中要在树走到「引用那张上了场的 X」的那一层才计得到（X 没冲锋，攻击是对手的下一个回合才有）：
        // 根 → 对手打 X → 对手结束 → 一号位结束 → 对手的第二个决定。X 只在三成的世界里，所以 600 次。
        var search = new Search(game, first, legal, new BeliefStub(OneHotBelief(them, row)), 23, 600, theirList);
        while (!search.Done) search.Step();
        Check(search.Completed == 600 && search.Voided == 0,
            $"every simulation of the forced line completed ({search.Completed} of 600, {search.Voided} voided)");
        Check(search.PathMapHits > 0,
            $"the opponent's played card matched across worlds through the path map ({search.PathMapHits} remapped identity parts)");
        var again = new Search(game, first, legal, new BeliefStub(OneHotBelief(them, row)), 23, 600, theirList);
        while (!again.Done) again.Step();
        SameWorlds(search, again, "the forced line samples the same worlds twice");
        Check(search.VisitCounts.SequenceEqual(again.VisitCounts), "the same seed rebuilt the same tree over the forced line");
    }

    /// <summary>theirTrueList = null（默认参数）：不抽世界——WorldLog 空、世界计数全 0，树的行为和不抽世界的
    /// 第 3 步一致（同种子两次相同）。</summary>
    private static void NullListIsTheOldBehaviour(DeckList boarlock, IReadOnlyList<string> list)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = RealDecision(boarlock, 11);
        var belief = new BeliefStub(UniformBelief(actor));
        var one = new Search(game, actor, legal, belief, 11, 12);
        var two = new Search(game, actor, legal, belief, 11, 12);
        while (!one.Done) one.Step();
        while (!two.Done) two.Step();
        Check(one.WorldLog.Count == 0 && one.WorldsSampled == 0 && one.WorldMs == 0
            && one.ProvenanceRedrawn == 0 && one.ResidualKept == 0 && one.KeepShort == 0
            && one.InstallFailures == 0 && one.PathMapHits == 0,
            "without a true list nothing is sampled (no worlds, no world phase, no world counters)");
        Check(one.Completed == 12 && one.Voided == 0, "the simulations complete as before");
        Check(one.VisitCounts.SequenceEqual(two.VisitCounts) && one.ChosenIndex == two.ChosenIndex,
            "the default-constructor search keeps the step-3 determinism");
    }

    // —— 抽世界场景的小帮手 ——

    /// <summary>两次搜索的世界记录逐条相同（可复现的钉法）。</summary>
    private static void SameWorlds(Search one, Search two, string what)
    {
        Check(one.WorldLog.Count == two.WorldLog.Count,
            what + $": both runs logged the same number of worlds ({one.WorldLog.Count} against {two.WorldLog.Count})");
        for (int i = 0; i < one.WorldLog.Count && i < two.WorldLog.Count; i++)
        {
            WorldRecord a = one.WorldLog[i];
            WorldRecord b = two.WorldLog[i];
            Check(a.SimIndex == b.SimIndex && a.ArchetypeIndex == b.ArchetypeIndex && a.VersionIndex == b.VersionIndex
                && a.ResidualEntityIds.SequenceEqual(b.ResidualEntityIds),
                what + $": world record {i} differs (A arch {a.ArchetypeIndex} ver {a.VersionIndex}"
                + $" residual [{string.Join(",", a.ResidualEntityIds)}]"
                + $" vs B arch {b.ArchetypeIndex} ver {b.VersionIndex}"
                + $" residual [{string.Join(",", b.ResidualEntityIds)}])");
        }
    }

    /// <summary>手工装一组牌进对手的暗区（proof 的场景布置；对局里只有采样器走 Install）。</summary>
    private static void InstallCards(Game game, Controller them, Card[] hand = null, Card[] deck = null)
    {
        HiddenZoneRules.Install(game, them, new WorldSample
        {
            HandSlots = hand,
            DeckSlots = deck,
            SecretSlots = null,
            DeckOrder = null,
            SecretOrder = null,
            ArchetypeIndex = 0,
            VersionIndex = 0,
            Redrawn = 0,
            ProvenanceRedrawn = 0,
            Residual = 0,
            KeepShort = 0,
            ResidualEntityIds = Array.Empty<int>(),
        });
    }

    /// <summary>belief 的行序和候选行同序（评估器 belief 输出长 8，不是候选的行是 0）。</summary>
    private static int BeliefRow(Controller them, string archetypeName)
    {
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.HeroClass);
        for (int i = 0; i < candidates.Count; i++)
            if (candidates[i].Name == archetypeName) return i;
        return -1;
    }

    /// <summary>候选行上的均匀分布（占位的 belief；采样器按这个抽原型）。</summary>
    private static float[] UniformBelief(Controller them)
    {
        int count = Archetypes.ForClass(them.HeroClass).Count;
        var belief = new float[Observation.MaxCandidates];
        for (int i = 0; i < count && i < belief.Length; i++) belief[i] = 1f / count;
        return belief;
    }

    /// <summary>全部质量压在一行候选上。</summary>
    private static float[] OneHotBelief(Controller them, int row)
    {
        var belief = new float[Observation.MaxCandidates];
        if (row >= 0 && row < belief.Length) belief[row] = 1f;
        return belief;
    }

    /// <summary>一张装得了、不在候选并集里的基础牌（残差场景的「表外牌」；并集是全部候选的画像牌）。</summary>
    private static string ForeignCardId(HashSet<string> union)
    {
        foreach (string id in new[] { "CS2_120", "CS2_029", "CS2_023", "CS2_024", "CS2_025", "CS2_031", "CS2_032", "CS2_042" })
        {
            if (union.Contains(id)) continue;
            Card card;
            try { card = Cards.FromId(id); }
            catch { continue; }
            if (card != null) return id;
        }
        Check(false, "the scenario needs a loadable card outside the candidate union");
        return null;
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
        // 一批一条结果：波次批评估一次交一批叶子，桩按批逐条答（旧的单结果形状是单叶调用时代的）。
        // 搜索只读 logits/value/keep/belief/unseen：没有的头（route）不装，null 的语义见 EvaluatorResult。
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
            {
                int count = Math.Max(1, batch[i].ActionCount);
                results[i] = new EvaluatorResult { Logits = new float[count], Value = 0.5f, WinNow = 0f, LoseSoon = 0f,
                    Keep = new float[10], Belief = new float[8], Unseen = 1 };
            }
            return results;
        }

        void IDisposable.Dispose() { }
    }

    /// <summary>V 模型的评估器桩：只有价值头——Logits/Keep/Belief/Route 都是 null（评估器对缺头的同一约定），
    /// 值恒 0.5。先验走 Priors 的均匀路径，截断值仍是价值头。</summary>
    private sealed class ValueOnlyEvaluator : IEvaluator
    {
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
                results[i] = new EvaluatorResult { Value = 0.5f, WinNow = 0.5f, LoseSoon = 0.5f, Unseen = 0 };
            return results;
        }

        void IDisposable.Dispose() { }
    }

    /// <summary>belief 桩：logits 全 0（先验均匀）、值恒 0.5、不拒答，belief 构造时给（抽世界场景用，
    /// 不起 ONNX）。Belief 给 null 时评估器不答 belief（采样器自己退占比）。</summary>
    private sealed class BeliefStub : IEvaluator
    {
        private readonly float[] _belief;

        public BeliefStub(float[] belief) => _belief = belief;

        // 一批一条结果：波次批评估一次交一批叶子，桩按批逐条答。
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
            {
                int count = Math.Max(1, batch[i].ActionCount);
                results[i] = new EvaluatorResult { Logits = new float[count], Value = 0.5f, WinNow = 0f, LoseSoon = 0f,
                    Keep = new float[10], Belief = _belief, Unseen = 0 };
            }
            return results;
        }

        void IDisposable.Dispose() { }
    }

    /// <summary>分数按动作行下标递减（−10·i）的桩，值构造时给、不拒答：靠前的动作稳赢，挑选不靠噪声（护栏场景）。</summary>
    private sealed class IndexOrderEvaluator : IEvaluator
    {
        private readonly float _value;

        public IndexOrderEvaluator(float value = 0.5f) => _value = value;

        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
            {
                int count = Math.Max(1, batch[i].ActionCount);
                var logits = new float[count];
                for (int a = 0; a < count; a++) logits[a] = -10f * a;
                results[i] = new EvaluatorResult { Logits = logits, Value = _value, WinNow = 0f, LoseSoon = 0f,
                    Keep = new float[10], Belief = new float[8], Unseen = 0 };
            }
            return results;
        }

        void IDisposable.Dispose() { }
    }

    /// <summary>只有对手回合的叶子拒答的桩（unseen 1）：根方是先手，观察第 0 行第 1 格是「我是先手」，对手看得见的观察那一格是 0；
    /// 根方行动的叶子值恒 1，分数按动作行下标递减。</summary>
    private sealed class OpponentTurnRefusesEvaluator : IEvaluator
    {
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
            {
                int count = Math.Max(1, batch[i].ActionCount);
                var logits = new float[count];
                for (int a = 0; a < count; a++) logits[a] = -10f * a;
                results[i] = new EvaluatorResult { Logits = logits, Value = 1f, WinNow = 0f, LoseSoon = 0f,
                    Keep = new float[10], Belief = new float[8], Unseen = batch[i].Num1(0, 1) == 0 ? 1 : 0 };
            }
            return results;
        }

        void IDisposable.Dispose() { }
    }

    /// <summary>第三次调用给 NaN 的桩（顺序波里根评估是第一次，之后每次尝试一片叶子），其余值恒 0.25：值非法一次。</summary>
    private sealed class IllegalOnceEvaluator : IEvaluator
    {
        private int _calls;

        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            int call = _calls++;
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
            {
                int count = Math.Max(1, batch[i].ActionCount);
                var logits = new float[count];
                for (int a = 0; a < count; a++) logits[a] = -10f * a;
                results[i] = new EvaluatorResult { Logits = logits, Value = call == 2 ? float.NaN : 0.25f, WinNow = 0f, LoseSoon = 0f,
                    Keep = new float[10], Belief = new float[8], Unseen = 0 };
            }
            return results;
        }

        void IDisposable.Dispose() { }
    }
}
