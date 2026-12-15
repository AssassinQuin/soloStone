using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 散布消息（ETC_384，dbf 94225）：4 费的德鲁伊普通法术。卡表文本「抽两张牌。你的英雄每有一点攻击力，本牌的法力值
    /// 消耗便减少（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Spread the Word 页，2026-12-15 下载原页读过）：卡面「Draw 2 cards. Costs (1) less
    /// for each Attack your hero has.」；补丁记录只有一行「Patch 26.0.0.170824 (2023-04-04): Added.」，此后没有改动；
    /// 页面没有备注一节。
    /// 费用是自适应光环（AdaptiveCostEffect）挂在这张牌自己身上，只在手牌里生效：每读一次费用按「英雄当时的攻击力」
    /// 现算（Hero.AttackDamage 含武器和增益，和引擎其他读英雄攻击力的地方同一个通道）。「英雄攻击力」是对局计数之外
    /// 的现值，不设历史（ConsumesHistory 不开）。抽两张牌走引擎的 DrawTask，满手烧牌是引擎自己的规则。
    /// </summary>
    internal static class SpreadTheWord
    {
        internal const int DbfId = 94225;

        [LeagueCard("ETC_384", DbfId, Version = "fe9b1113cba5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                PowerTask = new DrawTask(2),
                Aura = new AdaptiveCostEffect(p => p.Controller.Hero.AttackDamage)
            };
        }
    }
}
