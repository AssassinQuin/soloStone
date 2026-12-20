using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// BT_922t（dbf 56592）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 4e4f982e9ab4）。
    /// </summary>
    internal static class LeagueCard_BT_922t
    {
        [LeagueCard("BT_922t", 56592, Version = "4e4f982e9ab4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
