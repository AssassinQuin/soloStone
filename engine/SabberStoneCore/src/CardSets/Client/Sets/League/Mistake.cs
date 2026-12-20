using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 错误产物（NX2_050）：「本随从拥有全部随从类型。」
    /// 定义里的主种族就是 ALL（race=26）：Card.IsRace 对 ALL 原生放行（Races.Contains(ALL)），
    /// 种族相关的效果不用额外行为。没有别的行为：标上已实现，进联赛随机池。
    /// </summary>
    internal static class Mistake
    {
        internal const int DbfId = 87317;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 186ad2e7a6d4）。
        [LeagueCard("NX2_050", 87317, Version = "186ad2e7a6d4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
