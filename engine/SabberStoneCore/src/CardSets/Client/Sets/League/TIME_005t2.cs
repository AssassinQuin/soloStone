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
        [LeagueCard("TIME_005t2",119434, StandardModule = true)]
        internal static void Green(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,k)=> {
                foreach(var rafaam in c.HandZone.Concat(c.BoardZone.Interactable).Where(p=>p.Id!=s.Id && Family(p.Card)).ToArray())
                    Generic.AddEnchantmentBlock(g,Cards.FromId("TIME_005t2e"),(IPlayable)s,rafaam);
            }) };
        }
    }
}
