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
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Shaladrassil
    {
        [LeagueCard("EDR_846t4",115093, StandardModule = true)]
        internal static void CorruptedAwakening(Card card)
        {
            card.Implemented=true;
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,stack)=>{
                foreach(var m in c.BoardZone.GetAll().Concat(c.Opponent.BoardZone.GetAll()).Where(m=>Ysera.Contains(m.Card.Id)).ToArray())m.Destroy();
                g.DeathProcessingAndAuraUpdate();
                new EffectContext(g,c.Id,s.Id,stack:stack).DamageBatch(c.Opponent.BoardZone.GetAll().Cast<ICharacter>()
                    .Append(c.Opponent.Hero).Where(m=>!m.IsDead).Select(m=>m.Id).ToArray(),5,spellDamage:true);
            }) };
        }
    }
}
