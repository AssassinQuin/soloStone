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

        // 能量护符（VAC_959t08t，真品）：为你的英雄恢复 #12 点生命值。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5be0e3e2004c）。
        [LeagueCard("VAC_959t08t", 109041, Version = "5be0e3e2004c")]
        internal static void ConfigureHeal(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new HealTask(12, EntityType.HERO) };
        }
    }
}
