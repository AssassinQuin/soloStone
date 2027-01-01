// 月亮巨人守护者（ULD_721）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class ColossusoftheMoon
    {
        [LeagueCard("ULD_721", 54495, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（DIVINE_SHIELD, REBORN）在定义标签里，本体只点亮 Implemented。
        }
    }
}
