using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class WelcomeHome
    {
        internal static OfflinePoolFilter Pool() => OfflinePoolFilter.Random(CardType.MINION, 3, 3);
    }
}
namespace SabberStoneCore.CardSets.Client
{
    internal static class WelcomeHomePools
    {
        [OfflinePool("TIME_EVENT_997", 123416)]
        internal static PoolRequirement[] Declare() => new[] {
            new PoolRequirement("event-welcome-home-three", Sets.WelcomeHome.Pool(), new[] { "NEUTRAL" }, destination: PoolDestination.Summon)
        };
    }
}
