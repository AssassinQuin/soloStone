// 先祖守护者（ULD_207）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class AncestralGuardian
    {
        [LeagueCard("ULD_207", 53408, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（LIFESTEAL, REBORN）在定义标签里，本体只点亮 Implemented。
        }
    }
}
