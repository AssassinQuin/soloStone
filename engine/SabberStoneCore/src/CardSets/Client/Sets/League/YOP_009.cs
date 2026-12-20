using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 开赛集结（YOP_009）：「复活法力值消耗为（1），（2），（3）的友方随从 各一个。」
    /// 按费用 1、2、3 从墓地里各随机挑一个本方死过的随随从，用引擎的复制入场
    /// （Generic.Copy，照假面狂欢者的写法）：复活的是新的一具身体，墓地里的原体不动——
    /// 引擎的死亡批次还押着墓地里的实体，把它们直接拽出来会弄坏没清完的死亡结算。
    /// 某一档没有死过的随从就跳过那一档；场满了放不进去的不再补。
    /// 近似：复制带走死时的攻血/关键词（照 Copy 的拷贝口径），亡语也在（随实体复制）。
    /// </summary>
    internal static class Rally
    {
        internal const int DbfId = 61947;

        private static readonly int[] Costs = { 1, 2, 3 };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 23612fc16618）。
        [LeagueCard("YOP_009", 61947, Version = "23612fc16618")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    var graveyard = controller.GraveyardZone.OfType<Minion>()
                        .Where(m => m.Card.Type == CardType.MINION).ToArray();
                    foreach (int cost in Costs)
                    {
                        if (controller.BoardZone.IsFull) return;
                        var pool = graveyard.Where(m => m.Card.Cost == cost).ToArray();
                        if (pool.Length == 0) continue;
                        var dead = pool[game.Random.Next(pool.Length)];
                        game.OnRandomHappened(true);
                        Generic.Copy(controller, (IPlayable)source, dead, Zone.PLAY);
                    }
                })
            };
        }
    }
}
