using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class ChronologicalAura
    {
        [LeagueCard("TIME_700", 120644, StandardModule = true)]
        internal static void Configure(Card card) => AuraSpellRules.Declare(card, effect: new SummonTask("TIME_700t"));
        [LeagueCard("TIME_700t", 122736, StandardModule = true)]
        internal static void ConfigureDrake(Card card) => card.Implemented = true;
    }
}
