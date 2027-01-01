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
    internal static partial class Zombeees
    {
    // NX2_013t2
         // NX2_013t
      // NX2_013t3

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b078ba92c774）。
        [LeagueCard("NX2_013", 86567, Version = "ffb3f954c7f2")]
        internal static void Configure(Card card) => ConfigureSecret(card, "NX2_013t");
    }
}
