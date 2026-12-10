using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 威猛银翼巨龙（WW_344）：「圣盾。亡语：抽一张神圣法术牌。」圣盾来自卡表。
    /// 亡语抽牌走 EffectContext.DrawWhere：牌库里随机一张神圣法术的原实体（VeteranWarmedic.IsHoly），没有就什么都不抽。
    /// </summary>
    internal static class HiHoSilverwing
    {
        internal const int DbfId = 100284;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { DeathrattleTask = EffectContext.Task(ctx => {
                ctx.DrawWhere(VeteranWarmedic.IsHoly);
                return TaskState.COMPLETE;
            }) };
        }
    }
}
