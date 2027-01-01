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

        // 灵动护符（VAC_959t09t，真品）：抽三张牌。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b326b56d81e4）。
        [LeagueCard("VAC_959t09t", 109043, Version = "b326b56d81e4")]
        internal static void ConfigureDraw(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DrawTask(3) };
        }
    }
}
