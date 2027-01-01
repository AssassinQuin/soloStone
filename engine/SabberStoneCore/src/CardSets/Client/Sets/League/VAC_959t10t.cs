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

        // 挺进护符（VAC_959t10t，真品）：使你手牌中的所有卡牌的法力值消耗减少（1）点（逐张挂常驻
        // 减费附魔，照恶魔研习的减费附魔 SCH_158e2）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 dc412d7b7c5b）。
        [LeagueCard("VAC_959t10t", 109045, Version = "dc412d7b7c5b")]
        internal static void ConfigureDiscount(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(ApplyDiscounts(includeSpells: true)) };
        }
    }
}
