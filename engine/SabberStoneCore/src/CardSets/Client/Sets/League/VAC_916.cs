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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 cc49030418be）。
        [LeagueCard("VAC_916", 106433, Version = "cc49030418be")]
        internal static void Configure(Card card) => Configure(card, SecondId);
    }
}
