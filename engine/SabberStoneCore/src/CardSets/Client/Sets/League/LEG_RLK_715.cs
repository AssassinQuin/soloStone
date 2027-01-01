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
    internal static partial class Runeforging
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7662da70aded）。
        [LeagueCard("LEG_RLK_715", 113188, Version = "7662da70aded")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var weapons = controller.DeckZone.Where(p => p.Card.Type == CardType.WEAPON).ToArray();
                if (weapons.Length == 0) return;
                var weapon = weapons[game.Random.Next(weapons.Length)];
                Generic.Draw(controller, weapon);
                if (!CorpseRules.TrySpend(controller, 1, (IPlayable)source)) return;
                weapon.Cost = Math.Max(0, weapon.Cost - 1);
            }) };
        }
    }
}
