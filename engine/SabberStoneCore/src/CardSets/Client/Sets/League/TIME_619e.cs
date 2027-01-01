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
    internal static partial class TalanjiOfTheGraves
    {
        [LeagueCard("TIME_619e",120189, StandardModule = true)]
        internal static void PlayerBoon(Card card)
        {
            card.Implemented=true; int index=Array.IndexOf(Boons,card.Id);
            card.Power=new Power { Aura=new Aura(AuraType.HAND_AND_BOARD,new Effect(Keywords[index],EffectOperator.ADD,1)) {
                Condition=new SelfCondition(p=>p.Card.Id=="TIME_619t")
            } };
        }
    }
}
