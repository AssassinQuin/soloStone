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
    internal static partial class GaronaHalforcen
    {
        [LeagueCard("TIME_875t1",119816, StandardModule = true)]
        internal static void Kingslayers(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { Trigger=new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource=TriggerSource.HERO,
                SingleTask=new CustomTask((g,c,s,t,k)=> {
                    foreach(var owner in new[]{c,c.Opponent})
                        new EffectContext(g,owner.Id,s.Id).DrawWhere(p=>Entity.IsLegendary(p));
                })
            } };
        }
    }
}
