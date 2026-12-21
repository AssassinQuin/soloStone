using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 银牙（WW_808e，dbf 101940）：银蛇的附魔，「在本回合中免疫。」卡表带 TAG_ONE_TURN_EFFECT；
    /// 写法同 WW_815e，再挂一个回合结束触发兜底，保证回合结束撤掉。
    /// </summary>
    internal static class SilverSerpentEnchant
    {
        [LeagueCard("WW_808e", 101940, Version = "46ebca9a926c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
            card.Power = new Power {
                Enchant = new Enchant(Effects.Immune),
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = RemoveEnchantmentTask.Task }
            };
        }
    }
}
