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
    internal static partial class Helya
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0f1f46be95f4）。
        [LeagueCard("TTN_850", 97683, Version = "81cf7c9a1339")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var victim = controller.Opponent;
                foreach (string plagueId in PlagueIds)
                {
                    if (victim.DeckZone.IsFull) break;
                    Generic.ShuffleIntoDeck(victim, (IPlayable)source,
                        Entity.FromCard(victim, Cards.FromId(plagueId)));
                }
                Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, victim.Hero);
            }) };
        }
    }
}
