using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 阿努巴拉克（WON_076，dbf 102612）：8 费 8/4 的盗贼传说亡灵随从。卡表文本
    /// 「亡语：召唤一个4/4并具有“亡语：召唤阿努巴拉克”的蛛魔。」
    /// 规则出处（Hearthstone Wiki 的 Anub'arak (Caverns of Time) 页，2026-12-19 下载原页读过）：页面没有
    /// 备注一节，补丁记录只有 27.2.0.183876（2023-08-22）「Added.」（同期 AT_036 的卡面被改成同一句话，
    /// 这张是那一版的独立印刷；引擎自带文件里的 AT_036 还是旧文本「回手」的亡语，不动它）。
    /// 亡语召唤落在本体死掉的位置（SummonSide.DEATHRATTLE，被诅咒的流浪者同一条路）；亡语在随从移出战场
    /// 之后结算，腾出的位置正好给蛛魔；满场时召唤不下就不召唤（SummonTask 场满返回 STOP，包一层条件）。
    /// 蛛魔（WON_076t，dbf 102751）：4 费 4/4 亡灵，亡语「召唤阿努巴拉克」——文本点名的是这张卡本身，
    /// 按定义召唤一个全新的阿努巴拉克（文本不是「原样回去」，变身/加成过的本体死了召唤的也是白板 8/4），
    /// 同样落在死掉的位置、同样包满场条件。
    /// </summary>
    internal static class Anubarak
    {
        internal const int DbfId = 102612;
        internal const int NerubianDbfId = 102751;
        internal const string NerubianId = "WON_076t";

        [LeagueCard("WON_076", DbfId, Version = "5063fccb5b75")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask(NerubianId, SummonSide.DEATHRATTLE)),
            };
        }

        [LeagueCard("WON_076t", NerubianDbfId, Version = "fb05059c15f5")]
        internal static void ConfigureNerubian(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("WON_076", SummonSide.DEATHRATTLE)),
            };
        }
    }
}
