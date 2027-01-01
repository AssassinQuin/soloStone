using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class BlessingOfTheDragon
    {
        internal static OfflinePoolFilter Pool() => OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DRAGON);
        [OfflinePool("EDR_445pt3", 114070)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("portal-exact-cost-dragon", Pool(), new[] { "PALADIN" }, PoolCostBinding.StackNumber, ordinaryCost: 1, destination: PoolDestination.Summon)
        };
    }
}
