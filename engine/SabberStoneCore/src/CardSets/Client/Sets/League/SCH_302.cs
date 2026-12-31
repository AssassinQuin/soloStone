// 流光之赐先给目标圣盾，再为施法者召唤一个 1/1 复制。
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class GiftOfLuminance
    {
        internal const int DbfId = 58791;

        [LeagueCard("SCH_302", 58791, Version = "ce9b2f201fc7")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    ComplexTask.DivineShield(EntityType.TARGET),
                    // 友方复制落在目标右侧。NUMBER 接受一基位置，敌方目标在本方没有相邻格，传 0 追加到场尾。
                    new CustomTask((g, c, s, t, stack) =>
                        stack.Number = t is Minion m && m.Zone == c.BoardZone ? m.ZonePosition + 2 : 0),
                    new SummonCopyTask(EntityType.TARGET, addToStack: true, side: SummonSide.NUMBER),
                    new ApplyEffectTask(EntityType.STACK, Effects.SetAttack(1), Effects.SetMaxHealth(1)))
            };
        }
    }
}
