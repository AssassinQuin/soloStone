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
    internal static partial class CultivatingSprite
    {
        internal const int BulbDbfId = 123854;
        private static OfflinePoolFilter Filter() => OfflinePoolFilter.Random(type: CardType.SPELL);
        internal static PoolRequirement[] DeclarePools() => new[] { new PoolRequirement("bulb-exact-spells", Filter(), new[] { "NEUTRAL" },
            PoolCostBinding.StackNumber, 1, allowThinExactCost: true, destination: PoolDestination.Other) };
        private static int Tier(IPlayable bulb) => PayloadRules.Entries(bulb, BulbDbfId).SingleOrDefault()?[PayloadRules.Value] ?? 1;
    }
}
