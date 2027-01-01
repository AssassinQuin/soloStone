// 猎人多卡聚合文件（拆单卡走 LegacyConvert --rename-single 批次）；[LeagueCard] 反射自动注册。
﻿using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    internal static partial class SpiritPoacher
    {

        // REV_360t1 熊灵种：休眠 2 回合，嘲讽（来自定义）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 59d5df2ee6b5）。
        [LeagueCard("REV_360t1", 78408, Version = "59d5df2ee6b5")]
        internal static void ConfigureBear(Card card)
        {
            card.Implemented = true;
            card.Dormant = new DormantDefinition(2, null);
        }
    }
}
