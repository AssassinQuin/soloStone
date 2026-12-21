using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 鲨鱼饵（YOD_038t，dbf 56349）：4 费 4/2 突袭，天空上将库拉格的战吼衍生物，没有行为。
    /// </summary>
    internal static class Sharkbait
    {
        [LeagueCard("YOD_038t", 56349, Version = "8f024b7f07ec")]
        internal static void Configure(Card card) => card.Implemented = true;
    }
}
