using SabberStoneCore.Enchants;
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 奔雷骏马（WW_440）：「嘲讽。亡语：从你的牌库中召唤一个元素和一只野兽。」嘲讽来自定义标签。
    /// 亡语按种族从牌库里各随机抽一张召唤上场（经引擎的 SummonBlock 入场）；某一族没有了就只召唤
    /// 另一族，两族都没有就空跑。召唤的是牌库里那个原实体，它自己的触发照发。
    /// </summary>
    internal static class Thunderbringer
    {
        internal const int DbfId = 102902;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 fe3c4091eaa3）。
        [LeagueCard("WW_440", 102902, Version = "fe3c4091eaa3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Create(
                    new CustomTask(SummonFromDeck(Race.ELEMENTAL)),
                    new CustomTask(SummonFromDeck(Race.BEAST)))
            };
        }

        private static Action<Game, Controller, IEntity, IPlayable, TaskStack> SummonFromDeck(Race race) =>
            (game, controller, source, target, stack) => {
                var pool = controller.DeckZone.Where(c => c is Minion && c.Card.IsRace(race)).ToArray();
                if (pool.Length == 0 || controller.BoardZone.IsFull) return;
                var minion = (Minion)pool[game.Random.Next(pool.Length)];
                controller.DeckZone.Remove(minion);
                Generic.SummonBlock(game, minion, -1, source);
            };
    }
}
