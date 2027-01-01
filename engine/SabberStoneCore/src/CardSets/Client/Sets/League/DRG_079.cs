// 辟法巨龙（DRG_079）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class EvasiveWyrm
    {
        [LeagueCard("DRG_079", 55429, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（RUSH, DIVINE_SHIELD, CANT_BE_TARGETED_BY_SPELLS, CANT_BE_TARGETED_BY_HERO_POWERS）在定义标签里，本体只点亮 Implemented。
        }
    }
}
