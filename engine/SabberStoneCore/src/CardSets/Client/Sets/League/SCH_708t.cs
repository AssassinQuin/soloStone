using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 鬼灵惯偷（SCH_708t，dbf 59915）：2 费 3/1 潜行，少年惯偷的亡语衍生物，没有行为。
    /// </summary>
    internal static class SneakyDelinquentGhost
    {
        [LeagueCard("SCH_708t", 59915, Version = "7d1691d3330e")]
        internal static void Configure(Card card) => card.Implemented = true;
    }
}
