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
    internal static partial class TheldurinTheLost
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d8bbdad06d4c）。
        [LeagueCard("WW_815", 100180, Version = "d8bbdad06d4c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                if (!(source is Minion body)) return;
                if (!DeckbuildingRules.HasNoDuplicates(controller)) return;
                Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, body);
                var enemies = controller.Opponent.BoardZone.Interactable.Cast<ICharacter>()
                    .Append(controller.Opponent.Hero).ToArray();
                foreach (var enemy in enemies)
                {
                    if (body.IsDead || body.Zone != controller.BoardZone || body.Untouchable) return;
                    if (enemy.IsDead || (enemy is Minion minion && minion.Zone != controller.Opponent.BoardZone)) continue;
                    new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, body, enemy);
                }
            }) };
        }
    }
}
