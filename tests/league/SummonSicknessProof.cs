using System;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 召唤失调：随从进场即失调，不管召唤发生在谁的回合（零售规则：本轮不能攻击，它的主人下回合开始时醒来）。
// 2026-12-19 的重演库诊断：BoardZone.Add 只给「当前玩家的召唤」失调，对手回合被召唤到对方盘面的随从
// （食物大战 VAC_533 派到对面的主菜、肮脏的老鼠 CORE_CFM_790 拽出来的恐龙统领）引擎里一直是醒着的，
// 实机日志里它们是失调的。修法：Add 的当前玩家分支加 else 支，对手回合的召唤同样失调；冲锋照旧进场
// 即醒；突进不落失调（2026-12-20 的重演库 game-2026_12_19_15_50_05-20 第 21 步：p2 的回合里老鼠拽出
// 来的假面狂欢者 REV_015 在回合结束的盘面上是醒着的，p1 下一回合直接攻击了那只老鼠），也不记
// AttackableByRush（它的主人下回合可以正常攻击）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SummonSicknessProof
{
    [GroupProof("summon-sickness")]
    internal static void Run()
    {
        OwnTurnSummonIsSick();
        OpponentTurnSummonIsSick();
        OpponentTurnChargeSummonIsAwake();
        OpponentTurnRushSummonIsAwakeAndCarriesNoFaceRestriction();
        ActivatableMinionIsAwake();
        Console.WriteLine("PASS summon sickness: own-turn and opponent-turn summons are exhausted;"
            + " charge wakes at once; a rush minion summoned on the opponent's turn is awake (game-2026_12_19_15_50_05-20 step 21)"
            + " and carries no AttackableByRush into its controller's turn;"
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

    // 对手回合被拽进场的突进随从：进场即醒（game-2026_12_19_15_50_05-20 第 21 步的盘面：p2 的第 9 回合里
    // 肮脏的老鼠 CORE_CFM_790 把 p1 手牌里的假面狂欢者 REV_015 拽进场，回合结束的实机状态 EXHAUSTED=0），
    // 主人的下回合直接攻击了拽它进场的那只老鼠（实机第 23 步）；不记 AttackableByRush，「只许打随从」
    // 不会被带进主人的回合。
    private static void OpponentTurnRushSummonIsAwakeAndCarriesNoFaceRestriction()
    {
        var game = MechanicProof.NewGame();
        var minion = LeagueCardsProof.Summon(game.Player2, "REV_015");   // 假面狂欢者 REV_015，突进（联赛已注册）
        Check(game.CurrentPlayer == game.Player1, "the summon happens on p1's turn");
        Check(!minion.IsExhausted, "a rush minion summoned on the opponent's turn is awake (retail: no summoning sickness for Rush)");
        Check(!minion.AttackableByRush && !game.RushMinions.Contains(minion.Id),
            "the rush restriction is not armed on the opponent's turn (it would leak into the controller's own turn)");
        game.Process(EndTurnTask.Any(game.Player1));
        Check(game.CurrentPlayer == game.Player2, "the controller's own turn begins");
        Check(!minion.IsExhausted && !minion.AttackableByRush,
            "the rush minion is fully attackable on its controller's turn without a wake-up pass");
        // 实机第 23 步的形状：醒着的突进随从攻击了一只敌方随从（老鼠）。给对面一只随从再走一遍攻击提交，
        // 断言引擎接受这只突进随从的攻击（它在被拽进场的下一回合就能打）。
        var rat = LeagueCardsProof.Summon(game.Player1, "CORE_CFM_790");
        var task = game.Player2.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Target?.Id == rat.Id && t.Source?.Id == minion.Id);
        Check(task != null, "the attack against the pulling minion is offered");
        Check(game.Process(task), "the rush minion summoned on the opponent's turn attacks on its controller's turn");
        Check(minion.IsExhausted, "the attack itself exhausts the minion (retail step 24)");
        game.Process(EndTurnTask.Any(game.Player2));
        game.Process(EndTurnTask.Any(game.Player1));
        Check(game.CurrentPlayer == game.Player2, "back to p2's turn after one full round");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("summon-sickness: " + message);
    }
}
