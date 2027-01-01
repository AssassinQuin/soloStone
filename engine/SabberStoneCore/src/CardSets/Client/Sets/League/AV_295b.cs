using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class CaptureColdtoothMine
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0e8ab17ccf8b）。
        [LeagueCard("AV_295b", 70322, Version = "0e8ab17ccf8b")]
        internal static void ConfigureHighest(Card card) => ConfigureOption(card, lowest: false);
    }
}
