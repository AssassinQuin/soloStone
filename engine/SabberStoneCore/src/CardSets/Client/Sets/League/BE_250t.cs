using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DiscsOfNorgannon
    {
        [LeagueCard("BE_250t", 131172, StandardModule = true)]
        internal static void ConfigureOption(Card card)
        {
 card.Implemented = true;
        }
    }
}
