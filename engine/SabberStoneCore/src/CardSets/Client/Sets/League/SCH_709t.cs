using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SmugSenior
    {

        // 鬼影学长（SCH_709t，dbf 59917）：6 费 5/7 嘲讽，数值和关键字都在定义里，没有行为。
        [LeagueCard("SCH_709t", 59917, Version = "a684edfac4f5")]
        internal static void ConfigureToken(Card card)
        {
            card.Implemented = true;
        }
    }
}
