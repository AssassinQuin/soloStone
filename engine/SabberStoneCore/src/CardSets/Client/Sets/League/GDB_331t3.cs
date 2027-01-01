using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SplittingSpacerock
    {

        // 碎石（1/1）：白板。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 00bf67783753）。
        [LeagueCard("GDB_331t3", 112377, Version = "eea77d58f8d7")]
        internal static void ConfigureGravel(Card card)
        {
            card.Implemented = true;
        }
    }
}
