using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.ULDUM
{
    /// <summary>
    /// 恐龙驯师布莱恩（ULD_156，猎人 7 费 2/4）：「战吼：如果你的牌库没有相同的牌，召唤 King Krush。」
    /// 高地判断复用 Reno Jackson 的 SelfCondition.IsNoDupeInDeck；King Krush（EX1_543）是经典卡，
    /// 召唤的是它的一份副本（SummonTask 按卡 ID 建）。
    /// </summary>
    internal static class DinotamerBrann
    {
        internal const int DbfId = 53926;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, SelfCondition.IsNoDupeInDeck),
                    new FlagTask(true, new SummonTask("EX1_543")))
            };
        }
    }
}
