using System;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ChaoticTendril
    {
        private const GameTag Progress=(GameTag)33903;
        internal static OfflinePoolFilter Pool => OfflinePoolFilter.Random(type:CardType.SPELL);
        private static int Display(IPlayable source) => Math.Min(10,1+source.Controller[Progress]);
    }
}

namespace SabberStoneCore.CardSets.Client
{
    internal static class ChaoticTendrilPools
    {
        [OfflinePool("YOG_514",101021)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("tendril-spell-tier",Sets.ChaoticTendril.Pool,new[] { "NEUTRAL" },
            PoolCostBinding.StackNumber,1,allowThinExactCost:true, destination: PoolDestination.Other) };
    }
}
