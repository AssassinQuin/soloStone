using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BogBeast
    {

        // 泥浆（REV_012t）：3 费 2/4，嘲讽在定义里，没有行为。
        [LeagueCard("REV_012t", 79558, Version = "5778d29d2eff")]
        internal static void ConfigureMuckmare(Card card)
        {
            card.Implemented = true;
        }
    }
}
