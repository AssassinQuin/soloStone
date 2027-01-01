using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class DivineBrew
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0f9ccb1005fe）。
        [LeagueCard("VAC_916t3", 107069, Version = "0f9ccb1005fe")]
        internal static void ConfigureLast(Card card) => Configure(card, null);
    }
}
