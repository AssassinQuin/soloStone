using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TitanographerOsk
    {
        [LeagueCard("TTN_075t2e",102042, StandardModule = true)]
        internal static void Tax(Card card)
        {
            Token(card); card.Power=new Power { Aura=new Aura(AuraType.OP_HAND,Effects.AddCost(1)) {
                RemoveTrigger=(TriggerType.TURN_END,SelfCondition.IsOpTurn) } };
        }
    }
}
