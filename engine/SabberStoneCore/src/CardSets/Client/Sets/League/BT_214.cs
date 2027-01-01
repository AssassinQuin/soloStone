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
    internal static partial class BeastmasterLeoroxx
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a7da28bde426）。
        [LeagueCard("BT_214", 56758, Version = "a7da28bde426")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var beasts = controller.HandZone.Where(p => p.Card.IsRace(Race.BEAST)).ToList();
                for (int i = 0; i < 3 && beasts.Count > 0 && !controller.BoardZone.IsFull; i++)
                {
                    var beast = (Minion)beasts[game.Random.Next(beasts.Count)];
                    beasts.Remove(beast);
                    // Zone.Add 不把实体从上一个区域挪走：先从手牌里移出，再召唤。
                    controller.HandZone.Remove(beast);
                    Generic.SummonBlock(game, beast, -1, null);
                }
            }) };
        }
    }
}
