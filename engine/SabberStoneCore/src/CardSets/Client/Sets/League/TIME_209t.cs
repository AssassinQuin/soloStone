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
        [LeagueCard("TIME_209t",119647, StandardModule = true)]
        internal static void Hammer(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { DeathrattleTask=new CustomTask((g,c,s,t,k)=> {
                int bonus=(PayloadRules.Entries(s,HammerKey).FirstOrDefault()?[PayloadRules.Value]??0)+2;
                var next=(Weapon)Entity.FromCard(c,Cards.FromId("TIME_209t"),new EntityData {[GameTag.CREATOR]=s.Id});
                PayloadRules.StoreValue(next,HammerKey,bonus,PayloadPolicy.Copy);
                Effects.Attack_N(bonus).ApplyTo(next);
                Generic.ShuffleIntoDeck(c,s,next);
            }) };
        }
    }
}
