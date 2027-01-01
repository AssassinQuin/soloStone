using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class MarinTheManager
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b997999ba4dc）。
        [LeagueCard("VAC_702", 106682, Version = "b997999ba4dc")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("league/vac-702/v1",
                new DiscoverThenContinueTask("VAC_702t", "VAC_702t2", "VAC_702t3", "VAC_702t4"),
                new CustomTask(Deliver)) };
        }
    }
}
