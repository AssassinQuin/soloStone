using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class NellieTheGreatThresher
    {
        internal const int Crew = 74894;
        internal static OfflinePoolFilter Pirates() => OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.PIRATE);
        [OfflinePool("TSC_660", 74894)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("nellie-crew", Pirates(), new[] { "WARRIOR" }) };
        private static Card[] Offers(Game g, Controller c, IEntity s, TaskStack k)
        {
            if (!g.IdEntityDic.TryGetValue(k.Number, out var ship) || ship.Zone != c.BoardZone) return Array.Empty<Card>();
            var repeated = PayloadRules.Entries(ship, Crew).GroupBy(p => p.Card.Identity).Where(group => group.Count() >= 2).Select(group => group.Key).ToHashSet();
            var candidates = OfflineCardPools.Candidates(g,c.HeroClass,Pirates(),74894,sourceClassMask:OfflineCardPools.PrintedClassMask(s.Card)).Where(card => !repeated.Contains(card.Identity)).ToList();
            var offers = new List<Card>();
            while (candidates.Count > 0 && offers.Count < 3) {
                int index = g.Random.Next(candidates.Count); offers.Add(candidates[index]); candidates.RemoveAt(index);
            }
            return offers.ToArray();
        }
    }
}
