using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 分裂星岩（GDB_331）：「亡语：召唤两个4/4的分裂块岩。」亡语链：分裂块岩（GDB_331t1）
    /// 「亡语：召唤两个2/2的分裂飞石」，分裂飞石（GDB_331t2）「亡语：召唤两个1/1的碎石」，
    /// 碎石（GDB_331t3）是白板。召唤走自定义小块，场满就停：能放几个放几个（SummonTask 场满
    /// 返回 STOP，会把死亡结算的队列堵死，亡语触发里不能用）。
    /// </summary>
    internal static partial class SplittingSpacerock
    {
        internal const int DbfId = 112029;

        private static Action<Game, Controller, IEntity, IPlayable, TaskStack> SummonPair(string tokenId) =>
            (game, controller, source, target, stack) => {
                for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
                {
                    var minion = Entity.FromCard(controller, Cards.FromId(tokenId),
                        new EntityData { [GameTag.ZONE] = (int)Zone.PLAY, [GameTag.DISPLAYED_CREATOR] = source.Id }) as Minion;
                    if (minion == null) return;
                    Generic.SummonBlock(game, minion, -1, source);
                }
            };
    }
}
