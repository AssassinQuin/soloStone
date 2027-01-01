using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class KaldoreiCultivator
    {
        internal const int DbfId=121460;
        internal static OfflinePoolFilter Pool() => OfflinePoolFilter.Discover(type:CardType.MINION,race:Race.BEAST);
    }
}

namespace SabberStoneCore.CardSets.Client
{
    internal static class KaldoreiCultivatorPools
    {
        [OfflinePool("TIME_730", Sets.KaldoreiCultivator.DbfId)]
        internal static PoolRequirement[] Declare() => new[] {
            new PoolRequirement("cultivator-beast", Sets.KaldoreiCultivator.Pool(), new[] { "DRUID" }, destination: PoolDestination.Deck) };
    }
}
