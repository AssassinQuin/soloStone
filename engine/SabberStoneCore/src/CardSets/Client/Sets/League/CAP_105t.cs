using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// CAP_105t（dbf 127018）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 fe64858b6388）。
    /// </summary>
    internal static class LeagueCard_CAP_105t
    {
        [LeagueCard("CAP_105t", 127018, Version = "fe64858b6388")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
