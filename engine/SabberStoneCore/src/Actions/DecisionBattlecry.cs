using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    public static partial class Generic
    {
        // Internal controller/entity tags are clone-safe and never sent to the native client.
        private const GameTag DecisionSource = (GameTag)(31001);
        private const GameTag DecisionTarget = (GameTag)(31002);
        private const GameTag DecisionRemaining = (GameTag)(31003);
        private const GameTag DecisionDefinition = (GameTag)(31004);
        private const GameTag DecisionEcho = (GameTag)(31005);
        internal const GameTag AutomaticDecisionTag = (GameTag)31007;
        public const GameTag PrivateDecisionOfferTag = (GameTag)(31006);
        // 31008 is live Outcast state; 31009 is reserved for future secret-pick proxies; 31010-31013 are PlayTailRules' held play tail.
        public static bool IsDecisionInternalTag(GameTag tag) => (int)tag >= 31001 && (int)tag <= 31013
            || InfinityRules.IsInternalTag(tag) || tag == ImbueRules.UndeadPlayedTurn || RepeatRules.IsInternalTag(tag) || TurnQueueRules.IsInternalTag(tag) || AutoPlayRules.IsInternalTag(tag);
        internal static bool IsDecisionRecipe(Controller c) => HasDecisionPlay(c) || HasDecisionSpell(c) || c[AutomaticDecisionTag] != 0 || LocationRules.HasPending(c);
        internal static bool HasDecisionPlay(Controller controller) => controller[DecisionSource] != 0;

        /// <summary>A decision play is pending, nothing suspends behind it, and a choice is open: the choice its own run left.</summary>
        private static bool WaitsForChoice(Game game) => !game.Resolution.HasSuspendedEffect
            && (game.Player1.Choice != null || game.Player2.Choice != null);

        // 战吼的一次运行留下了一个后面没有挂起效果的选择（它打出了一张带普通发现的法术，鲍勃选中「刷新酒馆」时就是这样）：
        // 余下的运行等那个选择答完。引擎一次只开一个选择。战吼页和鲍勃页都没有写这种情况；「第二次运行排在第一次运行
        // 打出的法术之后」是读法，记在追踪表第 9 节。2026-12-13 的冒烟局：战吼触发两次，第二次运行想隔着绝技的发现再开一个
        // 选择，抛出 "Cannot start a suspendable effect over an existing choice"。
        private static void BeginDecisionPlay(Controller c, IPlayable source, ICharacter target, DecisionBattlecryTask task)
        {
            if (HasDecisionPlay(c)) throw new InvalidOperationException("A decision play is already pending.");
            c[DecisionSource] = source.Id;
            c[DecisionTarget] = target?.Id ?? 0;
            c[DecisionDefinition] = source.Card.AssetId;
            PayloadRules.CaptureGeneratedDecision(c, source.Card);
            c[DecisionRemaining] = ((c.ExtraBattlecry || CardSets.Client.Sets.MugZee.DoubleBattlecry(source)) && (source is not Minion m || m.HasBattleCry) || DarkGifts.DoublesBattlecry(source)
                || source.Combo && c.IsComboActive && c.ControllerAuraEffects[GameTag.EXTRA_MINION_BATTLECRIES_BASE] == 1) ? 2 : 1;
            OverloadBlock(c, source, c.Game.History);
            RunDecisionBattlecries(c, task);
            if (!c.Game.Resolution.HasSuspendedEffect && !WaitsForChoice(c.Game))
            {
                CancelDecisionPlay(c);
                FinishDecisionPlay(c,source);
            }
        }

        /// <summary>
        /// Called after an action was processed: a decision play that waits for the choice its own run left open goes on once that
        /// choice has been answered (<see cref="WaitsForChoice"/>). Nothing else reaches a pending play with no suspended effect
        /// and no open choice.
        /// </summary>
        internal static void ResumeAfterChoice(Game game)
        {
            if (game.State != State.RUNNING || game.Resolution.HasSuspendedEffect || WaitsForChoice(game)) return;
            foreach (var c in new[] { game.Player1, game.Player2 })
                if (HasDecisionPlay(c))
                {
                    RestoreDecisionPlayEvent(c);
                    ResumeDecisionPlay(c);
                }
        }

        private static void FinishDecisionPlay(Controller c,IPlayable source)
        {
            if (source is Minion minion) FinishMinionPlay(c,c.Game,minion);
            else if (source is Hero hero) FinishHeroPlay(c,c.Game,hero);
            else if (source is Weapon weapon) FinishWeaponPlay(c,c.Game,weapon);
            else throw new InvalidOperationException("Unsupported decision Battlecry source.");
        }

        private static void RunDecisionBattlecries(Controller c, DecisionBattlecryTask task)
        {
            var game = c.Game;
            var source = game.IdEntityDic[c[DecisionSource]];
            var target = c[DecisionTarget] == 0 ? null : game.IdEntityDic[c[DecisionTarget]];
            while (c[DecisionRemaining] > 0)
            {
                c[DecisionRemaining]--;
                if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER, source.Id, "", -1, target?.Id ?? 0));
                if (game.History && target != null) game.PowerHistory.TargetRange(new[] { target.Id });
                task.Recipe.Process(game, c, source, target);
                if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
                game.ProcessTasks();
                if (game.Resolution.HasSuspendedEffect) return;
                if (WaitsForChoice(game)) return;
            }
        }

        internal static void RestoreDecisionPlayEvent(Controller c)
        {
            if (!HasDecisionPlay(c)) return;
            var game = c.Game;
            game.CurrentEventData = new EventMetaData(game.IdEntityDic[c[DecisionSource]],
                c[DecisionTarget] == 0 ? null : game.IdEntityDic[c[DecisionTarget]]);
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER, c[DecisionSource], "", -1, 0));
            if (game.History && c[DecisionTarget] != 0) game.PowerHistory.TargetRange(new[] { c[DecisionTarget] });
        }

        internal static void ResumeDecisionPlay(Controller c)
        {
            if (!HasDecisionPlay(c)) return;
            var game = c.Game;
            // Resolve branch reactions before the next activation rebuilds its offers, without ending the Battlecry phase.
            game.ProcessTasks();
            if (game.Resolution.HasSuspendedEffect || WaitsForChoice(game))
            {
                if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
                game.CurrentEventData = null;
                return;
            }
            // Minion/hero plays share this continuation; spells use DecisionCompletion.
            var source = game.IdEntityDic[c[DecisionSource]];
            bool echo = c[DecisionEcho] != 0;
            var task = (DecisionBattlecryTask)PayloadRules.DecisionDefinition(c, c[DecisionDefinition]).Power.PowerTask;
            RunDecisionBattlecries(c, task);
            if (!game.Resolution.HasSuspendedEffect && !WaitsForChoice(game))
            {
                CancelDecisionPlay(c);
                FinishDecisionPlay(c,source);
                // FinishCardPlay closes the continuation block exactly as it closes the initial PLAY.
                FinishCardPlay(c, source, echo);
            }
            else
            {
                if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
                game.CurrentEventData = null;
            }
        }

        internal static void ValidateDecisionPlay(Game game)
        {
            foreach (var c in new[] { game.Player1, game.Player2 })
            {
                if (!HasDecisionPlay(c)) continue;
                if (!game.IdEntityDic.ContainsKey(c[DecisionSource]) || c[DecisionRemaining] < 0 || c[DecisionRemaining] > 1 ||
                    !(PayloadRules.DecisionDefinition(c, c[DecisionDefinition])?.Power?.PowerTask is DecisionBattlecryTask recipe))
                    throw new System.Runtime.Serialization.SerializationException("Invalid decision battlecry continuation.");
                // A play that waits for the choice its own run left open has no frame of its own (WaitsForChoice).
                if (WaitsForChoice(game)) continue;
                if (DarkGifts.RecipeSource(game, c.Choice?.SourceId ?? 0) != c[DecisionSource] ||
                    game.Resolution.EffectFrames.First().RecipeKey != recipe.Recipe.RecipeKey)
                    throw new System.Runtime.Serialization.SerializationException("Invalid decision battlecry continuation.");
            }
        }

        /// <summary>Detached evaluation copies only: forget the in-flight play cursors without touching entities.</summary>
        internal static void ClearDecisionPlay(params Controller[] controllers)
        {
            foreach (var c in controllers)
                c[DecisionSource] = c[DecisionTarget] = c[DecisionRemaining] = c[DecisionDefinition] = c[DecisionEcho] = c[AutomaticDecisionTag] = 0;
        }

        internal static void CancelDecisionPlay(Controller c)
        {
            if (!HasDecisionPlay(c)) return;
            OutcastRules.Clear(c.Game.IdEntityDic[c[DecisionSource]]);
            PayloadRules.ClearGeneratedDecision(c);
            c[DecisionSource] = c[DecisionTarget] = c[DecisionRemaining] = c[DecisionDefinition] = c[DecisionEcho] = 0;
        }
    }
}
