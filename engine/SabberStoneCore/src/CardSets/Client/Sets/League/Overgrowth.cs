using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 过度生长（BT_130）：「获得两个空的法力水晶。」和野性成长（CS2_013）同一个任务；
    /// 已经到上限时什么都不长（这张卡不像野性成长那样给“法术过剩”）。
    /// </summary>
    internal static class Overgrowth
    {
        internal const int DbfId = 56680;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 335c3d6c584d）。
        [LeagueCard("BT_130", 56680, Version = "335c3d6c584d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new ManaCrystalEmptyTask(2) };
        }
    }
}
