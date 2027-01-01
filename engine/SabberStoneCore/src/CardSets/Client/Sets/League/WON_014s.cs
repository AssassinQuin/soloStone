using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Invigorate
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 766a89c26b35）。
        [LeagueCard("WON_014s", 102994, Version = "8da320563bfb")]
        internal static void ConfigureCrystal(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new ManaCrystalEmptyTask(1) };
        }
    }
}
