using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class AcolyteOfInfinity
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
    }
}
