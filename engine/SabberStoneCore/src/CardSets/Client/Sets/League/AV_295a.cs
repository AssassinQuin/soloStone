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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5a5d0c86f020）。
        [LeagueCard("AV_295a", 70321, Version = "5a5d0c86f020")]
        internal static void ConfigureLowest(Card card) => ConfigureOption(card, lowest: true);
    }
}
