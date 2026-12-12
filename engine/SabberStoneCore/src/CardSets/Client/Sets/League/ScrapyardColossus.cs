using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 废料场巨像（BT_155）：「嘲讽，亡语：召唤一个7/7并具有嘲讽的邪爆巨像。」
    /// 嘲讽来自定义标签；邪爆巨像（BT_155t）的嘲讽也在它的定义里，本体没有行为。
    /// </summary>
    internal static class ScrapyardColossus
    {
        internal const int DbfId = 56819;
        internal const int FelcrackedDbfId = 59820;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 场满就不召唤（SummonTask 的 STOP 会堵死死亡结算的队列）。
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("BT_155t"))
            };
        }

        // 邪爆巨像（BT_155t）：白板，嘲讽在定义里。
        internal static void ConfigureFelcracked(Card card)
        {
            card.Implemented = true;
        }
    }
}
