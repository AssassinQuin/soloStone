// 超级凉爽（ETC_371e1）单卡行为文件：玩家级持续附魔，本局剩余时间里你的过载牌手牌费用减 1。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 102180）；本体因扎（ETC_371）的战吼挂它。
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>超级凉爽（ETC_371e1）：玩家级持续附魔，你的过载牌费用减 1（手牌光环，本局剩余时间）。</summary>
    internal static class SuperCool
    {
        [LeagueCard("ETC_371e1", 102180, Version = "ed1365e5726e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 光环挂在手牌：上场的瞬间就在手的所有过载牌一起降价，之后进手的也一样（引擎手牌光环口径）；
            // 没有失效条件——本局一直减，本体死了也在（Playerbound）。
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, new Effect(GameTag.COST, EffectOperator.SUB, 1)) {
                    Condition = SelfCondition.IsOverloadCard
                }
            };
        }
    }
}
