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
        [LeagueCard("TIME_005t8e",119448, StandardModule = true)]
        internal static void Discount(Card card)
        {
            card.Implemented=true;
            card.Power=new Power {
                Aura=new Aura(AuraType.HAND,Effects.ReduceCost(3)) { Condition=new SelfCondition(p=>Family(p.Card)) },
                Trigger=new Trigger(TriggerType.PLAY_CARD) { TriggerSource=TriggerSource.FRIENDLY,
                    Condition=new SelfCondition(p=>Family(p.Card)),SingleTask=RemoveEnchantmentTask.Task }
            };
        }
    }
}
