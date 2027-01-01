// 鱼人木乃伊（ULD_723）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Murmy
    {
        [LeagueCard("ULD_723", 54730, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（REBORN）在定义标签里，本体只点亮 Implemented。
        }
    }
}
