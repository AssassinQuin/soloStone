using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.CardSets.Client;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Ascendance
    {
        internal const int DbfId = 122963;
        private static OfflinePoolFilter Filter() => OfflinePoolFilter.Random(type: CardType.MINION);
        internal static PoolRequirement[] DeclarePools() => new[] { new PoolRequirement("evolve-minion", Filter(), new[] { "SHAMAN" },
            PoolCostBinding.StackNumber, 2, allowThinExactCost: true, destination: PoolDestination.Transform) };
    }
}
