using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 可交易的「在你交易此牌后」（"After you Trade this"）。规则出处（Hearthstone Wiki 的 Tradeable 页，
    /// 2026-12-13 下载原页读过）：备注「After trading, the player will draw the top card of their deck. This
    /// counts as a normal draw action. After drawing, the Tradeable card is placed into a random spot in the deck.
    /// Unlike most moving between zones effects, the card does not lose any enchantments when traded.」——交易先
    /// 抽替代牌、再把被交易的实体放回牌库的随机位置，实体带着身上的附魔走（引擎的交易动作
    /// <see cref="Tasks.PlayerTasks.TradeCardTask"/> 正是这么走：实体进牌库，附魔不摘）。所以「在你交易此牌后」
    /// 的那一下判在被交易的实体上：交易全部走完（支付、进牌库、抽替代牌、死亡与光环结算）之后，它跑自己的
    /// <see cref="Model.Card.AfterTradeTask"/>——这时它在牌库里，效果跟着实体走；任务以它为来源、它的控制者
    /// 为执行者。没有声明交易后任务的牌，交易时什么都不发生。
    /// <para>读法（页面没有明写的）：交易抽到的替代牌恰好是同一张卡的另一份时，它不是「被交易的那张」，
    /// 不跑交易后任务——备注只说了被交易的牌怎么走，替代牌是一次普通的抽牌。</para>
    /// </summary>
    internal static class TradeRules
    {
        /// <summary>
        /// 交易走完后的那一下：被交易的实体在牌库里跑自己的 Card.AfterTradeTask
        /// （任务的挂法同发射星舰时配件的 StarshipLaunchTask）。
        /// </summary>
        public static void AfterTrade(Game game, Controller controller, IPlayable traded)
        {
            ISimpleTask task = traded?.Card?.AfterTradeTask;
            if (task == null) return;
            game.Log(LogLevel.VERBOSE, BlockType.ACTION, "TradeRules",
                !game.Logging ? "" : $"{traded} was traded; its after-trade effect triggers.");
            game.TaskQueue.StartEvent();
            try
            {
                game.TaskQueue.Enqueue(task, controller, traded, null);
                game.ProcessTasks();
                game.DeathProcessingAndAuraUpdate();
            }
            finally { game.TaskQueue.EndEvent(); }
        }
    }
}
