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
    internal static partial class VampiricBlood
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 41e487befa96）。
        [LeagueCard("RLK_051", 78345, Version = "0da5bf247bd1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludedFromGeneration = true; // 生成排除（wiki Generate 页）：花残骸的死骑卡，别的职业生成不出能玩的。
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new AddEnchantmentTask(EnchantId, EntityType.HERO),
                new CustomTask((game, controller, source, target, stack) => {
                    if (!CorpseRules.TrySpend(controller, 3, (IPlayable)source)) return;
                    Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, controller.Hero);
                    new DrawTask(1).Process(game, controller, source, target, stack);
                })) };
        }
    }
}
