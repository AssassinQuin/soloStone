using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Invigorate
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 83abf62f66b3）。
        [LeagueCard("WON_014s2", 102996, Version = "83abf62f66b3")]
        internal static void ConfigureDraw(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DrawTask(1) };
        }
    }
}
