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
    internal static partial class Plagues
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1b3d9ab6da74）。
        [LeagueCard("TTN_450t3", 101928, Version = "88c10d6b1057")]
        internal static void ConfigureFrost(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { HandEntryTask = StateTaskList.Chain(
                new DamageTask(2, EntityType.HERO),
                new CustomTask((game, controller, source, target, stack) =>
                    Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_450e"), (IPlayable)source, controller.Hero))) };
        }
    }
}
