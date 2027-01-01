// 巨龙的蜡烛在抽到时施放，重新召唤蜡烛巨龙。
using SabberStoneCore.Actions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class WaxadredsCandle
    {
        [LeagueCard("DRG_036t", 55111, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.CASTSWHENDRAWN] = 1;
            card.Power = new Power {
                PowerTask = new SummonTask("DRG_036"),
                TopdeckTask = new CustomTask((game, controller, source, target, stack) => {
                    // 抽牌只负责移到暂离区，走施法流程才能入墓。满场时召唤失败也要补抽。
                    Generic.CastSpell(controller, game, (Spell)source, null, 0);
                    if (game.State == State.RUNNING && controller.Hero.Health > 0) Generic.Draw(controller);
                })
            };
        }
    }
}
