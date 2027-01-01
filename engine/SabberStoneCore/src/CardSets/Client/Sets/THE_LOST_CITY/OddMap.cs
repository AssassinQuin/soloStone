using SabberStoneCore.Conditions;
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
    internal static partial class OddMap
    {
        internal const int DbfId = 117596;
        private static OfflinePoolFilter Filter() => new OfflinePoolFilter(classMode: PoolClassMode.ControllerAndNeutral,
            type: CardType.MINION, race: Race.BEAST, attackParity: 1, discoverFallback: true);
        internal static PoolRequirement[] DeclarePools() => new[] { new PoolRequirement("odd-attack-beast", Filter(), new[] { "HUNTER" }) };
    }
}
