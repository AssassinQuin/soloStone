// 活化纪念碑（ULD_193）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class LivingMonument
    {
        [LeagueCard("ULD_193", 54272, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（TAUNT）在定义标签里，本体只点亮 Implemented。
        }
    }
}
