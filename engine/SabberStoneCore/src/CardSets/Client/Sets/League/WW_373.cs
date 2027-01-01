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
    internal static partial class ReskaThePitBoss
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7dad2dcce7aa）。
        [LeagueCard("WW_373", 101375, Version = "7dad2dcce7aa")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 文本里的（0）是计数：客户端显示同样从历史事实里算。
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, MinionDeaths);
            card.Power = new Power {
                Aura = new AdaptiveCostEffect(MinionDeaths),
                DeathrattleTask = ComplexTask.Create(
                    new RandomTask(1, EntityType.OP_MINIONS),
                    new ControlTask(EntityType.STACK)) };
        }
    }
}
