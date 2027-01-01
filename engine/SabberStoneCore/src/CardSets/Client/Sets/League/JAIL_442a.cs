using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DisguisedDoctor
    {
        [LeagueCard("JAIL_442a", 126336, StandardModule = true)]
        internal static void Side(Card card)
 { card.Implemented = true; card.Power = new Power(); }
    }
}
