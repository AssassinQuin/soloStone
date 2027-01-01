using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class Amitut
    {
        [LeagueCard("BE_143", 130327, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                var holy = c.DeckZone.Where(e => e is Spell && e.Card[GameTag.SPELL_SCHOOL] == 5).ToArray();
                foreach (var spell in holy)
                {
                    if (c.DeckZone.IsFull) break;
                    Generic.Copy(c, s, spell, Zone.DECK, initialize: copy => {
                        CardStateBoundary.EnrollAttachments(copy);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("BE_143t2e"), (IPlayable)s, copy);
                    });
                }
            }) };
        }
        [LeagueCard("BE_143t2e", 134801, StandardModule = true)]
        internal static void ConfigureGrant(Card card)
        {
            card.Implemented = true;
            card.RetainedEnchant = true; // 保留附魔声明：无历史模式下也要有附魔实体（LifecycleRules.RetainActor）。
            card.CastWhenDrawnEnchant = true; // 抽到即施法附魔声明：抽牌流与复制状态迁移按这个声明认它。
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.CASTSWHENDRAWN, EffectOperator.SET, 1)) };
        }
    }
}
