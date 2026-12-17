using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 评估器（sim/league/Evaluator.cs）的 proof：OnnxEvaluator 按格式 3 打包 13 个输入（状态 171 行、动作 512 行、
// 九份卡组画像）、一次推理读 8 个输出（logits/value/win_now/lose_soon/keep/belief/route/unseen）。
// 用的是 tests/league-tools/data/tiny-policy.onnx（fixture 由主代理重生成到 8 输出接口之前这里跑不绿——预期）。
// 四个场景：价值头只读状态行——同一局面两份动作清单各评一次（同一个评估器），五个状态输出（value、win_now、
// lose_soon、belief、route）逐一精确相等，logits 的长度各随各的清单的动作数；200 个动作（过了旧接口的动作段）
// 一次照样全打分，fixture 的分是动作的种类码，END_TURN/CONCEDE 两种值交替、次序对上；keep/belief/route 三个
// 向量都在（10/8/8），三个状态值是有限数；候选一份都没有时（候选行抹成空，deck_valid 第 1 到 8 份全 0）
// belief 输出全 0——和真实网络一致（softmax 全掩后乘上全 0 的掩码）。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class EvaluatorProof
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

    [GroupProof("league-evaluator")]
    internal static void Run()
    {
        Archetypes.Load(DeckList.FindFile(MetaFile));
        using var evaluator = new OnnxEvaluator(Model());
        ValueIgnoresActions(evaluator);
        ManyActionsAreStillScored(evaluator);
        StateOutputsAreThere(evaluator);
        NoCandidatesReportZeroBelief(evaluator);
        Console.WriteLine("PASS league evaluator: the evaluator packs the format 3 tensors for a batch and reads the eight outputs,"
            + " the five state outputs (value, win_now, lose_soon, belief, route) come out of the state rows alone"
            + " (two action lists on one position give the same five, the logits match each list's action count),"
            + " 200 actions are scored in one pass with a score that alternates with the action kind,"
            + " keep (10), belief (8) and route (8) come back for every decision,"
            + " and an observation whose candidate rows are all blank packs deck_valid all zero and reports an all-zero belief");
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

    // 五个状态输出都在：换牌的「留」10 个、对方的候选卡组 8 个、路线 8 个；三个状态值是有限数。
    private static void StateOutputsAreThere(OnnxEvaluator evaluator)
    {
        Game game = LeagueCardsProof.NewGame(true, "CS2_200");
        Controller player = game.Player1;
        Observation observation = Observation.Build(game, player, new List<PlayerTask> { EndTurnTask.Any(player) });
        EvaluatorResult result = evaluator.Evaluate(new[] { observation })[0];
        Check(result.Keep.Length == Observation.MaxHand, $"keep comes back for every hand row ({result.Keep.Length})");
        Check(result.Belief.Length == Observation.MaxCandidates, $"belief comes back for every candidate deck ({result.Belief.Length})");
        Check(result.Route.Length == Observation.MaxCandidates, $"route comes back for every route ({result.Route.Length})");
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
}
