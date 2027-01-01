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
    internal static partial class RunesOfDarkness
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6895b1f65f06）。
        [LeagueCard("YOG_511", 101012, Version = "6895b1f65f06")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DiscoverTask(CardType.WEAPON, CardClass.INVALID,
                default, ChoiceAction.HAND, new CustomTask((game, controller, source, target, stack) => {
                    if (target == null || !CorpseRules.TrySpend(controller, 3, (IPlayable)source)) return;
                    Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, target);
                })) };
        }
    }
}
