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
    internal static class Colaque
    {
        [LeagueCard("TSC_026", 71712, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.DeclareLayout(card, new[] { 1 }, "TSC_026t");
            card.Power = new Power { Aura = new AdaptiveEffect(new SelfCondition(p =>
                p.Controller.BoardZone.AnyInteractable(m => m.Card.Id == "TSC_026t" && !m.IsDead)), GameTag.IMMUNE) };
        }

        [LeagueCard("TSC_026t", 71828, StandardModule = true)]
        internal static void Token(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new ArmorTask(8) };
        }
    }
}
