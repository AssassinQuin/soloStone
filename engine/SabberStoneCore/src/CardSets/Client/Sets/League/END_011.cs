using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class AccelerationAura
    {
        [LeagueCard("END_011", 121150, StandardModule = true, Version = "3e92cd2f5a9d")]
        internal static void Configure(Card card) => AuraSpellRules.Declare(card,
            clock: AuraSpellClock.OwnerStart, effect: new TempManaTask(1));
    }
}
