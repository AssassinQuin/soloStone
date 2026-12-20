using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 石炉守备官（AV_343）：「战吼：抽一张法力值消耗小于或等于（3）点的法术牌。在本回合中，其法力值消耗为（0）点。」
    /// 抽牌走 EffectContext.DrawWhere：牌库里当前费用不超过 3 的法术里随机抽一张原实体，没有就什么都不抽。
    /// 抽上来的这一回合费用变成 0（CostRules.SetCostThisTurn：引擎的「本回合费用」修饰，回合结束失效）。
    /// 抽到时手牌已满被烧掉的不加修饰。
    /// </summary>
    internal static class StonehearthVindicator
    {
        internal const int DbfId = 70265;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 86a969eb1eb5）。
        [LeagueCard("AV_343", 70265, Version = "86a969eb1eb5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = EffectContext.Task(ctx => {
                var drawn = ctx.DrawWhere(p => p is Spell && p.Cost <= 3);
                if (drawn != null) Actions.CostRules.SetCostThisTurn((Playable)drawn, 0);
                return TaskState.COMPLETE;
            }) };
        }
    }
}
