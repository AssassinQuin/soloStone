using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.DRG
{
    /// <summary>
    /// 暗天（DRG_204，术士 3 费法术）：「对随机随从造成 $1 点伤害。每有一张手牌，便重复一次。」
    /// 单次命中照复仇之怒的 ComplexTask.DamageRandomTargets（目标 ALLMINIONS：双方随从，英雄不吃），
    /// 法强走它的 spellDmg 参数、每次命中各算。重复次数是手牌张数（动态），EnqueueTask 只收定数，
    /// 所以用 CustomTask 循环；次数在结算开头定格（此牌打出时已离手，死的亡语抽牌不会追加次数）。
    /// </summary>
    internal static class DarkSkies
    {
        internal const int DbfId = 54891;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(RepeatPerCardInHand) };
        }

        private static void RepeatPerCardInHand(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            int repeats = controller.HandZone.Count;
            var hit = ComplexTask.DamageRandomTargets(1, EntityType.ALLMINIONS, 1, spellDmg: true);
            for (int i = 0; i < repeats; i++)
                hit.Process(game, controller, source, null, new TaskStack());
            // 裸 CustomTask 被 TaskQueue 直调时 stack 为 null（Chain 包装的才有）；有才清，防下游空栈。
            if (stack != null) stack.Playables = Array.Empty<IPlayable>();
        }
    }
}
