using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 潦草的书记员（MAW_020）：「突袭。在本回合中你每使用过一张牌，本牌的法力值消耗便减少（1）点。」
    /// 减费是 AdaptiveCostEffect，读本家「本回合用过的牌数」（NumCardsPlayedThisTurn）。打出去时先付款后计数，
    /// 所以它自己不给自己打折。突袭来自卡牌数据。
    /// </summary>
    internal static class ScribblingStenographer
    {
        internal const int DbfId = 79612;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 cbca5048cfc1）。
        [LeagueCard("MAW_020", 79612, Version = "cbca5048cfc1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.NumCardsPlayedThisTurn) };
        }
    }
}
