using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class RuniTemporalGuardian
    {
        [LeagueCard("TIME_EVENT_998e1", 123414, StandardModule = true)]
        internal static void Schedule(Card card)
 { card.Implemented = true; card.Power = new Power(); }
    }
}
