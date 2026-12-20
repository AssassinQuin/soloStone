using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 掩息海星（TSC_926，dbf 72333）：3 费 2/4 野兽（数值来自 facts）。
    /// 「战吼：沉默所有其他随从。」EntityType.ALLMINIONS_NOSOURCE 是引擎现成的
    /// 「双方场上除自己以外的全部随从」，一条沉默任务直接盖完。
    /// </summary>
    internal static class SmotheringStarfish
    {
        internal const int DbfId = 72333;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2fc7762b5dfd）。
        [LeagueCard("TSC_926", 72333, Version = "2fc7762b5dfd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new SilenceTask(EntityType.ALLMINIONS_NOSOURCE) };
        }
    }
}
