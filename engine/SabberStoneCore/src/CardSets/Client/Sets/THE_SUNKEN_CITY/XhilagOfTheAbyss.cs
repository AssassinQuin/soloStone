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
    internal static class XhilagOfTheAbyss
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

        [LeagueCard("TSC_219t", 73727, StandardModule = true)]
        [LeagueCard("TSC_219t2", 85853, StandardModule = true)]
        [LeagueCard("TSC_219t3", 85854, StandardModule = true)]
        [LeagueCard("TSC_219t4", 85855, StandardModule = true)]
        internal static void Token(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                SingleTask = new CustomTask((g,c,s,t,k) => {
                    var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.Untouchable).Cast<ICharacter>().Append(c.Opponent.Hero).ToArray();
                    enemies[g.Random.Next(enemies.Length)].TakeDamage((IPlayable)s, s[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                }) } };
        }

        [LeagueCard("TSC_219e", 75066, StandardModule = true)]
        internal static void Growth(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.TAG_SCRIPT_DATA_NUM_1, EffectOperator.ADD, 1)) };
        }
        internal static bool IsStalk(Minion m) => m.Card.Id == "TSC_219t" || m.Card.Id == "TSC_219t2" || m.Card.Id == "TSC_219t3" || m.Card.Id == "TSC_219t4";
    }
}
