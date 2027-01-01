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
    internal static partial class CorpseExplosion
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a57719547ff2）。
        [LeagueCard("RLK_035", 78333, Version = "1c52c3fc58d6")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                for (int round = 0; round < 200; round++)
                {
                    var targets = game.Player1.BoardZone.Interactable.Concat(game.Player2.BoardZone.Interactable)
                        .Where(m => !m.IsDead).ToArray();
                    if (targets.Length == 0 || CorpseRules.Available(controller) < 1) return;
                    CorpseRules.TrySpend(controller, 1, (IPlayable)source);
                    foreach (var minion in targets)
                        context.Damage(minion.Id, 1, spellDamage: true);
                }
            }) };
        }
    }
}
