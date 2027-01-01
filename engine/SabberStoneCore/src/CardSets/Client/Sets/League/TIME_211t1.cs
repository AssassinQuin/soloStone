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
    internal static partial class LadyAzshara
    {
        [LeagueCard("TIME_211t1",119929, StandardModule = true)]
        internal static void Well(Card card)
        {
 card.Implemented=true;
            bool empowered=card.Id=="TIME_211t1t";
            card.Power=new Power { LocationActivation=new LocationActivation { Task=new CustomTask((g,c,s,t,k)=> {
                var ctx=new EffectContext(g,c.Id,s.Id);
                int count=c.HandZone.MaxSize-c.HandZone.Count;
                for(int i=0;i<count;i++)
                {
                    var picked=ctx.PickRandomCard(Filter(),recipeDbfId:119928); if(picked==null) break;
                    var spell=Entity.FromCard(c,picked,new EntityData {[GameTag.CREATOR]=s.Id});
                    TemporaryRules.Make(spell);
                    if(empowered) RepeatRules.Mark(spell,(IPlayable)s,"TIME_211t1te");
                    Generic.AddHandPhase(c,spell);
                }
                s[GameTag.LOCATION_ACTION_COOLDOWN]=1;
            }) } };
        }
    }
}
