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
    internal static partial class MiningCasualties
    {
      // CS2_101t，定义在自带文件里（1/1）

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b5d3ece4a5a8）。
        [LeagueCard("DEEP_017", 102418, Version = "4f11518bc603")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var creator = (IPlayable)source;
                for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
                {
                    var recruit = (Minion)Entity.FromCard(controller, Cards.FromId(RecruitId));
                    Generic.SummonBlock(game, recruit, -1, null);
                    if (recruit.Zone == controller.BoardZone)
                        Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), creator, recruit);
                }
            }) };
        }
    }
}
