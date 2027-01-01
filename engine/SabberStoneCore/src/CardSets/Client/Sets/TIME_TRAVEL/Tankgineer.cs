using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class Tankgineer
    {
        // deathrattle-copy/paladin-tankgineer-summon-identity: owner-approved identity assumption.
        [LeagueCard("TIME_017", 119965, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new SummonTask("GVG_079", SummonSide.DEATHRATTLE) };
        }
    }
}
