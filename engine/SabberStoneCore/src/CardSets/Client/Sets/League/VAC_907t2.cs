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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 452f51051107）。
        [LeagueCard("VAC_907t2", 111997, Version = "314e56c73ed8")]
        internal static void ConfigureBear(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new ArmorTask(5) };
        }
    }
}
