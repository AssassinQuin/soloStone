using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ChronologicalAura
    {
        [LeagueCard("TIME_700t", 122736, StandardModule = true)]
        internal static void ConfigureDrake(Card card) => card.Implemented = true;
    }
}
