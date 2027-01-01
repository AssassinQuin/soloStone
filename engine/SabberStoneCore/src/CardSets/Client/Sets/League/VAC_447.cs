// 恐惧的逃亡者（VAC_447）：6 费 6/6 中立随从，「如果本随从不在 你的套牌中，则拥有冲锋」。
// 挂钩点：Power.Aura 的自身光环（AuraType.SELF + Effects.Charge），条件用 SelfCondition.IsNotStartInDeck
// （UNG_028 同款判据：开局在套牌/起手里的实体 Id ≤ 初始牌库数 + 7，中途生成的实体 Id 更大）。
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 恐惧的逃亡者（VAC_447，dbf 108612）：6 费 6/6 中立史诗随从，「如果本随从不在 你的套牌中，则拥有冲锋」。
    /// 规则出处：wiki 缓存（private/wiki-cache/VAC_447.txt）只有 infobox——Deck-related、Ongoing effect、
    /// Charge-granting；页面无 Rulings，按卡面文本实现：条件在实体诞生时就定了（开局在套牌/起手里的
    /// 那张没有冲锋；直接上场、从手里临时生成的、衍生的那批都有冲锋），引擎没有「返回套牌重洗会刷新」
    /// 的口径，Id 不随移动变化。
    /// </summary>
    internal static class DreadDeserter
    {
        [LeagueCard("VAC_447", 108612, Version = "cb2f64cda35c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Aura = new Aura(AuraType.SELF, Effects.Charge) { Condition = SelfCondition.IsNotStartInDeck }
            };
        }
    }
}
