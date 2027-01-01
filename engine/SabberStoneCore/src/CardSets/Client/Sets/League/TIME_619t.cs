using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TalanjiOfTheGraves
    {
        [LeagueCard("TIME_619t",120187, StandardModule = true)]
        internal static void Bwonsamdi(Card card)
        {
 card.Implemented=true;
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,DisplayCost);
            card.BoardHistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,DisplayCost);
            card.Power=new Power { DeathrattleTask=new CustomTask((g,c,s,t,k)=> {
                var ctx=new EffectContext(g,c.Id,s.Id,stack:new TaskStack {Number=Cost(c)});
                var chosen=ctx.PickRandomCard(Filter(),PoolCostBinding.StackNumber,120183);
                if(chosen==null || c.BoardZone.IsFull) return;
                var body=(Minion)Entity.FromCard(c,chosen,new EntityData {[GameTag.CREATOR]=s.Id});
                for(int i=0;i<3;i++)
                    if(c.AppliedEnchantments?.Any(e=>e.Card.Id==Boons[i])==true)
                        Generic.AddEnchantmentBlock(g,Cards.FromId(Pacts[i]),(IPlayable)s,body);
                Generic.SummonBlock(g,body,EffectContext.DeathrattlePosition(c,s),s);
            }) };
        }
    }
}
