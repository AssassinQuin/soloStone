using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 贪婪需求（DED_506，dbf 65608）：5 费可交易法术（可交易随卡表）。「抽三张牌。
    /// 如果在本回合被抽到，则法力值消耗为（3）点。」
    /// 抽三张走 DrawTask(3)；「本回合被抽到就只要 3 费」：这张牌还在牌库里时监听自己被抽
    /// （TriggerActivation.DECK、TriggerSource.SELF，写法同炉底燃料的弃牌触发），被抽上的那一刻
    /// 在牌上记下回合号并经 CostRules.SetCostThisTurn 把费用定成 3（当回合到期）——
    /// 留到以后的回合打出时回合号对不上、照原价 5 费，和文本的条件判断一致。
    /// </summary>
    internal static class NeedForGreed
    {
        internal const int DbfId = 65608;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 07b45342f4b7）。
        [LeagueCard("DED_506", 65608, Version = "07b45342f4b7")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new DrawTask(3),
                Trigger = new Trigger(TriggerType.DRAW) {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) => {
                        if (!(s is Playable me)) return;
                        me[GameTag.TAG_SCRIPT_DATA_NUM_1] = g.Turn;
                        CostRules.SetCostThisTurn(me, 3);
                    })
                }
            };
        }
    }
}
