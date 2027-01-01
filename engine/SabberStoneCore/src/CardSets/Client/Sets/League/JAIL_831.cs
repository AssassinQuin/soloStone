using SabberStoneCore.Identity;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class KingOfTheUnderbelly
    {
        [LeagueCard("JAIL_831", 125998, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（构筑时选走私 Beast 的特殊卡不生成）。
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/JAIL_831/v1",
                new DiscoverThenContinueTask((g,c,s,k) => DeckbuildingRules.Remaining(c, DeckbuildingRules.Underbelly)
                    .Select(p => p.Card).Distinct(CardIdentity.Comparer).ToArray()),
                new CustomTask((g,c,s,t,k) => DeckbuildingRules.Receive(c, k.Playables.FirstOrDefault()))) };
        }
    }
}
