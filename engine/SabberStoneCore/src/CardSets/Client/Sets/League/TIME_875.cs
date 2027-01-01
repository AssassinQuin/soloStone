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
    }
}
