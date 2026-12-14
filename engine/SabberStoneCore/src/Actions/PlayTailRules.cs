using System;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 普通战吼（PowerTask 不是 DecisionBattlecryTask 的）打出选择或挂起效果时，打出阶段的收尾
    /// （<see cref="Generic.FinishMinionPlay"/> 的打出后触发、<see cref="Generic.FinishCardPlay"/> 的
    /// 连击计数、腐化推进这些）等答案再跑，不隔着挂着的决定跑。决策战吼的出牌机制
    /// （Actions/DecisionBattlecry.cs）本来就有这道闸（PlayMinionCore 里提前返回）；法术走
    /// BeginDecisionSpell 也一样；这里把同一道闸补给普通战吼。
    /// 缘故（2026-12-14，大任务线牧师六局）：惬意的沃金（VAC_957）的战吼用 LeagueChoices.PickExisting
    /// 开出 GENERAL 选择，打出后的触发里追寻指归（SW_433）一段凑满的进度配方（一个 SuspendableTask，
    /// 要开「从你的牌库中发现」的选择）跟着跑，撞上还挂着的沃金选择，抛
    /// "Cannot start a suspendable effect over an existing choice"。LeagueChoices 自己的约定就是
    /// 「挂着期间没有别的效果会跑」。收尾押在控制器标签上（31010 段，克隆安全、不下发客户端），
    /// 答完（Game.Process 的 ChooseTask、TryAnswerCore 的新式决定两条路都会走到 Resume）没决定挂着了
    /// 就把收尾跑完。真实游戏里战吼（含它的发现）整体结算完才轮到打出后的触发；任务的进度也数在
    /// 打出完成上，所以换段、开发现都发生在收尾里，次序不变。
    /// </summary>
    internal static class PlayTailRules
    {
        /// <summary>收尾押着的随从（实体号）；目标、回声、打出费用记在旁边三个标签里。</summary>
        public const GameTag HeldPlaySource = (GameTag)31010;
        public const GameTag HeldPlayTarget = (GameTag)31011;
        public const GameTag HeldPlayEcho = (GameTag)31012;
        public const GameTag HeldPlayCost = (GameTag)31013;

        public static bool IsInternalTag(GameTag tag) => (int)tag >= 31010 && (int)tag <= 31013;

        /// <summary>一个打出动作被押下了收尾（战吼阶段结束时还有决定挂着）。</summary>
        public static bool Holds(Controller c) => c[HeldPlaySource] != 0;

        /// <summary>战吼阶段结束还挂着决定：收尾押下，返回真（调用方就此收住，不跑收尾）。
        /// 回声和实付费用在打出的外层才看得见，由 NoteTail 补记。</summary>
        internal static bool Hold(Controller c, IEntity source, IPlayable target)
        {
            if (!c.Game.DecisionPending) return false;
            c[HeldPlaySource] = source.Id;
            c[HeldPlayTarget] = target?.Id ?? 0;
            c[HeldPlayEcho] = 0;
            c[HeldPlayCost] = -1;
            return true;
        }

        /// <summary>打出的外层补记回声和实付费用（FinishCardPlay 恢复时要原样传回去）。</summary>
        internal static void NoteTail(Controller c, bool echo, int playedCost)
        {
            if (!Holds(c)) return;
            c[HeldPlayEcho] = echo ? 1 : 0;
            c[HeldPlayCost] = playedCost;
        }

        /// <summary>押着的收尾没决定挡着了：把打出后的触发和 FinishCardPlay 跑完。
        /// 收尾的触发自己再开出选择是正常的（任务一段凑满就地开发现）——那之后来的回答再走一遍这里。</summary>
        internal static void Resume(Game game)
        {
            if (game.DecisionPending) return;
            foreach (var c in new[] { game.Player1, game.Player2 })
            {
                if (c[HeldPlaySource] == 0) continue;
                var minion = game.IdEntityDic.TryGetValue(c[HeldPlaySource], out var entity) ? entity as Minion : null;
                var target = c[HeldPlayTarget] != 0 && game.IdEntityDic.TryGetValue(c[HeldPlayTarget], out var tEntity)
                    ? tEntity as IPlayable : null;
                bool echo = c[HeldPlayEcho] != 0;
                int cost = c[HeldPlayCost];
                c[HeldPlaySource] = c[HeldPlayTarget] = c[HeldPlayEcho] = 0;
                c[HeldPlayCost] = 0;
                if (minion == null || game.State == State.COMPLETE) continue;
                game.CurrentEventData = new EventMetaData(minion, target);
                Generic.FinishMinionPlay(c, game, minion);
                Generic.FinishCardPlay(c, minion, echo, cost);
            }
        }

        /// <summary>只清标签不跑收尾：评估副本、终局这些不收尾的场合用。</summary>
        internal static void Clear(Controller c) =>
            c[HeldPlaySource] = c[HeldPlayTarget] = c[HeldPlayEcho] = 0;
    }
}
