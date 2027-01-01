using SabberStoneCore.Identity;
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class BeastSpeakerTaka
    {
        internal const int DbfId = 118653;
        internal static OfflinePoolFilter Filter() => OfflinePoolFilter.Random(type: CardType.MINION, race: Race.BEAST, rarity: Rarity.LEGENDARY);
        [OfflinePool("DINO_430", DbfId)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("legendary-beast", Filter(), new[] { "NEUTRAL" }, destination: PoolDestination.Summon) };
    }
}
