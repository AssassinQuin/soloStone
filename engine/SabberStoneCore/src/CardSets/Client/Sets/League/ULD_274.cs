// 废土刺客（ULD_274）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class WastelandAssassin
    {
        [LeagueCard("ULD_274", 54000, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（STEALTH, REBORN）在定义标签里，本体只点亮 Implemented。
        }
    }
}
