using System;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class PluckyPodling
    {
        internal const int DbfId = 115295;
        internal static OfflinePoolFilter Filter() => OfflinePoolFilter.Random(type: CardType.MINION);
        internal static PoolRequirement[] DeclarePools() => new[] { new PoolRequirement("podling-destination", Filter(),
            new[] { "SHAMAN" }, PoolCostBinding.StackNumber, 2, allowThinExactCost: true, destination: PoolDestination.Transform) };
    }
}

namespace SabberStoneCore.CardSets.Client
{
    internal static class B17PluckyPodlingPools
    {
        [OfflinePool("EDR_529", 115295)]
        internal static PoolRequirement[] DeclarePools() => Sets.PluckyPodling.DeclarePools();
    }
}
