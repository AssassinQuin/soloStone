using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 行骗（DMF_515）：「抽一张法术牌。连击：并抽一张随从牌。」
    /// 「抽一张法术牌」是从牌库里随机抽一张法术（EffectContext.DrawWhere，和「抽一张法术牌」这类效果同一个办法）；
    /// 牌库里没有这一类牌就什么都不抽，也不吃疲劳。连击任务代替普通任务，所以连击的那一份是「法术、随从」两步。
    /// </summary>
    internal static class Swindle
    {
        internal const int DbfId = 61159;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 421438d9958a）。
        [LeagueCard("DMF_515", 61159, Version = "421438d9958a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = DrawOf(CardType.SPELL),
                ComboTask = StateTaskList.Chain(DrawOf(CardType.SPELL), DrawOf(CardType.MINION))
            };
        }

        // 从牌库随机抽一张 type 类的牌；抽到手牌满被烧掉也算抽过。
        private static ISimpleTask DrawOf(CardType type) => new CustomTask((game, controller, source, target, stack) => {
            new EffectContext(game, controller.Id, source.Id, target?.Id, stack).DrawWhere(p => p.Card.Type == type);
        });
    }
}
