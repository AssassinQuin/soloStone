using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 圣礼骑士（BAR_873）：「战吼：抽一张神圣法术牌。」
    /// 抽牌走 EffectContext.DrawWhere：从牌库里随机抽一张符合条件的原实体，没有符合条件的就什么都不抽（不吃疲劳）。
    /// 「神圣法术」用引擎自己的判定（VeteranWarmedic.IsHoly：法术学派是神圣，或者是老定义里没有学派的那批神圣法术）。
    /// </summary>
    internal static class KnightOfAnointment
    {
        internal const int DbfId = 62924;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4e823c3ad92c）。
        [LeagueCard("BAR_873", 62924, Version = "4e823c3ad92c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = EffectContext.Task(ctx => {
                ctx.DrawWhere(VeteranWarmedic.IsHoly);
                return TaskState.COMPLETE;
            }) };
        }
    }
}
