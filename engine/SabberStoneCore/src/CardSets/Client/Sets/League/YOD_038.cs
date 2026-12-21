using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 天空上将库拉格（YOD_038，dbf 56307）：4 费 2/3 的中立传说海盗随从，卡表文本
    /// 「嘲讽，战吼：如果你在本局对战中使用过任务，则召唤一只4/2并具有突袭的鹦鹉。」
    /// 嘲讽来自定义标签；「使用过任务」读引擎的 QuestRules.HasPlayedQuest；满足时召唤鲨鱼饵 YOD_038t（4/2 突袭）。
    /// </summary>
    internal static class SkyGenralKragg
    {
        internal const int DbfId = 56307;

        [LeagueCard("YOD_038", DbfId, Version = "0c4bcaae610a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Conditional(
                    new SelfCondition(me => QuestRules.HasPlayedQuest(me.Controller)),
                    new SummonTask("YOD_038t"))
            };
        }
    }
}
