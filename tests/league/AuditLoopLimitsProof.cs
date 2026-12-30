using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class AuditLoopLimitsProof
{
    [GroupProof("audit-loop-limits")]
    internal static void Run()
    {
        (string Card, int Count)[] cards = [("CS2_168", 2), ("CS2_172", 2), ("CS2_200", 2), ("CS2_029", 2)];
        var jaina = ProofScaffold.SmokeDeck("HERO_08", "audit-jaina", cards);
        var spec = new GameSpec(jaina, jaina, 17) { Shuffled = false };

        // 动作描述按卡牌 ID 区分目标。打英雄 29 次后打一次随从，再连续打英雄 30 次。
        Both(spec, (_, index) => index == 29, 61, 2, "same action 30 times in a row", "HERO_POWER - HERO_08");
        // 第 300 步可以结束回合，下一回合做满 300 步后，策略不再收到第 301 次询问。
        Both(spec, (turn, index) => turn == 2 && index == 299 ? null : index % 2 == 0,
            601, 3, "action limit of 300", "HERO_POWER");
        Both(spec, (_, index) => index == 109 ? null : index % 2 == 0,
            19998, 183, "action limit of 20000", "HERO_POWER");
        Both(spec, (_, _) => null, 200, 201, "turn 201 exceeds 200", "END_TURN");

        var capped = new ScriptedPolicy((_, _) => false);
        var limited = Runner.Play(Runner.NewGame(spec), capped, capped, maxActions: 10);
        CheckStop(limited, 10, 2, "action limit of 10", "HERO_POWER");
        MechanicProof.Check(capped.Decisions == 10, "the custom limit stops before another policy call");

        NormalGame(spec);
    }

    private static void Both(GameSpec spec, Func<int, int, bool?> target, int recordSteps, int turn,
        string limit, string lastAction)
    {
        var simPolicy = new ScriptedPolicy(target);
        var sim = Runner.Play(spec, simPolicy, simPolicy);
        var recPolicy = new ScriptedPolicy(target);
        var rec = RecordedGame.Play(spec, recPolicy, recPolicy, out var record);
        CheckStop(rec, recordSteps, turn, limit, lastAction);
        CheckStop(sim, recordSteps + 2, turn, limit, lastAction);
        MechanicProof.Check(rec.Error == sim.Error && record.Steps.Count == recordSteps
            && simPolicy.Decisions == sim.Actions && recPolicy.Decisions == sim.Actions,
            "both loops stop before another decision and the recorder retains every accepted non-mulligan action");
    }

    private static void CheckStop(GameResult result, int actions, int turn, string limit, string lastAction) =>
        MechanicProof.Check(!result.Finished && !result.Crashed && result.Actions == actions && result.Turns == turn
            && result.Error?.Contains(limit) == true && result.Error.Contains(lastAction),
            $"expected {limit} after {actions} actions on turn {turn}, got {result.Actions} on turn {result.Turns}: {result.Error}");

    private static void NormalGame(GameSpec spec)
    {
        var policy = new ReturnOnePolicy(11, 17);
        var result = RecordedGame.Play(spec, policy, policy, out var record);
        var opponent = new ReturnOnePolicy(11, 17);
        var sim = Runner.Play(spec, opponent, opponent);
        MechanicProof.Check(result.Finished && sim.Finished && result.Error == null && sim.Error == null
            && result.Winner == sim.Winner && result.Actions == record.Steps.Count && sim.Actions == result.Actions + 2,
            $"the fixed game ends normally in both loops: {result.Error}, {sim.Error}");
        var boundary = new ReturnOnePolicy(11, 17);
        var exact = Runner.Play(Runner.NewGame(spec), boundary, boundary, maxActions: sim.Actions);
        MechanicProof.Check(exact.Finished && exact.Error == null && exact.Actions == sim.Actions && exact.Winner == sim.Winner,
            "a game can finish on the last permitted action");
        MechanicProof.Check(record.Decks["1"].Cards.SequenceEqual(spec.Deck1.Cards.Select(card => card.Id))
            && record.Decks["2"].Cards.SequenceEqual(spec.Deck2.Cards.Select(card => card.Id))
            && record.Mulligan.Values.All(m => m.Opening.Count(id => !ReplayCapture.IsCoin(id)) - m.Keep.Count == 1
                && m.Draws.Count > 0),
            "unshuffled deck order and one replaced card per player survive recording");
        var replay = ReplayPlayer.Replay(record, verbose: false);
        MechanicProof.Check(replay.FullyMatched && replay.LegalFindings.Count == 0,
            $"the replay agrees with the recorded mulligans and legal action trace: {replay}");
        bool rejected = false;
        try { RecordedGame.Play(spec with { Shuffled = true }, policy, policy, out _); }
        catch (ArgumentException error) when (error.ParamName == "spec") { rejected = true; }
        MechanicProof.Check(rejected, "recording rejects a shuffled spec");
    }

    // 考达拉幼龙让火焰冲击可以连用。测试补充护甲和法力，动作仍从引擎提供的清单中选取。
    private sealed class ScriptedPolicy(Func<int, int, bool?> target) : IPolicy
    {
        private int _turn;
        private int _index;
        public string Name => "audit-loop-limits";
        internal int Decisions { get; private set; }

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            Decisions++;
            if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN) return legal[^1];

            game.Player1.Hero.Armor = 1000;
            game.Player2.Hero.Armor = 1000;
            if (game.Turn == 1)
            {
                foreach (var seat in new[] { game.Player1, game.Player2 })
                {
                    LeagueCardsProof.Summon(seat, "AT_008");
                    seat.BaseMana = 10;
                }
                return legal.OfType<EndTurnTask>().Single();
            }
            if (game.Turn != _turn)
            {
                _turn = game.Turn;
                _index = 0;
            }
            player.UsedMana = 0;
            bool? hitMinion = target(_turn, _index++);
            if (hitMinion == null) return legal.OfType<EndTurnTask>().Single();
            var drake = player.BoardZone.Single();
            drake.Damage = 0;
            ICharacter victim = hitMinion.Value ? drake : player.Hero;
            return legal.OfType<HeroPowerTask>().Single(task => task.Target == victim);
        }
    }
}
