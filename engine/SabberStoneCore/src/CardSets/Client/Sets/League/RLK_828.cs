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
    internal static partial class HopeOfQuelThalas
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 52193da1590d）。
        [LeagueCard("RLK_828", 84400, Version = "563a948f9ab5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    var creator = (IPlayable)source;
                    var enchant = Cards.FromId(EnchantId);
                    foreach (var minion in controller.HandZone.Cast<IPlayable>().Concat(controller.DeckZone)
                        .Concat(controller.BoardZone).Where(p => p.Card.Type == CardType.MINION).ToArray())
                        Generic.AddEnchantmentBlock(game, enchant, creator, minion);
                }) } };
        }
    }
}
