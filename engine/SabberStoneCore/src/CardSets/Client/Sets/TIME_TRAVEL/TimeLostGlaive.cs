using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TimeLostGlaive
    {
        [LeagueCard("TIME_444",120993, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { DeathrattleTask=new CustomTask((g,c,s,t,stack)=> {
                var picked=TimeTravelPastPools.Pick(g,c,s,"TIME_444","demon");
                if(picked!=null) new EffectContext(g,c.Id,s.Id,stack:stack).AddToHand(picked.Id);
            }) };
        }
    }
}
