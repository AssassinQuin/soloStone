// 开赛集结按友方死亡事件复活各费用随从，打出前检查场上空位。
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Rally
    {
        internal const int DbfId = 61947;

        [LeagueCard("YOP_009", 61947, Version = "c72ebe68c697")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    // 墓地还可能有弃掉的随从。复活只读实际死亡，入场触发产生的新死亡不加入本次候选。
                    var deaths = game.HistoryFacts.Query.FriendlyDeaths(controller.Id).ToArray();
                    for (int cost = 1; cost <= 3; cost++)
                    {
                        if (controller.BoardZone.IsFull) return;
                        var pool = deaths.Where(d => d.Definition.ReadDefinition().Cost == cost).ToArray();
                        if (pool.Length == 0) continue;
                        var dead = pool[game.Random.Next(pool.Length)];
                        game.OnRandomHappened(true);
                        ComplexTask.SummonRecordedDeath(controller, source, dead);
                    }
                })
            };
        }
    }
}
