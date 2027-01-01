using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SludgeBelcher
    {

        // 腐臭软泥（WON_128t）：1 费 1/2，嘲讽在定义里，没有行为。
        [LeagueCard("WON_128t", 102716, Version = "5f270b022fbd")]
        internal static void ConfigurePutridSlime(Card card)
        {
            card.Implemented = true;
        }
    }
}
