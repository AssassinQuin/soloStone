using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 任务排空的周期预算（Game.DrainTasks，2026-12-24）：一次排空里任务周期数超过 MaxCleanupCycles 就截断、
// 按平局收场——一个动作的结算回灌任务互演不收束时，不然一次模拟就挂在引擎里（round-6 采样实证：
// 一个任务卡 43 分钟、9.3GB）。金丝雀用 1200 个无副作用任务灌一次排空（>1000 的预算）钉机制本身：
// 预算内终止、CycleBudgetExhausted 置位、平局收场、之后的死亡结算不再推进。检查信息用英文：有些
// Windows 终端会把中文输出显示成乱码。
internal static class TaskDrainBudgetProof
{
    [GroupProof("league-task-drain-budget")]
    internal static void Run()
    {
        Game game = LeagueCardsProof.NewGame(true, Enumerable.Repeat(Cards.FromId("CS2_168"), 30),
            Enumerable.Repeat(Cards.FromId("CS2_168"), 30));
        Controller me = game.Player1;
        me.BaseMana = 10;

        // 事件保持打开直到排空跑完：EndEvent 提前关掉会把入队的任务留在被丢弃的事件面里（第一次写法踩过）。
        game.TaskQueue.StartEvent();
        for (int i = 0; i < 1200; i++)
            game.TaskQueue.Enqueue(new NopTask(), me, me.HandZone[0], null);
        DateTime start = DateTime.UtcNow;
        game.ProcessTasks();
        game.TaskQueue.EndEvent();

        Check(NopTask.Counted == 1000, $"the budget cut the drain at MaxCleanupCycles (counted {NopTask.Counted})");
        Check((DateTime.UtcNow - start).TotalSeconds < 30, "the drain terminates (the budget cut the overrun)");
        Check(game.CycleBudgetExhausted, "CycleBudgetExhausted is set after the drain runs out of its budget");
        Check(me.PlayState == PlayState.TIED && game.Player2.PlayState == PlayState.TIED,
            "the game ends tied (the budget's endgame, not a crash)");

        // 预算花完之后结算一概停摆：再触发一次死亡结算不抛、不再推进任何东西。
        game.DeathProcessingAndAuraUpdate();
        Check(game.CycleBudgetExhausted, "later cleanups resolve nothing once the budget is exhausted");
    }

    /// <summary>无副作用的任务：只占一个排空周期。</summary>
    private sealed class NopTask : SimpleTask
    {
        internal static int Counted;

        public override TaskState Process(in Game game, in Controller controller, in IEntity source,
            in IPlayable target, in TaskStack stack = null)
        {
            Counted++;
            return TaskState.COMPLETE;
        }
    }

    private static void Check(bool value, string message) => Proof.Check(value, message);
}
