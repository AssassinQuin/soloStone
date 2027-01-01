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
    internal static partial class PatchworkPals
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4ea003ee27cf）。
        [LeagueCard("TOY_353", 103153, Version = "992311604f21")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var creator = (IPlayable)source;
                var enchant = Cards.FromId(EnchantId);
                foreach (string cardId in CompanionIds)
                {
                    if (controller.HandZone.IsFull) break;
                    var copy = Entity.FromCard(controller, Cards.FromId(cardId));
                    Generic.AddHandPhase(controller, copy);
                    if (copy.Zone == controller.HandZone)
                        Generic.AddEnchantmentBlock(game, enchant, creator, copy);
                }
            }) };
        }
    }
}
