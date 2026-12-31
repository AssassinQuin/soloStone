using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 评估器（sim/league/Evaluator.cs）的 proof：OnnxEvaluator 按格式 3 打包 13 个输入（状态 171 行、动作 512 行、
// 九份卡组画像）、一次推理按模型元数据的 outputs 读输出（新约定：头集缺的头不读，route 的宽是元数据
// route_classes）。用的是 tests/league-tools/data/tiny-evaluator.onnx（V2 第 7 步起的 fixture：元数据带
// outputs、route_classes=4、head_set=v2；旧一格的 tiny-policy.onnx 留给 game-log proof 钉旧装载路径）。
// 五个场景：装载读出的元数据三件套（outputs 列出 v2 的八个、route_classes 4、head_set v2）钉住评估器不硬编码
// 输出表和宽度；价值头只读状态行——同一局面两份动作清单各评一次（同一个评估器），五个状态输出（value、win_now、
// lose_soon、belief、route）逐一精确相等，logits 的长度各随各的清单的动作数；200 个动作（过了旧接口的动作段）
// 一次照样全打分，fixture 的分是动作的种类码，END_TURN/CONCEDE 两种值交替、次序对上；keep/belief/route 三个
// 向量都在（10/8/按元数据的 4），三个状态值是有限数；候选一份都没有时（候选行抹成空，deck_valid 第 1 到 8 份全 0）
// belief 输出全 0——和真实网络一致（softmax 全掩后乘上全 0 的掩码）；词表闸——词表前两行对调的 fixture
// 在装载时被拒绝，异常消息说出第一处不同的位置；检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class EvaluatorProof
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

    [GroupProof("league-evaluator")]
    internal static void Run()
    {
        Archetypes.Load(DeckList.FindFile(MetaFile));
        using var evaluator = new OnnxEvaluator(Model());
        MetadataIsRead(evaluator);
        ValueIgnoresActions(evaluator);
        ManyActionsAreStillScored(evaluator);
        StateOutputsAreThere(evaluator);
        NoCandidatesReportZeroBelief(evaluator);
        WrongVocabularyIsRefused();
        Console.WriteLine("PASS league evaluator: the evaluator packs the format 3 tensors for a batch and reads the outputs"
            + " the model's metadata lists (no hard-coded output table),"
            + " the five state outputs (value, win_now, lose_soon, belief, route) come out of the state rows alone"
            + " (two action lists on one position give the same five, the logits match each list's action count),"
            + " 200 actions are scored in one pass with a score that alternates with the action kind,"
            + " keep (10), belief (8) and route (the metadata's route_classes) come back for every decision,"
            + " an observation whose candidate rows are all blank packs deck_valid all zero and reports an all-zero belief,"
            + " and a model whose card vocabulary puts the first two rows in the wrong order is refused at load with the first differing position named");
    }

    // 元数据三件套：outputs 列出这次导出的输出（fixture 是 v2 的八个，次序照训练器 model.py 的 OUTPUTS）、
    // route_classes 是路线头的宽、head_set 是头集的名字。评估器的输出表和 route 宽从这几条来，不硬编码。
    private static void MetadataIsRead(OnnxEvaluator evaluator)
    {
        Check(evaluator.Outputs.SequenceEqual(new[]
                { "logits", "value", "win_now", "lose_soon", "keep", "belief", "route", "unseen" }),
            "the fixture's outputs metadata lists the eight outputs in the trained order ("
            + string.Join("/", evaluator.Outputs) + ")");
        Check(evaluator.RouteClasses == 4, "route_classes comes from the metadata (the route head's width, " + evaluator.RouteClasses + ")");
        Check(evaluator.HeadSet == "v2", "head_set names the trained head set (" + evaluator.HeadSet + ")");
    }

    // 价值不读动作：同一个局面，一份真清单、一份 300 个过回合，各评一次（同一个 OnnxEvaluator）。
    // 五个状态输出逐一精确相等（同一输入必然同值）；logits 的长度分别是两份清单的动作数。
    private static void ValueIgnoresActions(OnnxEvaluator evaluator)
    {
        Game game = LeagueCardsProof.NewGame(true, "CS2_200");
        Controller player = game.Player1;
        IReadOnlyList<PlayerTask> natural = player.Options();
        Observation withActions = Observation.Build(game, player, natural);
        List<PlayerTask> ends = Enumerable.Range(0, 300).Select(_ => (PlayerTask)EndTurnTask.Any(player)).ToList();
        Observation endsOnly = Observation.Build(game, player, ends);
        EvaluatorResult one = evaluator.Evaluate(new[] { withActions })[0];
        EvaluatorResult two = evaluator.Evaluate(new[] { endsOnly })[0];
        // 同场面不同动作、同哈希不同动作卡牌都不能复用。完全相同的非相邻行只推理一次。
        var copy = Observation.Build(game, player, natural);
        var changed = Observation.Build(game, player, natural);
        changed.ActionCard[0]++;
        long before = evaluator.InferredRows;
        var batch = evaluator.Evaluate(new[] { withActions, endsOnly, copy, changed });
        Check(evaluator.InferredRows - before == 3 && batch.Length == 4, "only equal network inputs share a row");
        Check(batch[0].Logits.SequenceEqual(batch[2].Logits) && batch[1].Logits.SequenceEqual(two.Logits)
            && batch[0].Value == batch[2].Value && !ReferenceEquals(batch[0].Logits, batch[2].Logits),
            "scattered predictions preserve order and independent buffers");
        Check(one.Value == two.Value, $"the value is the same whatever the action list is ({one.Value} against {two.Value})");
        Check(one.WinNow == two.WinNow, $"win_now is the same whatever the action list is ({one.WinNow} against {two.WinNow})");
        Check(one.LoseSoon == two.LoseSoon, $"lose_soon is the same whatever the action list is ({one.LoseSoon} against {two.LoseSoon})");
        Check(one.Belief.SequenceEqual(two.Belief), "the belief is the same whatever the action list is");
        Check(one.Route.SequenceEqual(two.Route), "the route is the same whatever the action list is");
        Check(one.Logits.Length == withActions.ActionCount,
            $"the logits match the first list's action count ({one.Logits.Length} of {withActions.ActionCount})");
        Check(two.Logits.Length == ends.Count,
            $"the logits match the second list's action count ({two.Logits.Length} of {ends.Count})");
        Check(one.Logits.All(float.IsFinite) && two.Logits.All(float.IsFinite), "every score is a finite number");
        Check(one.Unseen == 0 && two.Unseen == 0, "the fixture model never reports an unseen card");
    }

    // 动作过了 96 照样打分：200 个交替的过回合、投降，一次进推理。200 个有限分，分数随动作种类交替
    // （fixture 的分是种类码，END_TURN/CONCEDE 两种值交替出现），次序对上。
    private static void ManyActionsAreStillScored(OnnxEvaluator evaluator)
    {
        Game game = LeagueCardsProof.NewGame(true, "CS2_200");
        Controller player = game.Player1;
        List<PlayerTask> legal = Enumerable.Range(0, 200)
            .Select(i => i % 2 == 0 ? (PlayerTask)EndTurnTask.Any(player) : ConcedeTask.Any(player)).ToList();
        Observation observation = Observation.Build(game, player, legal);
        EvaluatorResult result = evaluator.Evaluate(new[] { observation })[0];
        Check(result.Logits.Length == legal.Count, $"200 actions are all scored ({result.Logits.Length} of {legal.Count})");
        Check(result.Logits.All(float.IsFinite), "every score of the 200 is a finite number");
        float even = result.Logits[0], odd = result.Logits[1];
        Check(even != odd, "the two action kinds score differently (" + even + " against " + odd + ")");
        bool alternates = true;
        for (int i = 0; i < result.Logits.Length; i++)
            if (result.Logits[i] != (i % 2 == 0 ? even : odd)) { alternates = false; break; }
        Check(alternates, "the scores alternate with the action kind (END_TURN against CONCEDE), in order");
    }

    // 三个向量都在：换牌的「留」10 个、对方的候选卡组 8 个、路线按元数据的宽（route_classes）；三个状态值是有限数。
    private static void StateOutputsAreThere(OnnxEvaluator evaluator)
    {
        Game game = LeagueCardsProof.NewGame(true, "CS2_200");
        Controller player = game.Player1;
        Observation observation = Observation.Build(game, player, new List<PlayerTask> { EndTurnTask.Any(player) });
        EvaluatorResult result = evaluator.Evaluate(new[] { observation })[0];
        Check(result.Keep.Length == Observation.MaxHand, $"keep comes back for every hand row ({result.Keep.Length})");
        Check(result.Belief.Length == Observation.MaxCandidates, $"belief comes back for every candidate deck ({result.Belief.Length})");
        Check(result.Route.Length == evaluator.RouteClasses,
            $"the route comes back one number per route class in the metadata ({result.Route.Length} of {evaluator.RouteClasses})");
        Check(float.IsFinite(result.Value) && float.IsFinite(result.WinNow) && float.IsFinite(result.LoseSoon),
            $"the three state values are finite numbers ({result.Value}/{result.WinNow}/{result.LoseSoon})");
    }

    // 候选一份都没有时 belief 输出全 0（钉住的约定，和真实网络一致：softmax 给出均匀，再乘上全 0 的掩码）。
    // 装载了环境表之后每个职业都有候选，在引擎里造不出「对方职业没有原型」的观察——最省事的路是照旧
    // 编一份观察，再把 8 个候选行（第 10 到 17 行）的原型序号抹成 -1：评估器据此把这些行按空行打包
    // （valid 0、deck_valid 第 1 到 8 份全 0）。旁边留一份没抹的对照：belief 确实有候选、不全 0，
    // 全 0 不是模型恒有的输出。
    private static void NoCandidatesReportZeroBelief(OnnxEvaluator evaluator)
    {
        Game game = LeagueCardsProof.NewGame(true, "CS2_200");
        Controller player = game.Player1;
        EvaluatorResult control = evaluator.Evaluate(
            new[] { Observation.Build(game, player, new List<PlayerTask> { EndTurnTask.Any(player) }) })[0];
        Check(control.Belief.Any(value => value != 0f), "the control observation carries candidates (the pool has this class)");
        Observation blank = Observation.Build(game, player, new List<PlayerTask> { EndTurnTask.Any(player) });
        for (int row = Observation.FixedRows - Observation.MaxCandidates; row < Observation.FixedRows; row++)
            blank.Deck[row] = Observation.None;
        EvaluatorResult zeros = evaluator.Evaluate(new[] { blank })[0];
        Check(zeros.Belief.All(value => value == 0f),
            $"an observation whose candidate rows are all blank reports an all-zero belief ({string.Join("/", zeros.Belief)})");
    }

    // 词表闸（不变量 ⑧）：fixture 和 tiny-evaluator.onnx 只差卡牌词表前两行的对调，装载必须抛
    // InvalidOperationException，消息点出第一处不同的位置（位置 0）和两边各自的卡牌 ID。
    private static void WrongVocabularyIsRefused()
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        string wrong = Path.Combine(root, "tests", "league-tools", "data", "tiny-evaluator-wrong-vocab.onnx");
        Check(File.Exists(wrong), "the wrong-vocabulary fixture is in the tree (" + wrong + ")");
        string message = null;
        try
        {
            using var evaluator = new OnnxEvaluator(wrong);
        }
        catch (InvalidOperationException ex)
        {
            message = ex.Message;
        }
        Check(message != null, "a model whose card vocabulary is off by one is refused at load");
        Check(message != null && message.Contains("card vocab") && message.Contains("at 0"),
            "the refusal names the first differing position (position 0): " + message);
        Check(message != null && message.Contains("AT_001") && message.Contains("ART_BOT_Bundle_001"),
            "the refusal names both vocabularies' ids at position 0: " + message);
    }
}
