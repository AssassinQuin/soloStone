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
        [LeagueCard("TIME_020t1",120082, StandardModule = true)]
        internal static void Axe(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { Trigger=new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource=TriggerSource.HERO,
                Condition=new SelfCondition(p=>p.Game.CurrentEventData?.EventTarget is Minion victim && victim.ToBeDestroyed),
                SingleTask=new CustomTask((g,c,s,t,k)=>new EffectContext(g,c.Id,s.Id).DrawWhere(p=>
                    p.Card.Id=="TIME_020t2" || p.Card.Id=="TIME_020t3" || p.Card.Id=="TIME_020t4" || p.Card.Id=="TIME_020t5"))
            } };
        }
    }
}
