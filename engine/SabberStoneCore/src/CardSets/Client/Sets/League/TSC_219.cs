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
    internal static partial class XhilagOfTheAbyss
    {
        [LeagueCard("TSC_219", 73726, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.DeclareLayout(card, new[] { 0, 0, 1, 2 }, "TSC_219t", "TSC_219t2", "TSC_219t3", "TSC_219t4");
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                SingleTask = new CustomTask((g,c,s,t,k) => {
                    foreach (var stalk in c.BoardZone.Interactable.Where(IsStalk).Where(m => !m.IsDead).ToArray())
                        Generic.AddEnchantmentBlock(g, Cards.FromId("TSC_219e"), (IPlayable)s, stalk);
                }) } };
        }
    }
}
