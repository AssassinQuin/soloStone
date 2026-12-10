using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.ULDUM
{
    /// <summary>
    /// 烈焰瘟疫（ULD_717，术士 1 费法术）：「摧毁你的所有随从。每摧毁一个，便随机摧毁一个敌方随从。」
    /// 己方随从走 DestroyTask 的完整死亡管线；「换多少个」在销毁前先数好存住，
    /// 然后用 ComplexTask.DestroyRandomTargets 一次随机销毁对面那么多（对面不够就全灭）。
    /// 己方空场：对面一个也不死。
    /// </summary>
    internal static class PlagueOfFlames
    {
        internal const int DbfId = 54429;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(Resolve) };
        }

        private static void Resolve(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            int own = controller.BoardZone.Count;
            if (own > 0)
                new DestroyTask(EntityType.MINIONS).Process(game, controller, source, null, new TaskStack());
            if (own > 0)
                ComplexTask.DestroyRandomTargets(own, EntityType.OP_MINIONS)
                    .Process(game, controller, source, null, new TaskStack());
            // 裸 CustomTask 被 TaskQueue 直调时 stack 为 null（Chain 包装的才有）；有才清，防下游空栈。
            if (stack != null) stack.Playables = Array.Empty<IPlayable>();
        }
    }
}
