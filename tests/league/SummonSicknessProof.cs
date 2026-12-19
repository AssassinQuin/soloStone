using System;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 召唤失调：随从进场即失调，不管召唤发生在谁的回合（零售规则：本轮不能攻击，它的主人下回合开始时醒来）。
// 2026-12-19 的重演库诊断：BoardZone.Add 只给「当前玩家的召唤」失调，对手回合被召唤到对方盘面的随从
// （食物大战 VAC_533 派到对面的主菜、肮脏的老鼠 CORE_CFM_790 拽出来的恐龙统领）引擎里一直是醒着的，
// 实机日志里它们是失调的。修法：Add 的当前玩家分支加 else 支，对手回合的召唤同样失调；冲锋照旧进场
// 即醒；突进的「只许打随从」只限进场的那一个回合——对手回合里本来就打不了，不记 AttackableByRush。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SummonSicknessProof
{
    [GroupProof("summon-sickness")]
    internal static void Run()
    {
        OwnTurnSummonIsSick();
        OpponentTurnSummonIsSick();
        OpponentTurnChargeSummonIsAwake();
        OpponentTurnRushSummonCarriesNoFaceRestriction();
        ActivatableMinionIsAwake();
        Console.WriteLine("PASS summon sickness: own-turn and opponent-turn summons are exhausted;"
            + " charge wakes at once; a rush minion summoned on the opponent's turn carries no AttackableByRush into its controller's turn;"
            + " an ACTIVATABLE_MINION (N'Zoth, Dream's End) is never summoning-sick");
    }

    // ACTIVATABLE_MINION（恩佐斯，梦境之末）：同一只「肮脏的老鼠」拽出来的两张卡，实机里这只即醒、恐龙统领
    // 失调（两个重演库记录的对照，Actions/ActivatableRules 的注释）。
    private static void ActivatableMinionIsAwake()
    {
        var game = MechanicProof.NewGame();
        var minion = LeagueCardsProof.Summon(game.Player2, "BE_017");
        Check(game.CurrentPlayer == game.Player1, "the summon happens on p1's turn");
        Check(!minion.IsExhausted, "a minion with the ACTIVATABLE keyword summoned on the opponent's turn is awake");
    }

    private static void OwnTurnSummonIsSick()
    {
        var game = MechanicProof.NewGame();
        var minion = LeagueCardsProof.Summon(game, "CS2_120");
        Check(game.CurrentPlayer == game.Player1, "the game starts on p1's turn");
        Check(minion.IsExhausted, "a minion summoned on its controller's own turn is exhausted");
    }

    private static void OpponentTurnSummonIsSick()
    {
        var game = MechanicProof.NewGame();
        // 轮到 p1 的回合，随从被召唤到 p2 的盘面（食物大战派主菜、肮脏的老鼠拽牌这一类）：失调。
        var minion = LeagueCardsProof.Summon(game.Player2, "CS2_120");
        Check(game.CurrentPlayer == game.Player1, "the summon happens on p1's turn");
        Check(minion.IsExhausted, "a minion summoned onto the opponent's board during my turn is exhausted");
        // p2 的回合开始时醒来。
        game.Process(EndTurnTask.Any(game.Player1));
        game.Process(EndTurnTask.Any(game.Player2));
        Check(game.CurrentPlayer == game.Player1, "back to p1's turn after one full round");
        Check(!minion.IsExhausted, "the minion wakes at its controller's next turn start");
    }

    private static void OpponentTurnChargeSummonIsAwake()
    {
        var game = MechanicProof.NewGame();
        var minion = LeagueCardsProof.Summon(game.Player2, "CS2_131");   // 暴风城骑士 CS2_131，冲锋
        Check(game.CurrentPlayer == game.Player1, "the summon happens on p1's turn");
        Check(!minion.IsExhausted, "a charge minion summoned on the opponent's turn is never summoning-sick");
    }

    private static void OpponentTurnRushSummonCarriesNoFaceRestriction()
    {
        var game = MechanicProof.NewGame();
        var minion = LeagueCardsProof.Summon(game.Player2, "REV_015");   // 假面狂欢者 REV_015，突进（联赛已注册）
        Check(game.CurrentPlayer == game.Player1, "the summon happens on p1's turn");
        Check(minion.IsExhausted, "a rush minion summoned on the opponent's turn is exhausted like any other");
        Check(!minion.AttackableByRush && !game.RushMinions.Contains(minion.Id),
            "the rush restriction is not armed on the opponent's turn (it would leak into the controller's own turn)");
        game.Process(EndTurnTask.Any(game.Player1));
        game.Process(EndTurnTask.Any(game.Player2));
        Check(game.CurrentPlayer == game.Player1, "back to p1's turn after one full round");
        Check(!minion.IsExhausted && !minion.AttackableByRush,
            "the rush minion wakes into a fully attackable state on its controller's turn");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("summon-sickness: " + message);
    }
}
