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

        // 分裂块岩（4/4）：亡语召唤两个 2/2 的分裂飞石。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 334e127b3120）。
        [LeagueCard("GDB_331t1", 112375, Version = "2c5a69427475")]
        internal static void ConfigureBoulder(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask(SummonPair("GDB_331t2")) };
        }
    }
}
