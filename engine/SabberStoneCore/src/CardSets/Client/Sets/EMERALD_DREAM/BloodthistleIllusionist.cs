using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class BloodthistleIllusionist
    {
        [LeagueCard("EDR_780", 115174, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => NativeTailRules.CopyIllusion((SabberStoneCore.Model.Entities.IPlayable)s)) };
        }
        [LeagueCard("EDR_780e1", 117301, StandardModule = true)]
        internal static void Ambiguous(Card card)
        {
 card.Implemented = true;
            card.Power = new Power();
        }
    }
}
