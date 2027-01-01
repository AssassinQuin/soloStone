using System;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class NatureStudies
    {

        [LeagueCard("SCH_333e", EnchantDbfId, Version = "9ccc2d6fa3de")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new SabberStoneCore.Auras.Aura(SabberStoneCore.Auras.AuraType.HAND,
                    SabberStoneCore.Enchants.Effects.ReduceCost(1)) {
                    Condition = new SabberStoneCore.Conditions.SelfCondition(p => p.Card.Type == CardType.SPELL)
                },
                Trigger = new SabberStoneCore.Triggers.Trigger(SabberStoneCore.Enums.TriggerType.PLAY_CARD) {
                    TriggerSource = SabberStoneCore.Enums.TriggerSource.FRIENDLY,
                    Condition = new SabberStoneCore.Conditions.SelfCondition(p => p.Card.Type == CardType.SPELL),
                    SingleTask = SabberStoneCore.Tasks.SimpleTasks.RemoveEnchantmentTask.Task
                }
            };
        }
    }
}
