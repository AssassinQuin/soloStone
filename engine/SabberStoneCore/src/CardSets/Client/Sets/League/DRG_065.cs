// 角鹰兽（DRG_065）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Hippogryph
    {
        [LeagueCard("DRG_065", 55415, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（RUSH, TAUNT）在定义标签里，本体只点亮 Implemented。
        }
    }
}
