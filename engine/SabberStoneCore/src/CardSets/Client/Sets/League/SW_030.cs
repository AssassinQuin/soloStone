// 货物保镖（SW_030）：3 费 2/4 战士随从，你的回合结束得 3 点护甲值。
using SabberStoneCore.Enchants;
// 挂钩点：Power.Trigger 的回合结束触发（TriggerType.TURN_END，默认只在施法者的回合结束响），加甲走 ArmorTask。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 货物保镖（SW_030，dbf 64278）：3 费 2/4 战士稀有随从，「在你的回合结束时，获得3点护甲值。」。
    /// 规则出处：wiki 缓存（private/wiki-cache/SW_030.txt）只有 infobox——Troll、Gain Armor、
    /// 「Triggered effect - at the end of your turn」；页面无 Rulings，按卡面文本实现：
    /// 在场上的每个自己的回合结束 +3 甲，离场即停，对手的回合结束不响。
    /// </summary>
    internal static class CargoGuard
    {
        [LeagueCard("SW_030", 64278, Version = "8b8fa43b1180")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new ArmorTask(3) }
            };
        }
    }
}
