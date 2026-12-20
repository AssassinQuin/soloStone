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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8556496df57e）。
        [LeagueCard("WW_344", 100284, Version = "8556496df57e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = EffectContext.Task(ctx => {
                ctx.DrawWhere(VeteranWarmedic.IsHoly);
                return TaskState.COMPLETE;
            }) };
        }
    }
}
