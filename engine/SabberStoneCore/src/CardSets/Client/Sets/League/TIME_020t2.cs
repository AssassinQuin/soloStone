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
    internal static partial class Broxigar
    {
        [LeagueCard("TIME_020t2",120083, StandardModule = true)]
        internal static void Portal(Card card)
        {
 card.Implemented=true;
            string demon=card.Id+"t";
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,k)=> {
                if(c.Opponent.BoardZone.IsFull) return;
                var body=(Minion)Entity.FromCard(c.Opponent,Cards.FromId(demon),new EntityData {[GameTag.CREATOR]=s.Id});
                Generic.SummonBlock(g,body,-1,s);
            }) };
        }
    }
}
