using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 古尔丹之手（BT_300）：「当你打出或弃掉这张牌时，抽三张牌。」打出走 PowerTask，弃掉走弃牌触发（手牌区激活，来源是自己）。
    /// </summary>
    internal static class HandOfGuldan
    {
        internal const int DbfId = 56501;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new DrawTask(3),
                Trigger = new Trigger(TriggerType.DISCARD) {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new DrawTask(3)
                }
            };
        }
    }
}
