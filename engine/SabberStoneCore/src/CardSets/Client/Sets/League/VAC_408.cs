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
    internal static partial class Birdwatching
    {

        // tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 180fa5a3c468）。
        [LeagueCard("VAC_408", 106574, Version = "68dbe76e5035")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡面说「发现」：现有实体选择按发现记（LeagueChoices.DiscoverPick），答完发
            // 「在你发现一张牌后」（league-discover-event 的扫描核对）。
            LeagueChoices.AnswerBy(card, Resolve);
            LeagueChoices.DiscoverPick(card);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }
    }
}
