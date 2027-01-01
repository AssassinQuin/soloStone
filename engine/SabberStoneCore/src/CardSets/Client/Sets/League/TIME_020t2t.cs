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
        [LeagueCard("TIME_020t2t",120142, StandardModule = true)]
        internal static void Demon(Card card)
        {
 card.Implemented=true;
            card.SetPrintedDeathrattle(); // The export omits 217 on all four printed Deathrattle Demons.
            int stage=card.Id[9]-'0';
            card.Power=new Power { DeathrattleTask=new CustomTask((g,c,s,t,k)=> {
                var recipient=c.Opponent;
                if(stage==5) { FabledRules.ReturnVanished(recipient,120074); return; }
                Generic.Draw(recipient);
                Generic.ShuffleIntoDeck(recipient,s,Entity.FromCard(recipient,Cards.FromId("TIME_020t"+(stage+1)),new EntityData {[GameTag.CREATOR]=s.Id}));
            }) };
        }
    }
}
