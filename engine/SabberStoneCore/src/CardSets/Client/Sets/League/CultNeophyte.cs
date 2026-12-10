using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 异教低阶牧师（SCH_713，联赛的新定义）：「战吼：下个回合你的对手法术的法力值消耗增加（1）点。」
    /// 税附魔就是自带文件里的 SCH_713e（CORE 的异教低阶牧师已经把它配好：+1、只看法术、对手回合结束
    /// 过期），共用 EnemySpellTax。联赛的这张和 CORE 那张（CORE_SCH_713）是两个编号、同一段文本。
    /// </summary>
    internal static class CultNeophyte
    {
        internal const int DbfId = 60043;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                EnemySpellTax.Apply(g, c, (IPlayable)s, "SCH_713e")) };
        }
    }
}
