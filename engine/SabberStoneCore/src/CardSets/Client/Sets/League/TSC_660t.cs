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
    internal static partial class NellieTheGreatThresher
    {

        [LeagueCard("TSC_660t", 74895, StandardModule = true)]
        internal static void Token(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g,c,s,t,k) => {
                foreach (var crew in PayloadRules.Entries(s, Crew)) {
                    var pirate = (Playable)Entity.FromCard(c, crew.Card, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                    CostRules.AddModifier(pirate, EffectOperator.SET, 1);
                    Generic.AddHandPhase(c, pirate);
                }
            }) };
        }
    }
}
