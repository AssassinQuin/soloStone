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

        // REV_360t2 鹿灵种：休眠 3 回合；唤醒时装备一把 4/2 的鹿角灵弓（REV_360t4）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5379a980d895）。
        [LeagueCard("REV_360t2", 78410, Version = "5379a980d895")]
        internal static void ConfigureStag(Card card)
        {
            card.Implemented = true;
            card.Dormant = new DormantDefinition(3, null, onAwaken: new WeaponTask("REV_360t4"));
        }
    }
}
