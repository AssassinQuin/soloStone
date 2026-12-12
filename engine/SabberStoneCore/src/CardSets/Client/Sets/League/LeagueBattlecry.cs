using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 「重演一次战吼」的共用办法（艳丽的金刚鹦鹉、伯尔纳·锤喙）：照上游 Shudderwock（GIL_820）
    /// 的写法，从卡牌定义造一个新实体、随机取一个合法目标，走它自己的 POWER 任务；
    /// 结算挂起的选择按引擎随机自动答（贪心/随机对局里没有玩家可问）。
    /// </summary>
    internal static class LeagueBattlecry
    {
        internal static void Replay(Game game, Controller controller, Card card, IPlayable actor)
        {
            var entity = (Playable)Entity.FromCard(controller, card);
            ICharacter target = entity.GetRandomValidTarget();
            if (card.MustHaveTargetToPlay && target == null) return;

            game.TaskQueue.StartEvent();
            entity.ActivateTask(PowerActivation.POWER, target, 0, actor);
            game.ProcessTasks();
            game.TaskQueue.EndEvent();
            game.DeathProcessingAndAuraUpdate();

            while (controller.Choice != null)
            {
                game.TaskQueue.StartEvent();
                Generic.ChoicePick.Invoke(controller, game, controller.Choice.Choices.Choose(game.Random));
                game.ProcessTasks();
                game.TaskQueue.EndEvent();
                game.DeathProcessingAndAuraUpdate();
            }
        }
    }
}
