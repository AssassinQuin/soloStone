using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TheLivingPlague
    {
        [LeagueCard("JAIL_443t", 129675, StandardModule = true)]
        internal static void Blight(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new DamageTask(2,EntityType.HERO), TopdeckTask=new CustomTask((g,c,s,t,stack)=>{
                Generic.DamageCharFunc((IPlayable)s,c.Hero,2,false);
                c.GraveyardZone.Add(c.SetasideZone.Remove((IPlayable)s));
                if(g.State==State.RUNNING && c.Hero.Health>0) Generic.Draw(c);
            }) };
        }
    }
}
