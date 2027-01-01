using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DisguisedWatchman
    {
        [LeagueCard("JAIL_455b", 130025, StandardModule = true)]
        private static void Register_JAIL_455b(Card card) => Side(card);
    }
}
