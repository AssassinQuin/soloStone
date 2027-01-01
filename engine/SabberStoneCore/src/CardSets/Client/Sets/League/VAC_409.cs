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
    internal static partial class ParrotSanctuary
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5790dea253e4）。
        [LeagueCard("VAC_409", 106576, Version = "5790dea253e4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { LocationActivation = new LocationActivation {
                Target = LocationTargetKind.None,
                Task = new CustomTask((game, controller, source, target, stack) =>
                    // 附魔挂在英雄身上（整局都在场）：引擎明确不支持挂在地标上的光环附魔
                    // （AddEnchantmentBlock 里对 BoardObject + Aura 直接跳过），地标经 Creator 带着传。
                    Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, controller.Hero)) } };
        }
    }
}
