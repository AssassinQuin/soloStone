using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enums;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class FollowTheEvidence
    {

        [LeagueCard("CAP_402e", 127052, StandardModule = true)]
        internal static void ConfigureGrant(Card card) => FollowRules.ConfigureGrant(card,
            StateTaskList.Chain(FollowRules.Consume, Payload()));
    }
}
