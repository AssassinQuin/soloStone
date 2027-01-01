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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b2b0b2e78b0a）。
        [LeagueCard("VAC_524", 106375, Version = "b2b0b2e78b0a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new AddEnchantmentTask("VAC_524e", EntityType.CONTROLLER),
                new AddEnchantmentTask("VAC_524e2", EntityType.OP_CONTROLLER),
                new CustomTask(StampTurn)) };
        }
    }
}
