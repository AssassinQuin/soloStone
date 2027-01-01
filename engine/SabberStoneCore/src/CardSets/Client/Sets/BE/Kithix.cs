using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Kithix
    {
        internal static OfflinePoolFilter Filter() => OfflinePoolFilter.Random(type: CardType.MINION, rarity: Rarity.LEGENDARY);
        [OfflinePool("BE_090", 129824)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("sinister-legendary-minions", Filter(), new[] { "WARLOCK" }, destination: PoolDestination.Summon) };
        private static bool Ready(IPlayable card) => ObjectiveRules.CompletedRituals(card.Controller) > 0;
    }
}
