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
    internal static partial class MuradinHighKing
    {
        [LeagueCard("TIME_209",119643, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Fabled 特殊卡不生成）。
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,k)=> {
                var hammer=c.DeckZone.Concat(c.HandZone).OfType<Weapon>().FirstOrDefault(p=>p.Card.Id=="TIME_209t")
                    ?? (c.Hero.Weapon?.Card.Id=="TIME_209t"?c.Hero.Weapon:null);
                if(hammer==null) return;
                var host=(IPlayable)s;
                PayloadRules.Store(host,HammerKey,hammer);
                Generic.AddEnchantmentBlock(g,Cards.FromId("TIME_209e"),host,host,hammer.AttackDamage,hammer.Durability);
                if(hammer==c.Hero.Weapon) c.Hero.ClearWeapon(); else hammer.Zone.Remove(hammer);
                hammer[PayloadRules.Stored]=1;
                c.SetasideZone.Add(hammer);
            }), DeathrattleTask=new CustomTask((g,c,s,t,k)=> {
                foreach(var captured in PayloadRules.Entries(s,HammerKey))
                Generic.Copy(c,s,captured,Zone.HAND,preserveCapturedState:true);
            }) };
        }
    }
}
