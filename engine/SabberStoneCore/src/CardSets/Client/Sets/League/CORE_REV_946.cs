using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Steamcleaner
    {
        [LeagueCard("CORE_REV_946", 118163, StandardModule = true)]
        private static void Register_CORE_REV_946(Card card) => Configure(card);
    }
}
