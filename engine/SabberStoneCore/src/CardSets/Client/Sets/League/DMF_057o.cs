using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LunarEclipse
    {

        // 月蚀的附魔（DMF_057o，dbf 61457）：「The next spell you cast costs (2) less.」只作为月蚀的附魔出现。
        [LeagueCard("DMF_057o", 61457, Version = "0e183867a34d")]
        internal static void ConfigureDiscount(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) {
                    Condition = SelfCondition.IsSpell,
                    RemoveTrigger = (TriggerType.CAST_SPELL, SelfCondition.IsCurrentPlayer)
                }
            };
        }
    }
}
