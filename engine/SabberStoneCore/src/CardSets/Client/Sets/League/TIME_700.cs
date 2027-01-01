using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ChronologicalAura
    {
        [LeagueCard("TIME_700", 120644, StandardModule = true)]
        internal static void Configure(Card card) => AuraSpellRules.Declare(card, effect: new SummonTask("TIME_700t"));
    }
}
