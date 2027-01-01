using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ScrapyardColossus
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 064d1e2f3c02）。
        [LeagueCard("BT_155", 56819, Version = "0430ede92846")]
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
    }
}
