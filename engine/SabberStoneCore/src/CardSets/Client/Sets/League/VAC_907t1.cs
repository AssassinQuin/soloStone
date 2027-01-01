using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SleepUnderTheStars
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c6283ab2be2d）。
        [LeagueCard("VAC_907t1", 111996, Version = "4bf625f0fbd5")]
        internal static void ConfigureCat(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DrawTask(2) };
        }
    }
}
