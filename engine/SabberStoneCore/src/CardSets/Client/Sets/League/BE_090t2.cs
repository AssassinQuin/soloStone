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
        [LeagueCard("BE_090t2", 130670, StandardModule = true)]
        internal static void Subjugation(Card card) => ObjectiveRules.Declare(card, 2, new CustomTask((g,c,s,t,stack) => {
            var pool = OfflineCardPools.Candidates(g,c.HeroClass,Filter(),129824, PoolDestination.Summon);
            if (pool.Count == 0) return;
            var selected = Enumerable.Range(0,3).Select(_ => pool[g.Random.Next(pool.Count)]).ToArray();
            foreach (var chosen in selected) {
                new SummonTask(chosen.Id).Process(g,c,s,t,stack);
                g.DeathProcessingAndAuraUpdate();
            }
            foreach (var chosen in selected) {
                var copy = Generic.DrawCard(c, chosen);
                if (copy?.Zone == c.HandZone) Generic.AddEnchantmentBlock(g,Cards.FromId("BE_090e2"),(IPlayable)s,copy);
            }
        }));
    }
}
