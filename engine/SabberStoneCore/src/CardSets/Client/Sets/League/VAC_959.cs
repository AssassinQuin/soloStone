using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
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
    internal static partial class Griftah
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2a7228f13221）。
        [LeagueCard("VAC_959", 108967, Version = "2a7228f13221")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡面说「Discover an amazing Amulet」：现有实体选择按发现记（LeagueChoices.DiscoverPick），答完发
            // 「在你发现一张牌后」（league-discover-event 的扫描核对）。
            LeagueChoices.AnswerBy(card, Resolve);
            LeagueChoices.DiscoverPick(card);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }
    }
}
