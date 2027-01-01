using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ScrapyardColossus
    {

        // 邪爆巨像（BT_155t）：白板，嘲讽在定义里。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 75a71cf64209）。
        [LeagueCard("BT_155t", 59820, Version = "75a71cf64209")]
        internal static void ConfigureFelcracked(Card card)
        {
            card.Implemented = true;
        }
    }
}
