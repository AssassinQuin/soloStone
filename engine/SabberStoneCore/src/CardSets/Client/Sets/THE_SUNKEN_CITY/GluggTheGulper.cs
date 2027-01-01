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
    internal static class GluggTheGulper
    {
        [LeagueCard("TSC_639", 72553, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.DeclareLayout(card, new[] { 1, 1, 1 }, "TSC_639t", "TSC_639t2", "TSC_639t3");
            card.Power = new Power { Trigger = new Trigger(TriggerType.DEATH) {
                TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                SingleTask = new CustomTask((g,c,s,t,k) => {
                    if (t != null) Generic.AddEnchantmentBlock(g, Cards.FromId("TSC_639e"), (IPlayable)s, s, t.Card.ATK, t.Card.Health);
                }) } };
        }

        [LeagueCard("TSC_639t", 72554, StandardModule = true)]
        [LeagueCard("TSC_639t2", 85860, StandardModule = true)]
        [LeagueCard("TSC_639t3", 85861, StandardModule = true)]
        internal static void Token(Card card)
        {
 card.Implemented = true;
            card.Power = new Power();
        }

        [LeagueCard("TSC_639e", 72557, StandardModule = true)]
        [LeagueCard("TSC_639e2", 93063, StandardModule = true)]
        internal static void Buff(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(ATK.Effect(EffectOperator.ADD, 0), Health.Effect(EffectOperator.ADD, 0)) { UseScriptTag = true } };
        }
    }
}
