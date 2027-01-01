// 辟法灵龙（DRG_073）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class EvasiveFeywing
    {
        [LeagueCard("DRG_073", 55423, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（CANT_BE_TARGETED_BY_SPELLS, CANT_BE_TARGETED_BY_HERO_POWERS）在定义标签里，本体只点亮 Implemented。
        }
    }
}
