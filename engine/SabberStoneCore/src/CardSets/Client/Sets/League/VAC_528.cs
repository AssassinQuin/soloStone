using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 自助大餐（VAC_528）：「抽取三张不同类型的随从牌。」
    /// 用引擎现成的 EffectContext.DrawWhere：从牌库里随从牌中随机抽一张符合条件的，没有符合的就停（不吃疲劳）。
    /// 抽到的那张有几个种族，之后几抽就都避开哪几个：双种族的随从（比如火成熔岩吞食者是元素兼野兽）
    /// 两个种族都算“已经抽过的类型”。没有种族的随从不占任何类型。
    /// 文本和能查到的资料（卡牌维基）都没有说双种族和没有种族时怎么算，这一条是按文本的字面意思定的。
    /// </summary>
    internal static class AllYouCanEat
    {
        internal const int DbfId = 106382;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1212643c1ccc）。
        [LeagueCard("VAC_528", 106382, Version = "1212643c1ccc")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = EffectContext.Task(Draw) };
        }

        private static TaskState Draw(EffectContext ctx)
        {
            var drawnTypes = new HashSet<Race>();
            for (int i = 0; i < 3; i++)
            {
                var drawn = ctx.DrawWhere(p => p.Card.Type == CardType.MINION && !p.Card.Races.Any(drawnTypes.Contains));
                if (drawn == null) break;
                foreach (var race in drawn.Card.Races) drawnTypes.Add(race);
            }
            return TaskState.COMPLETE;
        }
    }
}
