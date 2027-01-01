using SabberStoneCore.Conditions;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client
{
    internal static class StormTheGatesPools
    {
        internal static OfflinePoolFilter Beasts(PoolScope scope) => new OfflinePoolFilter(scope,
            type: CardType.MINION, maxCost: 5, race: Race.BEAST, anyOf: new[] {
                new OfflinePoolFilter(scope, PoolClassMode.Exact, CardClass.HUNTER),
                new OfflinePoolFilter(scope, PoolClassMode.Exact, CardClass.NEUTRAL) });
        [OfflinePool("TLC_EVENT_400", 120648)]
        internal static PoolRequirement[] Declare() => new[] {
            new PoolRequirement("event-zombeast-standard", Beasts(PoolScope.Standard), new[] { "NEUTRAL" }),
            new PoolRequirement("event-zombeast-wild", Beasts(PoolScope.Wild), new[] { "NEUTRAL" })
        };
    }
}
