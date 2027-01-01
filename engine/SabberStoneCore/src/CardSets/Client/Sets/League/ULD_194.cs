// 废土巨蝎（ULD_194）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class WastelandScorpid
    {
        [LeagueCard("ULD_194", 54273, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（POISONOUS）在定义标签里，本体只点亮 Implemented。
        }
    }
}
