using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 纳鲁碎片（SW_441）：「可交易。沉默所有敌方随从。」可交易是引擎已有的规则类（定义里的标签 1720），
    /// 这里只写沉默。
    /// </summary>
    internal static class ShardOfTheNaaru
    {
        internal const int DbfId = 64391;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9d873c7a7bf0）。
        [LeagueCard("SW_441", 64391, Version = "9d873c7a7bf0")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new SilenceTask(EntityType.OP_MINIONS) };
        }
    }
}
