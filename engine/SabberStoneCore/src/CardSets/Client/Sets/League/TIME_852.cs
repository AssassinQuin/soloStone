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
    internal static partial class AzureQueenSindragosa
    {
        [LeagueCard("TIME_852",119524, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Fabled 特殊卡不生成）。
            card.Power=new Power { Aura=new Aura(AuraType.HAND,Effects.ReduceCost(2)) {
                Restless=true, Condition=new SelfCondition(p=>p is Spell && p.Card[GameTag.SPELL_SCHOOL]==1
                    && p.Controller.BoardZone.CountInteractable(m=>m.Card.IsRace(Race.DRAGON) && !m.ToBeDestroyed)>1)
            } };
        }
    }
}
