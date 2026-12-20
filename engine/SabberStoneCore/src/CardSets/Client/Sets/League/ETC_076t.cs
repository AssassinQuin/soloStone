using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// ETC_076t（dbf 90593）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 049f7bbd4305）。
    /// </summary>
    internal static class LeagueCard_ETC_076t
    {
        [LeagueCard("ETC_076t", 90593, Version = "049f7bbd4305")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
