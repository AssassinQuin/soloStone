using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class KingTide
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a40390302d8e）。
        [LeagueCard("VAC_524e2", 109149, Version = "854c2fece2cc")]
        internal static void ConfigureOpponentHandEnchantment(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Auras.Aura(AuraType.OP_HAND, Effects.SetCost(5)) {
                Condition = SelfCondition.IsSpell,
                RemoveTrigger = (TriggerType.TURN_END, ExpireAtMyNextTurnEnd)
            } };
        }
    }
}
