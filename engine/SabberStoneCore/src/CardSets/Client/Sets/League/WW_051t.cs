using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// WW_051t（dbf 101431）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 ada87994a430）。
    /// </summary>
    internal static class LeagueCard_WW_051t
    {
        [LeagueCard("WW_051t", 101431, Version = "ada87994a430")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
