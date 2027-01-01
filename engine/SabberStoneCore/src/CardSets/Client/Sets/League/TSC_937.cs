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
    internal static partial class Crabatoa
    {
        [LeagueCard("TSC_937", 72536, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.Declare(card, "TSC_937t", "TSC_937t3");
            card.Power = new Power { Aura = new MultiAura(
                new Aura(AuraType.BOARD, "TSC_937e") { Condition = new SelfCondition(m => m.Card.Id == "TSC_937t" || m.Card.Id == "TSC_937t3") },
                new Aura(AuraType.WEAPON, "TSC_937e") { Restless = true, Condition = new SelfCondition(w => w.Card.Id == "TSC_937t2") }) };
        }
    }
}
