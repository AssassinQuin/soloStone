using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 抱石伙伴（VAC_950，dbf 107892）：7 费 6/7 的德鲁伊普通元素随从，突袭、嘲讽都在定义标签里。
    /// 卡表文本「如果你拥有至少十个法力水晶，则法力值消耗为（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Bouldering Buddy 页，2026-12-19 下载原页读过）：页面没有备注一节，
    /// 补丁记录只有 30.0.0.203120（2024-07-16）「Added.」；Wiki tags 有 Set cost、In-hand effect、Ongoing effect
    /// ——是手牌里的持续费用效果。法力水晶数按法力渴求（Manathirst）同一条规则（2026-12-12 查过 Wiki 的
    /// Manathirst 页）：永久水晶才算、临时法力不算、被锁住的（过载的）也算，就是 Controller.BaseMana；
    /// 「Costs (1)」是设成 1，不是减 6。费用是手牌里的自适应费用光环（AdaptiveCostEffect SET，光鳐同一条路，
    /// 条件每次读费用时现判——法力水晶数变了费用跟着变）。
    /// </summary>
    internal static class BoulderingBuddy
    {
        internal const int DbfId = 107892;

        [LeagueCard("VAC_950", DbfId, Version = "68d30a5208d3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET,
                    new SelfCondition(p => p.Controller.BaseMana >= 10)),
            };
        }
    }
}
