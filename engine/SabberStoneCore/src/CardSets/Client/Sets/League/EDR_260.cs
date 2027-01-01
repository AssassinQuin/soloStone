using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class IllusoryGreenwing
    {
        [LeagueCard("EDR_260", 114884, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { DeathrattleTask=new CustomTask((g,c,s,t,stack)=>{
                for(int i=0;i<2;i++) c.DeckZone.AddGenerated(Cards.FromId("EDR_260t"),s,shuffle:true);
            }) };
        }
    }
}
