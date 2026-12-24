using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 「重演一次战吼」的共用办法（艳丽的金刚鹦鹉、伯尔纳·锤喙）：照上游的沙德沃克（GIL_820）
    /// 的写法，从卡牌定义造一个新实体、随机取一个合法目标，走它自己的 POWER 任务；
    /// 结算挂起的选择按引擎随机自动答（贪心/随机对局里没有玩家可问）。
    /// </summary>
    internal static class LeagueBattlecry
    {
        /// <summary>重演链深度计数（控制器私有标签，接联赛私有标签段）。</summary>
        private const GameTag ReplayDepth = (GameTag)32324;
        private const int ReplayDepthCap = 6;

        internal static void Replay(Game game, Controller controller, Card card, IPlayable actor)
        {
            // 重演链保险丝：「从历史选重演对象」的战吼（金刚鹦鹉）与沙德沃克互相选中时成环
            // （沙德沃克重演金刚鹦鹉，金刚鹦鹉的「上一个战吼」又指向沙德沃克），深度封顶在链上直接断开；
            // 正常链不超过两层。上游沙德沃克每次激活都重扫整段出牌历史（只排除自己的 AssetId），
            // 是环的外侧半边；彻底的快照语义修正排队在后。
            int depth = controller[ReplayDepth];
            if (depth >= ReplayDepthCap) return;
            controller[ReplayDepth] = depth + 1;
            try
            {
                var entity = (Playable)Entity.FromCard(controller, card);
                ICharacter target = entity.GetRandomValidTarget();
                if (card.MustHaveTargetToPlay && target == null) return;

                game.TaskQueue.StartEvent();
                entity.ActivateTask(PowerActivation.POWER, target, 0, actor);
                game.ProcessTasks();
                game.TaskQueue.EndEvent();
                game.DeathProcessingAndAuraUpdate();

                // 选择链封顶：挂起选择的自动应答如果一直派生新选择（发现链回灌）就永远不出这个 while——
                // 重演深度保险丝只断「重演对象」的环，断不了选择链的环。合法链最多三四次应答，64 已是宽限。
                int picks = 0;
                while (controller.Choice != null)
                {
                    if (++picks > 64)
                        throw new InvalidOperationException(
                            $"Replay: the pending-choice chain did not settle after {picks - 1} picks.");
                    game.TaskQueue.StartEvent();
                    Generic.ChoicePick.Invoke(controller, game, controller.Choice.Choices.Choose(game.Random));
                    game.ProcessTasks();
                    game.TaskQueue.EndEvent();
                    game.DeathProcessingAndAuraUpdate();
                }
            }
            finally
            {
                controller[ReplayDepth] = depth;
            }
        }
    }
}
