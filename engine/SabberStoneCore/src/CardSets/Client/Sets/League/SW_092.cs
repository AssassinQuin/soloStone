// 安纳塞隆（SW_092）在光环结算后重算费用时按当前手牌上限判断是否满手。
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Anetheron
    {
        [LeagueCard("SW_092", 64903, Version = "b7d589d64f5c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(_ => 1, EffectOperator.SET,
                    new SelfCondition(source => source.Controller.HandZone.IsFull))
            };
        }
    }
}
