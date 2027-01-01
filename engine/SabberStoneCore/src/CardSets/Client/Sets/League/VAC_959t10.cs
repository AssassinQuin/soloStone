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

        // 伪劣挺进护符（VAC_959t10）：法术牌除外。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3f9bfcbf637e）。
        [LeagueCard("VAC_959t10", 109044, Version = "3e4176d1b2ef")]
        internal static void ConfigureDiscountPhony(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(ApplyDiscounts(includeSpells: false)) };
        }
    }
}
