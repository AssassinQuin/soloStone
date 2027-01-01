using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MerchSeller
    {
        [LeagueCard("CORE_ETC_111", DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { Trigger=new Trigger(TriggerType.TURN_END) {
                SingleTask=new CustomTask((g,c,s,t,stack)=>{
                    if(c.Opponent.DeckZone.IsFull) return;
                    var pick=OfflineCardPools.Pick(g,Pool(),c.HeroClass,DbfId, PoolDestination.Deck);
                    if(pick!=null) c.Opponent.DeckZone.AddGenerated(pick,s);
                }) } };
        }
    }
}
