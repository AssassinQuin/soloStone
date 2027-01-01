using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class FollowTheGhosts
    {

        [LeagueCard("CAP_802t", 127063, StandardModule = true)]
        internal static void ConfigureGhost(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
