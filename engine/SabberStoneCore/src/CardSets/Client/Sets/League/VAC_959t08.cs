using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Griftah
    {

        // 伪劣能量护符（VAC_959t08）：恢复 12 点之后受到 6 点伤害。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 77c894a81f4f）。
        [LeagueCard("VAC_959t08", 109040, Version = "6c8e9d54812d")]
        internal static void ConfigureHealPhony(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new HealTask(12, EntityType.HERO),
                    new DamageTask(6, EntityType.HERO))
            };
        }
    }
}
