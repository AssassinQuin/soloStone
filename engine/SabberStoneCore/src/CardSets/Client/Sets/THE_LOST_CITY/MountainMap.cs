using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MountainMap
    {
        internal static OfflinePoolFilter Pool() => OfflinePoolFilter.Discover(type: CardType.MINION);
        private static Card[] Offers(Game g, Controller c, IEntity source, TaskStack stack)
        {
            var used = g.HistoryFacts.Query.Plays().Where(p => p.ControllerId == c.Id && p.CardType == CardType.MINION)
                .SelectMany(p => p.Races).ToHashSet();
            if (used.Contains(Race.ALL)) return Array.Empty<Card>();
            var remaining = SpiritOfTheMountain.Types.Where(r => !used.Contains(r)).ToArray();
            var candidates = OfflineCardPools.Candidates(g, c.HeroClass, Pool(), source.Card.AssetId, sourceClassMask: OfflineCardPools.PrintedClassMask(source.Card))
                .Where(card => remaining.Any(card.IsRace)).ToList();
            return DiscoverRealRules.Take(candidates, 3, g).ToArray();
        }
    }
}
namespace SabberStoneCore.CardSets.Client
{
    internal static class B16MountainPool
    {
        [OfflinePool("TLC_464", 118225)]
        internal static PoolRequirement[] Declare() => new[] { new PoolRequirement("minion", Sets.MountainMap.Pool(), new[] { "SHAMAN" }) };
    }
}
