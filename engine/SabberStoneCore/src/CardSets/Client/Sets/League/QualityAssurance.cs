using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 质量保证（TOY_605）：「抽两张嘲讽随从牌。」
    /// 用引擎现成的 EffectContext.DrawWhere：从牌库里带嘲讽的随从牌中随机抽一张，抽两次；
    /// 牌库里没有带嘲讽的随从了就停（不吃疲劳）。
    /// </summary>
    internal static class QualityAssurance
    {
        internal const int DbfId = 103441;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = EffectContext.Task(Draw) };
        }

        private static TaskState Draw(EffectContext ctx)
        {
            for (int i = 0; i < 2; i++)
                if (ctx.DrawWhere(p => p.Card.Type == CardType.MINION && p.Card[GameTag.TAUNT] != 0) == null) break;
            return TaskState.COMPLETE;
        }
    }
}
