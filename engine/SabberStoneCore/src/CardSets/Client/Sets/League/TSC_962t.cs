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
    internal static partial class Gigafin
    {

        [LeagueCard("TSC_962t", 74742, StandardModule = true)]
        internal static void Token(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g,c,s,t,k) => {
                // untouchable-ok: own payload bookkeeping: clears the stored food from every Gigafin body, whatever its state
                foreach (var body in c.BoardZone.Where(m => m.Card.Id == "TSC_962").ToArray())
                    foreach (var food in PayloadRules.Entries(body, Food)) PayloadRules.Remove(food);
            }) };
        }
    }
}
