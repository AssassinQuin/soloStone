using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 厚重板甲（SW_094，dbf 65656）：3 费战士普通法术，「可交易。获得8点护甲值。」
    /// 可交易来自定义标签 TRADEABLE（引擎的 TradeCardTask 认它）；效果是 ArmorTask(8)。
    /// </summary>
    internal static class HeavyPlate
    {
        internal const int DbfId = 65656;

        [LeagueCard("SW_094", DbfId, Version = "4f915b504558")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new ArmorTask(8) };
        }
    }
}
