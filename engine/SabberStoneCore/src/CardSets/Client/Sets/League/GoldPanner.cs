using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 淘金客（WW_391）：「在你的回合结束时，抽一张牌。」回合结束触发（只认自己的回合）抽一张。
    /// </summary>
    internal static class GoldPanner
    {
        internal const int DbfId = 101966;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_END) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new DrawTask(1)
                }
            };
        }
    }
}
