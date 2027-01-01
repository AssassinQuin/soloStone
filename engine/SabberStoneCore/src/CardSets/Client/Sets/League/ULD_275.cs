// 白骨怨灵（ULD_275）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class BoneWraith
    {
        [LeagueCard("ULD_275", 54002, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（TAUNT, REBORN）在定义标签里，本体只点亮 Implemented。
        }
    }
}
