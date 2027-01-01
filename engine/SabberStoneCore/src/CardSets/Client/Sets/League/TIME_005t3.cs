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
        [LeagueCard("TIME_005t3",119441, StandardModule = true)]
        internal static void Explorer(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new DecisionBattlecryTask("client/TIME_005t3/v1",
                new DiscoverThenContinueTask((g,c,s,k)=>c.DeckZone.Where(p=>Family(p.Card)).Select(p=>p.Card).Distinct(CardIdentity.Comparer).ToArray().ChooseNElements(3,g.Random)),
                new CustomTask((g,c,s,t,k)=> {
                    var chosen=k.Playables.FirstOrDefault(); if(chosen==null) return;
                    new EffectContext(g,c.Id,s.Id).DrawWhere(p=>p.Card.IsSameCardAs(chosen.Card));
                })) };
        }
    }
}
