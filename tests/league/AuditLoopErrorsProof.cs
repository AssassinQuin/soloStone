using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class AuditLoopErrorsProof
{
    [GroupProof("audit-loop-errors")]
    internal static void Run()
    {
        var deck = ProofScaffold.SmokeDeck("HERO_08", "loop", ("CS2_168", 8));
        var spec = new GameSpec(deck, deck, 17) { Shuffled = false };
        void Both(string fault, bool crash, int actions, int steps, string detail)
        {
            var policy = new FaultPolicy(fault);
            var sim = Runner.Play(spec, policy, policy, check: true);
            var rec = RecordedGame.Play(spec, policy, policy, out var record, check: true);
            MechanicProof.Check(sim.Actions == actions && rec.Actions == steps && record.Steps.Count == steps,
                $"{fault}: accepted actions {sim.Actions}, recorded steps {rec.Actions}/{record.Steps.Count}");
            foreach (var result in new[] { sim, rec })
                MechanicProof.Check(!result.Finished && result.Crashed == crash && result.Winner == 0
                    && result.Error?.Contains(detail) == true, $"{fault}: {result.Error}");
            if (fault == "policy")
                MechanicProof.Check(sim.Error.Contains("action 3: before choosing") && rec.Error.Contains("action 3: before choosing"),
                    "a failed choice must not name the previous mulligan");
            MechanicProof.Check(record.Result.Winner == 0 && rec.Turns == sim.Turns, "failed games have no winner");
        }
        Both("policy", true, 2, 0, "policy failure");
        Both("illegal", false, 2, 0, "not legal");
        Both("reject", false, 0, 0, "engine rejected");
        Both("mulligan", true, 1, 0, "after step 1");
        Both("invariant", true, 3, 1, "after step 3");

        var keys = MechanicProof.NewGame();
        MechanicProof.SetHand(keys.Player1, MechanicProof.Wisp, MechanicProof.Wisp);
        ProofScaffold.Summon(keys.Player1, MechanicProof.Raptor);
        var tasks = Runner.Legal(keys).OfType<PlayCardTask>().ToArray();
        MechanicProof.Check(tasks.Length >= 2 && tasks.Select(t => Runner.Key(t, keys)).Distinct().Count() == tasks.Length,
            "same card id at different hand and board positions must not collide");
        var normal = new ReturnOnePolicy(11, 17);
        var result = RecordedGame.Play(spec, normal, normal, out var record, check: true);
        var replay = ReplayPlayer.Replay(record, verbose: false);
        MechanicProof.Check(result.Finished && !result.Crashed && result.Error == null
            && replay.FullyMatched && replay.LegalFindings.Count == 0, $"checked game replays: {result.Error} {replay}");
    }

    private sealed class FaultPolicy(string fault) : IPolicy
    {
        public string Name => "fault";
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            {
                // 选择已过期：列表里的任务仍是原对象，引擎在执行时拒绝。
                if (fault == "reject") player.Choice = null;
                if (fault == "mulligan") player.BaseMana = 15;
                return legal[^1];
            }
            if (fault == "policy") throw new InvalidOperationException("policy failure");
            if (fault == "illegal") return null!;
            player.BaseMana = 15;
            return legal.OfType<EndTurnTask>().Single();
        }
    }
}
