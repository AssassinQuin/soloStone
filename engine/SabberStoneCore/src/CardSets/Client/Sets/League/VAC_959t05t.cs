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

        // 追踪护符（VAC_959t05t，真品）：随机获取 3 张传说卡牌。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 33c80a133f7f）。
        [LeagueCard("VAC_959t05t", 109035, Version = "33c80a133f7f")]
        internal static void ConfigureLegendaries(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(GiveLegendaries) };
        }
    }
}
