using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// CS3_002t（dbf 63157）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 7e45f830fbab）。
    /// </summary>
    internal static class LeagueCard_CS3_002t
    {
        [LeagueCard("CS3_002t", 63157, Version = "7e45f830fbab")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
