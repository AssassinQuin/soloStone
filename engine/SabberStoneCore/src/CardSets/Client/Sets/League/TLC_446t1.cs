using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class EscapeTheUnderfel
    {

        [LeagueCard("TLC_446t1", 120968, StandardModule = true)]
        internal static void Rift(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
