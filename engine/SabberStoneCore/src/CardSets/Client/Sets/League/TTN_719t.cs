using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// TTN_719t（dbf 97630）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 9d8c9c5bfdf6）。
    /// </summary>
    internal static class LeagueCard_TTN_719t
    {
        [LeagueCard("TTN_719t", 97630, Version = "9d8c9c5bfdf6")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
