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
    internal static partial class WildSpirits
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bb82c87e4b22）。
        [LeagueCard("REV_361", 78416, Version = "63c066b44513")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                int first = game.Random.Next(SpiritPoacher.WildseedIds.Length);
                int second = (first + 1 + game.Random.Next(SpiritPoacher.WildseedIds.Length - 1))
                    % SpiritPoacher.WildseedIds.Length;
                foreach (int index in new[] { first, second })
                {
                    if (controller.BoardZone.IsFull) break;
                    var seed = (Minion)Entity.FromCard(controller,
                        Cards.FromId(SpiritPoacher.WildseedIds[index]));
                    Generic.SummonBlock(game, seed, -1, null);
                }
                foreach (var seed in controller.BoardZone.Where(m => m.IsDormant).ToArray())
                    DormantRules.Accelerate(seed, 1);
            }) };
        }
    }
}
