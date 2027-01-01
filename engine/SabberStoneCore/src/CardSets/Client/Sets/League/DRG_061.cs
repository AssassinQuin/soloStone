// 旋翼机（DRG_061）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Gyrocopter
    {
        [LeagueCard("DRG_061", 55406, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（RUSH, WINDFURY）在定义标签里，本体只点亮 Implemented。
        }
    }
}
