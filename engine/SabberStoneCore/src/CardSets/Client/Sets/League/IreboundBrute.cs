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
    /// 怒缚蛮兵（SW_037，dbf 64373）：7 费嘲讽随从（嘲讽随卡表）。
    /// 「在本回合中每抽一张牌，本牌的法力值消耗便减少（1）点。」
    /// 手里时监听己方抽牌（TriggerActivation.HAND），每抽一张经 CostRules.AddModifier
    /// 挂一个当回合到期的 -1 费用修正（expiryTurn = 当前回合，回合一过就作废），
    /// 所以费用跟着“本回合抽了几张”走、下回合回到原价。它自己被抽上来的那一下不计
    /// （触发器在进手后才开始听）。
    /// </summary>
    internal static class IreboundBrute
    {
        internal const int DbfId = 64373;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d761b75a4f34）。
        [LeagueCard("SW_037", 64373, Version = "d761b75a4f34")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.DRAW) {
                TriggerActivation = TriggerActivation.HAND,
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((g, c, s, t, k) => {
                    if (s is Playable me) CostRules.AddModifier(me, EffectOperator.SUB, 1, g.Turn);
                })
            } };
        }
    }
}
