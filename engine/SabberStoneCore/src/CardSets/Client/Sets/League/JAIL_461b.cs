using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DisguisedExecutioner
    {
        [LeagueCard("JAIL_461b", 130027, StandardModule = true)]
        private static void Register_JAIL_461b(Card card) => Side(card);
    }
}
