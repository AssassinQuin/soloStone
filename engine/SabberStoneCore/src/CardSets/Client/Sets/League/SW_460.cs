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
    internal static partial class DevouringSwarm
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4570de7f691a）。
        [LeagueCard("SW_460", 65044, Version = "4570de7f691a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                if (!(target is Minion enemy) || enemy.Zone != enemy.Controller.BoardZone) return;
                var attackers = controller.BoardZone.Interactable.ToArray();
                foreach (var minion in attackers)
                {
                    if (enemy.Zone != enemy.Controller.BoardZone || enemy.IsDead) break;
                    if (minion.Zone != controller.BoardZone || minion.Untouchable) continue;
                    new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, minion, enemy);
                }
                foreach (var minion in attackers.Where(m => m.Zone.Type == Zone.GRAVEYARD).ToArray())
                    Generic.ReturnToHandBlock(controller, minion);
            }) };
        }
    }
}
