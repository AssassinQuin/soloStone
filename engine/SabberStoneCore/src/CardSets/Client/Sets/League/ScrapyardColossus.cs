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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 064d1e2f3c02）。
        [LeagueCard("BT_155", 56819, Version = "064d1e2f3c02")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 场满就不召唤（SummonTask 的 STOP 会堵死死亡结算的队列）。
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("BT_155t"))
            };
        }

        // 邪爆巨像（BT_155t）：白板，嘲讽在定义里。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 75a71cf64209）。
        [LeagueCard("BT_155t", 59820, Version = "75a71cf64209")]
        internal static void ConfigureFelcracked(Card card)
        {
            card.Implemented = true;
        }
    }
}
