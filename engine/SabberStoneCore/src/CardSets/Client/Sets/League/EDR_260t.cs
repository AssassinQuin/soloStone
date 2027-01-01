using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class IllusoryGreenwing
    {
        [LeagueCard("EDR_260t", 115184, StandardModule = true)]
        internal static void Illusion(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { TopdeckTask=new CustomTask((g,c,s,t,stack)=>{
                var body=(Minion)s;
                if(body.Zone != c.HandZone) {
                    c.SetasideZone.Remove(body);
                    Generic.SummonBlock(g,body,c.BoardZone.SlotCount,s);
                }
                Generic.Draw(c);
            }) };
        }
    }
}
