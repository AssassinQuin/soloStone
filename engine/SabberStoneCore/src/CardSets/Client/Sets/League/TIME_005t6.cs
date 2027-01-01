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
        [LeagueCard("TIME_005t6",119445, StandardModule = true)]
        internal static void Calamitous(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,k)=> {
                var victims=c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(p=>!Family(p.Card)&&!p.Untouchable).ToArray();
                using (g.History ? g.PowerHistory.DamageWave(victims.Length) : null)
                using (g.History ? g.PowerHistory.Visual(g,Presentation.VisualPhase.DamageGroup,(IPlayable)s) : null)
                    foreach(var victim in victims)
                        victim.TakeDamage((IPlayable)s,6);
            }) };
        }
    }
}
