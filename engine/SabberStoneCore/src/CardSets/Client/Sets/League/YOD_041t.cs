using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Stormblocker
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 78332a998e55）。
        [LeagueCard("YOD_041t", 56291, Version = "78332a998e55")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
