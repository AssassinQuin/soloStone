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
    internal static partial class RainbowSeamstress
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4524ed13e673）。
        [LeagueCard("TOY_823", 104633, Version = "b16358ce399d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                if (!(source is Minion minion)) return;
                var owned = controller.DeckZone.Cast<IPlayable>()
                    .Concat(controller.HandZone).Concat(controller.BoardZone)
                    .Concat(controller.GraveyardZone).Concat(controller.SetasideZone).ToArray();
                if (owned.Any(p => p.Card[RuneBlood] > 0))
                    Effects.Lifesteal.ApplyTo(minion);
                if (owned.Any(p => p.Card[RuneFrost] > 0))
                    new Effect(GameTag.REBORN, EffectOperator.SET, 1).ApplyTo(minion);
                if (owned.Any(p => p.Card[RuneUnholy] > 0))
                    Effects.Rush.ApplyTo(minion);
            }) };
        }
    }
}
