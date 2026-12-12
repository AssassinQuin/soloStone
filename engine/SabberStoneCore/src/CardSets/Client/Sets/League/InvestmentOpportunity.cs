using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 投资良机（SW_095）：「抽一张过载牌。」牌库里的第一张过载牌（LeagueDraw.First），
    /// 没有就什么都不抽。
    /// </summary>
    internal static class InvestmentOpportunity
    {
        internal const int DbfId = 66288;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                LeagueDraw.First(c, p => p.Card[GameTag.OVERLOAD] > 0)) };
        }
    }
}
