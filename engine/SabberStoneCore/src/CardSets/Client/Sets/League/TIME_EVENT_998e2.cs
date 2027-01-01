using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class RuniTemporalGuardian
    {
        [LeagueCard("TIME_EVENT_998e2", 123415, StandardModule = true)]
        internal static void Buff(Card card)
 { card.Implemented = true; card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(5)) }; }
    }
}
