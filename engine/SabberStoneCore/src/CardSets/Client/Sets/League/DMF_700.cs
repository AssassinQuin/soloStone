using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 异变轮转（DMF_700，dbf 61222）：1 费的萨满普通法术。
    /// 卡表文本「随机将所有随从变形成为法力值消耗相同的随从。」
    /// 规则出处（Hearthstone Wiki 的 Revolve 页，2026-12-20 下载原页读过）：卡面「Transform all minions into
    /// random ones with the same Cost.」；页面没有备注一节，改动记录只有 19.0 添加卡牌。
    /// 「所有随从」= 两边的板都变（全场随从）；每个随从独立地从引擎的同费随从池
    /// （MatchRandomPool.MinionsOfCost，衰变飞弹同一条路）里随机挑一张变过去，可以变出重复的卡。
    /// 费用按「当前费用」：实体自己的 Cost（吃费用光环与费用附魔）——PITFALLS 批 05 的裁定（炉石的变形按
    /// 当前费用算，不是卡面费用；该批的 Devolving Missiles 当时写错了一次）。
    /// 没有同费随从牌可用（池空）时这一个随从不变。变形走引擎的 TransformTask（ctx.Transform），
    /// 移动与 attached 记账都在引擎的任务里。
    /// </summary>
    internal static class Revolve
    {
        internal const int DbfId = 61222;

        [LeagueCard("DMF_700", DbfId, Version = "d44aafb415c3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask(TransformAll) };
        }

        private static void TransformAll(SabberStoneCore.Model.Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            // 先拍快照：前面的变形不改后面的选择对象。
            var board = controller.BoardZone.ToArray()
                .Concat(controller.Opponent.BoardZone.ToArray())
                .Where(m => !m.ToBeDestroyed)
                .ToArray();
            var ctx = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
            foreach (var minion in board)
            {
                int cost = minion.Cost;
                if (!MatchRandomPool.For(game).TryMinionsOfCost(cost, out var pool) || pool.Count == 0) continue;
                Card replacement = pool[game.Random.Next(pool.Count)];
                game.OnRandomHappened(board.Length > 1 || pool.Count > 1);
                ctx.Transform(minion.Id, replacement.Id);
            }
        }
    }
}
