using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SolarEclipse
    {

        // 充能的载体：没有效果，只带着“本回合”标签和计数的脚本位。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 100cab574a02）。
        [LeagueCard("DMF_058e", 61458, Version = "1abe960ed06a")]
        internal static void ConfigureCharge(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
