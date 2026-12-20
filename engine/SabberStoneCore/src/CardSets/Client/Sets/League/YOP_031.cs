using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// YOP_031（dbf 61969）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 b7d7c07e4f33）。
    /// </summary>
    internal static class LeagueCard_YOP_031
    {
        [LeagueCard("YOP_031", 61969, Version = "b7d7c07e4f33")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
