using SabberStoneCore.Identity;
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
    internal static partial class TimethiefRafaam
    {
        [LeagueCard("TIME_005t1",119433, StandardModule = true)]
        internal static void Tiny(Card card)
        {
 card.Implemented=true;
            var draw=new CustomTask((g,c,s,t,k)=>new EffectContext(g,c.Id,s.Id).DrawWhere(p=>Family(p.Card)));
            card.Power=new Power { PowerTask=draw,DeathrattleTask=draw };
        }
    }
}
