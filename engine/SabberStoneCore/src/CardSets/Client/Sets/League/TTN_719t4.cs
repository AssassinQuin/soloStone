using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// TTN_719t4（dbf 97634）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 1a2420ad6717）。
    /// </summary>
    internal static class LeagueCard_TTN_719t4
    {
        [LeagueCard("TTN_719t4", 97634, Version = "1a2420ad6717")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
