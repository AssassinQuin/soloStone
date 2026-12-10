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

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new SilenceTask(EntityType.OP_MINIONS) };
        }
    }
}
