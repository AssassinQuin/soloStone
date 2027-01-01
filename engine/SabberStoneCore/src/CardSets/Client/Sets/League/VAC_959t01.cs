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

        // 伪劣迷情护符（VAC_959t01）：夺取的随从本回合攻击力变为 1（虚假情意）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 56dc7610feb9）。
        [LeagueCard("VAC_959t01", 108974, Version = "56dc7610feb9")]
        internal static void ConfigureMindControlPhony(Card card)
        {
            ConfigureMindControl(card);
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new ControlTask(EntityType.TARGET),
                    new AddEnchantmentTask("VAC_959t01e", EntityType.TARGET),
                    new AddEnchantmentTask("VAC_959t01e2", EntityType.TARGET))
            };
        }
    }
}
