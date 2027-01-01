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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e007ffae9376）。
        [LeagueCard("VAC_916t2", 107066, Version = "e007ffae9376")]
        internal static void ConfigureSecond(Card card) => Configure(card, LastId);
    }
}
