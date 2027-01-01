using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DisguisedExecutioner
    {
        [LeagueCard("JAIL_461a", 130026, StandardModule = true)]
        internal static void Side(Card card)
 { card.Implemented = true; card.Power = new Power(); }
    }
}
