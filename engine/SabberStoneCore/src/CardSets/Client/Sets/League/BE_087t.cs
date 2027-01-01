using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DarkestDepths
    {

        [LeagueCard("BE_087t", 130665, StandardModule = true)]
        internal static void ConfigureGuard(Card card)
        {
 card.Implemented = true;
            card.Power = new Power();
        }
    }
}
