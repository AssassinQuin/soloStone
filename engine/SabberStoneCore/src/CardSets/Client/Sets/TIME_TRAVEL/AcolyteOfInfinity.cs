using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class AcolyteOfInfinity
    {
        [LeagueCard("END_018", 121162, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g,c,s,t,stack) => InfinityRules.MarkCost((IPlayable)s)),
                DeathrattleTask = new CustomTask((g,c,s,t,stack) => InfinityRules.RestoreCost(s))
            };
        }
        [LeagueCard("END_018e", 121163, StandardModule = true)]
 internal static void Mark(Card card) { card.Implemented = true; card.Power = new Power(); }
        [LeagueCard("END_018e2", 121164, StandardModule = true)]
 internal static void Restored(Card card) { card.Implemented = true; card.Power = new Power(); }
    }
}
