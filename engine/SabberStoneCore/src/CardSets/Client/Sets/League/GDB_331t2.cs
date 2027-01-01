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

        // 分裂飞石（2/2）：亡语召唤两个 1/1 的碎石。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1e86f69833e6）。
        [LeagueCard("GDB_331t2", 112376, Version = "720762228bd0")]
        internal static void ConfigureFlystone(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new SummonTask("GDB_331t3", 2) };
        }
    }
}
