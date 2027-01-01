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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 949e9756b0bf）。
        [LeagueCard("TTN_450t2", 101927, Version = "7f3c0b7f8450")]
        internal static void ConfigureUnholy(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { HandEntryTask = new CustomTask((game, controller, source, target, stack) => {
                new DamageTask(2, EntityType.HERO).Process(game, controller, source, target, stack);
                var opponent = controller.Opponent;
                if (opponent.BoardZone.IsFull) return;
                var ghoul = (Minion)Entity.FromCard(opponent, Cards.FromId("ICC_900t"));
                Generic.SummonBlock(game, ghoul, -1, null);
            }) };
        }
    }
}
