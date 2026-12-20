using System.Collections.Generic;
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
    /// 简略情报（SW_405）：「抽一张法力值消耗小于或等于（4）点的亡语牌。触发其亡语。」
    /// 从牌库里随机抽一张带亡语的牌，费用（现在的费用）不超过 4（EffectContext.DrawWhere）；牌库里没有这样的牌就什么都不做，
    /// 也不吃疲劳。抽到后在手里触发它的亡语（ActivateDeathrattleTask：不在战场上的亡语，牌留在手里）。
    /// </summary>
    internal static class SketchyInformation
    {
        internal const int DbfId = 63955;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 73e409d726aa）。
        [LeagueCard("SW_405", 63955, Version = "73e409d726aa")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                IPlayable drawn = new EffectContext(game, controller.Id, source.Id, target?.Id, stack)
                    .DrawWhere(p => p.Card[GameTag.DEATHRATTLE] != 0 && p.Cost <= 4);
                if (drawn == null) return;
                var drawnStack = new TaskStack { Playables = new List<IPlayable> { drawn } };
                new ActivateDeathrattleTask(EntityType.STACK).Process(game, controller, source, drawn, drawnStack);
            }) };
        }
    }
}
