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
    internal static class GaronaHalforcen
    {
        [LeagueCard("TIME_875",119814, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Fabled 特殊卡不生成）。
            // Opponent hand identity must never drive a public glow.
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,k)=> {
                var llane=c.Opponent.HandZone.FirstOrDefault(p=>p.Card.Id=="TIME_875t");
                if(llane==null) return;
                c.Opponent.GraveyardZone.Add(c.Opponent.HandZone.Remove(llane));
                // Halve remaining Health: add Damage, never touch max Health, armor or damage triggers.
                var hero=c.Opponent.Hero; hero.Damage+=hero.Health-hero.Health/2;
            }) };
        }
        [LeagueCard("TIME_875t",119815, StandardModule = true)]
        internal static void Llane(Card card)
        {
 card.Implemented=true;
            StartOfGameRules.Declare(card, source=> {
                source.Zone.Remove(source);
                source.Controller=source.Controller.Opponent;
                source[GameTag.CONTROLLER]=source.Controller.PlayerId;
                Generic.ShuffleIntoDeck(source.Controller,source,source);
            }, neverOpening:true);
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,k)=> {
                Generic.Draw(c);
                var llane=(Minion)s;
                if(llane.Zone!=c.BoardZone) return;
                c.BoardZone.Remove(llane); llane.Reset();
                Generic.ShuffleFromBoardIntoDeck(c,s,llane);
            }) };
        }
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
