// 死亡骑士多卡聚合文件（拆单卡走 LegacyConvert --rename-single 批次）；[LeagueCard] 反射自动注册。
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
    internal static partial class ConstructQuarter
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 883129109431）。
        [LeagueCard("NX2_036", 87326, Version = "1cc9277a1a01")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { LocationActivation = new LocationActivation {
                Target = LocationTargetKind.Minion,
                TargetCondition = (c, t) => t.Controller == c && t is Minion,
                Task = new CustomTask((game, controller, source, target, stack) => {
                    if (!(target is Minion minion) || minion.Zone != controller.BoardZone) return;
                    minion.Destroy();
                    // 满场时也要能激活：销毁当场结算，空出的格子马上给召唤物用。
                    game.DeathProcessingAndAuraUpdate();
                    new SummonTask("NX2_036t").Process(game, controller, source, target, stack);
                }) } };
        }
    }
}
