using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class RustrotViper
    {
        internal const int DbfId = 102221;
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1b3c31232106）。
        [SabberStoneCore.CardSets.Client.Sets.League.LeagueCard("SW_072", 64720, Version = "1b3c31232106")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DestroyTask(EntityType.OP_WEAPON) };
        }
    }
}
