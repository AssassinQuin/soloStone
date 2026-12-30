// 坠落的伊利达雷是惊险悬崖与降落伞共同召唤的海盗，冲锋由卡表提供。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class FallingIllidari
    {
        /// <summary>标识两种召唤效果共用的海盗。</summary>
        internal const string Id = "VAC_926t";

        /// <summary>登记由卡表提供身材、种族和冲锋的坠落的伊利达雷。</summary>
        [LeagueCard("VAC_926t", 107830, Version = "27d8e299e3d4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
