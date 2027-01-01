using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class WalkingMountain
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 fabd2f0b87cf）。
        [LeagueCard("WW_382", 101482, Version = "382363e62a1a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.MEGA_WINDFURY] = 1;
        }
    }
}
