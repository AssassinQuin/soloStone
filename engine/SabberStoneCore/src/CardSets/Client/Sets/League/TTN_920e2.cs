// 冷却完毕（TTN_920e2）单卡行为文件：手牌费用光环减 2，打出第一张牌（本方）时撤掉，回合结束自动失效。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 97715，行带 TAG_ONE_TURN_EFFECT=338）；冷却液（TTN_920t5）施放时挂它。
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>冷却完毕（TTN_920e2）：手牌费用光环减 2；打出第一张牌（本方）时撤掉；
    /// 卡牌带 TAG_ONE_TURN_EFFECT（facts 行 338），回合结束引擎自动收走（本回合口径）。</summary>
    internal static class CooledDown
    {
        [LeagueCard("TTN_920e2", 97715, Version = "65620099eee9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, new Effect(GameTag.COST, EffectOperator.SUB, 2)),
                Trigger = new Trigger(TriggerType.PLAY_CARD) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            };
        }
    }
}
