using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Events;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Model.Rewind
{
    /// <summary>R1–R10 policy. Snapshot/replay mechanics stay independent of individual card effects.</summary>
    public static class RewindRules
    {
        public static long SkippedNonQuiescentBoundaries { get; private set; }
        // 倒带续接种类由卡侧声明（卡在自己的注册文件里申报，引擎不点卡牌 ID）：
        // - DeclareChain：多形态倒带链卡（Mister Clocksworth TIME_038 一类；客户端数据把 TIME_038 -> t1 -> t2 -> t3
        //   链成依次变身的形态）申报整条链；预算 = 形态数 - 1，倒带后变成链上的下一形态（REWIND 沿用新形态的定义值）。
        //   TIME_038 一族应在 TIME_TRAVEL/Morchie.cs（MisterClocksworth.Configure）申报。
        // - DeclareConsume：倒带一次就定型的卡（TIME_EVENT_999 类）申报「原形态 -> 定型形态」；倒带（含
        //   END_036e「两边都留下」的效果复读）把卡变成定型形态并清掉 REWIND，定型形态视为不可再倒带。
        //   TIME_EVENT_999 一族应在 EVENT/SandsOfTime.cs 申报。
        // - DeclareKeepBoth：带「倒带时两边都留下」的附魔卡（END_036e）在卡自己的注册里申报。
        // - DeclareRewindOffer：倒带选择的两张选项牌（TIME_000tb 倒带 / TIME_000ta 保留）由
        //   TIME_TRAVEL/TimeTravelCards.cs（ConfigureRewindDependency）申报。
        // 未申报时一律按普通倒带卡走：预算 1、不变身、定型形态判定为否——即旧 id 判别的 else 分支。
        private static readonly System.Collections.Generic.Dictionary<string, string[]> Chains = new System.Collections.Generic.Dictionary<string, string[]>();
        private static readonly System.Collections.Generic.Dictionary<string, string> Consumes = new System.Collections.Generic.Dictionary<string, string>();
        private static readonly System.Collections.Generic.HashSet<string> KeepBoth = new System.Collections.Generic.HashSet<string>();
        private static Card _rewindOffer, _keepOffer;

        /// <summary>卡侧申报：多形态倒带链，预算 = 形态数 - 1。</summary>
        public static void DeclareChain(params string[] forms)
        {
            if (forms == null || forms.Length < 2) throw new ArgumentException("Rewind chain needs at least two forms.", nameof(forms));
            foreach (var form in forms)
            {
                if (Consumes.ContainsKey(form) || Consumes.ContainsValue(form)) throw new InvalidOperationException($"Card {form} is declared as both a rewind chain and a consuming rewind.");
                Chains[form] = forms;
            }
        }

        /// <summary>卡侧申报：倒带（含效果复读）一次即定型为 spent 形态，定型形态不可再倒带。</summary>
        public static void DeclareConsume(string id, string spent)
        {
            if (Chains.ContainsKey(id) || Chains.ContainsKey(spent)) throw new InvalidOperationException($"Card {id} -> {spent} overlaps a declared rewind chain.");
            Consumes[id] = spent;
        }

        /// <summary>卡侧申报：这张附魔在身上时，倒带选择可选「两边都留下」（效果复读）。</summary>
        public static void DeclareKeepBoth(Card enchantment)
        {
            if (enchantment == null) throw new ArgumentNullException(nameof(enchantment));
            KeepBoth.Add(enchantment.Id);
        }

        /// <summary>卡侧申报：倒带选择的两张选项牌（先倒带形态、后保留形态）。</summary>
        public static void DeclareRewindOffer(string rewindId, string keepId)
        {
            var rewind = Cards.FromId(rewindId); var keep = Cards.FromId(keepId);
            if (rewind == null || keep == null) throw new ArgumentException($"Unknown rewind offer card id: {rewindId} / {keepId}.");
            if (_rewindOffer != null && _rewindOffer != rewind || _keepOffer != null && _keepOffer != keep)
                throw new InvalidOperationException("Rewind offer cards were declared twice with different ids.");
            _rewindOffer = rewind; _keepOffer = keep;
        }

        private static int Budget(string id) => Chains.TryGetValue(id, out var forms) ? forms.Length - 1 : 1;
        private static Card RewindOffer(bool rewind)
        {
            var card = rewind ? _rewindOffer : _keepOffer;
            if (card == null) throw new InvalidOperationException("Rewind offer cards are not declared: TIME_TRAVEL registration must call RewindRules.DeclareRewindOffer.");
            return card;
        }
        private static bool IsSpentForm(string id) => Consumes.ContainsValue(id) ||
            Chains.TryGetValue(id, out var forms) && Array.IndexOf(forms, id) == forms.Length - 1;

        private static bool HeroPowerLegal(Game game, IPlayable source, int targetId, int chooseOne)
        {
            if (!(source is HeroPower power) || !game.CurrentPlayer.HeroPowers.Contains(power) ||
                power.IsPassiveHeroPower || ImbueRules.IsPassivePower(power.Card) || !power.IsPlayable) return false;
            IPlayable target = null;
            if (targetId != 0 && (!game.IdEntityDic.TryGetValue(targetId, out target) || !(target is ICharacter))) return false;
            return power.IsValidPlayTarget(target as ICharacter) &&
                (power.ChooseOne ? chooseOne > 0 && chooseOne <= (power.ChooseOnePlayables?.Length ?? 0) : chooseOne == 0);
        }

        public static bool WouldBegin(Game game, PlayerTask task)
        {
            if (game.RewindDisabled || game.Rewind != null || game.State != State.RUNNING ||
                game.Step != Step.MAIN_ACTION || game.Player1.Choice != null || game.Player2.Choice != null ||
                task?.Controller?.Id != game.CurrentPlayer.Id) return false;
            if (task is HeroPowerTask)
            {
                var power = task.Source as HeroPower ?? game.CurrentPlayer.Hero.HeroPower;
                return power.GetNativeGameTag(GameTag.REWIND) == 1 &&
                    HeroPowerLegal(game, power, task.ActionTarget?.Id ?? 0, task.ChooseOne);
            }
            if (!(task is PlayCardTask) || task.Source == null ||
                !game.IdEntityDic.TryGetValue(task.Source.Id, out var source)) return false;
            return source.Controller == game.CurrentPlayer && source.Zone == source.Controller.HandZone &&
                ((Entity)source).GetNativeGameTag(GameTag.REWIND) == 1 && source[GameTag.USED_REWIND] < Budget(source.Card.Id);
        }

        internal static bool IsLegalTask(Game game, PlayerTask task) => game.CurrentPlayer.Options().Any(option =>
            option.PlayerTaskType == task.PlayerTaskType &&
            (option.Source?.Id ?? game.CurrentPlayer.Hero.HeroPower.Id) == (task.Source?.Id ?? game.CurrentPlayer.Hero.HeroPower.Id) &&
            option.ActionTarget?.Id == task.ActionTarget?.Id && Math.Max(0, option.ChooseOne) == Math.Max(0, task.ChooseOne) &&
            (task is not PlayCardTask play || play.ZonePosition == -1 || play.ZonePosition == ((PlayCardTask)option).ZonePosition));

        public static bool TryBegin(Game game, PlayerTask task) => TryBegin(game, task, out _);

        internal static bool TryBegin(Game game, PlayerTask task, out bool settled)
        {
            settled = false;
            if (!WouldBegin(game, task)) return false;
            // Summons left pending (after a choice) are settled before taking the baseline. A cleanup resolves its own
            // Deathrattle and Reborn summons (#207), so the 64-iteration cap below is a guard, not a path the proofs reach.
            if (!game.IsSnapshotBoundary && !game.ResolvingPlayerAction && game.Resolution.IsQuiescent && game.TaskQueue.IsQuiescent)
            {
                if (!IsLegalTask(game, task)) return false;
                settled = true;
                game.WarnRewindBoundary($"Settling source={task.Source?.Id ?? game.CurrentPlayer.Hero.HeroPower.Id}: {game.SnapshotBoundaryError}");
                int iterations = 0;
                do { game.DeathProcessingAndAuraUpdate(); iterations++; }
                while (game.SummonedMinions.Count != 0 && game.State == State.RUNNING &&
                    game.Player1.Choice == null && game.Player2.Choice == null &&
                    !game.Resolution.HasSuspendedEffect && game.SpellCompletion == null && iterations < 64);
                if (iterations == 64 && game.SummonedMinions.Count != 0)
                    game.WarnRewindBoundary($"Settlement limit=64 source={task.Source?.Id ?? game.CurrentPlayer.Hero.HeroPower.Id}: {game.SnapshotBoundaryError}");
                if (game.Resolution.HasSuspendedEffect || game.SpellCompletion != null ||
                    game.State != State.RUNNING || game.Player1.Choice != null || game.Player2.Choice != null || !IsLegalTask(game, task)) return false;
            }
            if (!game.IsSnapshotBoundary)
            {
                SkippedNonQuiescentBoundaries++;
                game.WarnRewindBoundary($"Skipped source={task.Source?.Id ?? game.CurrentPlayer.Hero.HeroPower.Id}: {game.SnapshotBoundaryError}");
                return false;
            }
            if (!WouldBegin(game, task)) return false;
            bool heroPower = task is HeroPowerTask;
            var source = heroPower ? task.Source ?? game.CurrentPlayer.Hero.HeroPower : game.IdEntityDic[task.Source.Id];
            game.Rewind = new RewindTransaction {
                Stage = RewindStage.Attempt, Baseline = game.SaveSnapshot(), ControllerId = source.Controller.Id,
                SourceId = source.Id, TargetId = task.ActionTarget?.Id ?? 0,
                ZonePosition = heroPower ? -1 : ((PlayCardTask)task).ZonePosition,
                ChooseOne = task.ChooseOne, SourceCardId = source.Card.Id,
                IsHeroPowerActivation = heroPower, Budget = heroPower ? 1 : Budget(source.Card.Id),
                Used = heroPower ? 0 : source[GameTag.USED_REWIND]
            };
            return true;
        }

        public static void TrySettle(Game game)
        {
            var transaction = game.Rewind;
            if (transaction == null) return;
            if (game.State != State.RUNNING)
            {
                if (game.Player1.Choice?.ChoiceAction == ChoiceAction.REWIND) game.Player1.Choice = null;
                if (game.Player2.Choice?.ChoiceAction == ChoiceAction.REWIND) game.Player2.Choice = null;
                game.Rewind = null;
                return;
            }
            if (transaction.Stage != RewindStage.Attempt || game.Player1.Choice != null || game.Player2.Choice != null ||
                game.Resolution.HasSuspendedEffect || game.SpellCompletion != null ||
                Generic.HasDecisionPlay(game.Player1) || Generic.HasDecisionPlay(game.Player2) || !game.TaskQueue.IsQuiescent) return;
            if (transaction.Used >= transaction.Budget) { game.Rewind = null; return; }
            var controller = game.ControllerById(transaction.ControllerId);
            transaction.RewindEntityId = Entity.FromCard(controller, RewindOffer(true), zone: controller.SetasideZone).Id;
            transaction.KeepEntityId = Entity.FromCard(controller, RewindOffer(false), zone: controller.SetasideZone).Id;
            controller.Choice = new Choice(controller) { ChoiceAction = ChoiceAction.REWIND, ChoiceType = ChoiceType.GENERAL,
                SourceId = transaction.SourceId, Choices = new List<int> { transaction.RewindEntityId, transaction.KeepEntityId } };
            transaction.OfferChoiceId = controller.Choice.DecisionId;
            transaction.KeepBoth = controller.AppliedEnchantments?.Any(e => KeepBoth.Contains(e.Card.Id)) == true;
            transaction.Stage = RewindStage.Offered;
        }

        // Called before Process bookkeeping: invalid direct ChooseTasks must be mutation-free too.
        internal static bool Answer(Game game, ChooseTask answer)
        {
            var transaction = game.Rewind;
            if (transaction?.Stage != RewindStage.Offered || answer.Controller?.Id != transaction.ControllerId ||
                answer.Choices == null || answer.Choices.Count != 1 ||
                answer.Choices[0] != transaction.KeepEntityId && answer.Choices[0] != transaction.RewindEntityId) return false;
            var controller = game.ControllerById(transaction.ControllerId);
            if (controller.Choice?.DecisionId != transaction.OfferChoiceId || controller.Choice.ChoiceAction != ChoiceAction.REWIND) return false;
            // Live bytes this process saved: achievement-evidence failures mark the match ineligible, never block the answer.
            // Validation decodes and validates the exact baseline before any mutation. The in-place restore below repeats
            // that work without rollback, so it can only fail half-applied if the in-place decode diverges from this one.
            var baseline = Validate(game, strictEvidence: false);
            if (!baseline.HistoryFacts.EvidenceValid) game.InvalidateHistoryEvidence(baseline.HistoryFacts.EvidenceFailure);
            game.BeginRewindAnswer();
            controller.Choice = null;
            // SETASIDE has no visible actor once the choice closes; retain IDs without zone churn.
            game.Rewind = null;
            if (answer.Choices[0] == transaction.KeepEntityId) return true;
            if (transaction.KeepBoth)
            {
                RunKeepBoth(game, transaction);
                game.RefreshHistoryDisplays();
                return true;
            }

            game.RestoreRewindBaseline(transaction.Baseline, baseline);
            controller = game.ControllerById(transaction.ControllerId);
            var source = game.IdEntityDic[transaction.SourceId];
            if (game.History)
            {
                game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.GAME_RESET, source.Id, "", -1, 0));
                game.PowerHistory.Add(PowerHistoryBuilder.ResetGame(game));
                foreach (var entity in game.IdEntityDic.Select(p => p.Value).OrderBy(e => e.Id))
                    game.PowerHistory.Add(PowerHistoryBuilder.FullEntity(entity, reset: true));
                game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }
            transaction.Used++;
            if (!transaction.IsHeroPowerActivation && Consumes.TryGetValue(transaction.SourceCardId, out var spent))
            {
                source = Generic.ChangeEntityBlock(controller, source, Cards.FromId(spent), false);
                source[GameTag.REWIND] = 0;
                game.AuraUpdate();
            }
            if (!transaction.IsHeroPowerActivation && Chains.TryGetValue(transaction.SourceCardId, out var forms))
            {
                source = Generic.ChangeEntityBlock(controller, source, Cards.FromId(forms[transaction.Used]), false);
                // Variant tags are definition defaults; discard the previous variant's entity override.
                source[GameTag.REWIND] = source.Card[GameTag.REWIND];
                // Settle queued hand auras before retry payment and the next baseline.
                game.AuraUpdate();
            }
            if (!transaction.IsHeroPowerActivation) source[GameTag.USED_REWIND] = transaction.Used;
            transaction.SourceCardId = source.Card.Id;
            transaction.Stage = RewindStage.Attempt;
            transaction.OfferChoiceId = 0; transaction.RewindEntityId = 0; transaction.KeepEntityId = 0;
            transaction.KeepBoth = false;
            transaction.Baseline = game.SaveSnapshot();
            game.Rewind = transaction;
            var target = transaction.TargetId == 0 ? null : game.IdEntityDic[transaction.TargetId];
            PlayerTask replay = transaction.IsHeroPowerActivation
                ? HeroPowerTask.Any(controller, target as ICharacter, transaction.ChooseOne, heroPowerId: source == controller.Hero.HeroPower ? 0 : source.Id)
                : new PlayCardTask(controller, source, target, transaction.ZonePosition, transaction.ChooseOne);
            if ((!transaction.IsHeroPowerActivation && source.Zone != controller.HandZone) || !game.ReplayRewind(replay))
                throw new InvalidOperationException("Restored Rewind action could not be replayed.");
            return true;
        }

        /// <summary>Effect-only repeat: no payment, source movement, hand-play facts or after-play tail.</summary>
        internal static void RunKeepBoth(Game game, RewindTransaction transaction)
        {
            var source = game.IdEntityDic[transaction.SourceId];
            var target = transaction.TargetId == 0 ? null : game.IdEntityDic[transaction.TargetId];
            if (Consumes.TryGetValue(source.Card.Id, out var spent))
            {
                source = Generic.ChangeEntityBlock(source.Controller, source, Cards.FromId(spent), false);
                source[GameTag.REWIND] = 0;
                source[GameTag.USED_REWIND] = transaction.Used + 1;
            }
            using var sequence = game.Resolution.Sequence(transaction.IsHeroPowerActivation ? ResolutionKind.EffectResolution :
                source is Spell ? ResolutionKind.SpellCast : ResolutionKind.PlayCard, game, source);
            using var phase = game.Resolution.Enter(transaction.IsHeroPowerActivation ? ResolutionKind.EffectResolution :
                source is Spell ? ResolutionKind.SpellText : ResolutionKind.Battlecry, source.Id);
            using var cast = source is Spell spell ? game.Facts.Cast(spell, HistoryCastKind.Effect) : null;
            if (cast != null) cast.AllowBodyClaim = true;
            // Queued effects own their POWER; direct decision recipes open theirs below.
            game.TaskQueue.StartEvent();
            // Morchie's effect-only repeat owns normal decisions, without a second hand-play completion.
            var recipe = (source.Power?.PowerTask as DecisionBattlecryTask)?.Recipe ??
                (source.Power?.PowerTask as DecisionSpellTask)?.Recipe;
            if (recipe != null)
            {
                if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER, source.Id, "", -1, target?.Id ?? 0));
                recipe.Process(game, source.Controller, source, target);
                if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }
            else source.ActivateTask(PowerActivation.POWER, target, transaction.ChooseOne);
            game.ProcessTasks();
            game.TaskQueue.EndEvent();
            game.DeathProcessingAndAuraUpdate();
            cast?.Complete();
            game.CheckDeadHeroes();
        }

        /// <summary>Validates the transaction and returns its decoded, validated baseline (null without a transaction).</summary>
        internal static Game Validate(Game game, bool strictEvidence = true)
        {
            var t = game.Rewind;
            if (t == null)
            {
                if (game.Player1.Choice?.ChoiceAction == ChoiceAction.REWIND || game.Player2.Choice?.ChoiceAction == ChoiceAction.REWIND)
                    throw new SerializationException("Rewind choice has no transaction.");
                return null;
            }
            if (game.RewindDisabled || t.Baseline == null || t.Baseline.Length == 0 || t.Baseline.Length > Snapshots.SnapshotCodec.MaxBytes ||
                t.ControllerId != game.Player1.Id && t.ControllerId != game.Player2.Id ||
                !game.IdEntityDic.ContainsKey(t.SourceId) || string.IsNullOrEmpty(t.SourceCardId) ||
                t.Budget != (t.IsHeroPowerActivation ? 1 : Budget(t.SourceCardId)) || t.Used < 0 || t.Used > t.Budget ||
                t.Stage != RewindStage.Attempt && t.Stage != RewindStage.Offered)
                throw new SerializationException("Invalid Rewind transaction.");
            var baseline = Game.LoadRewindBaseline(t.Baseline, game.OfflinePools, strictEvidence);
            baseline.IdEntityDic.TryGetValue(t.SourceId, out var source);
            // Logging is receiver policy; exact clones retain baseline bytes from their logging source.
            if (baseline.FormatType != game.FormatType || baseline.History != game.History ||
                baseline.EnableCorpses != game.EnableCorpses ||
                baseline.PoolFormat != game.PoolFormat || baseline.UnversionedRandomPoolReplay != game.UnversionedRandomPoolReplay ||
                baseline.State != State.RUNNING || baseline.Step != Step.MAIN_ACTION ||
                baseline.CurrentPlayer.Id != t.ControllerId || baseline.Player1.Choice != null || baseline.Player2.Choice != null ||
                source == null ||
                source.Controller.Id != t.ControllerId || source.Card.Id != t.SourceCardId ||
                ((Entity)source).GetNativeGameTag(GameTag.REWIND) != (!t.IsHeroPowerActivation && IsSpentForm(t.SourceCardId) ? 0 : 1) ||
                !t.IsHeroPowerActivation && (source.Zone != source.Controller.HandZone || source[GameTag.USED_REWIND] != t.Used ||
                    Chains.TryGetValue(t.SourceCardId, out var chainForms) && Array.IndexOf(chainForms, t.SourceCardId) != t.Used) ||
                t.TargetId != 0 && !baseline.IdEntityDic.ContainsKey(t.TargetId) ||
                (t.IsHeroPowerActivation ? t.ZonePosition != -1 : t.ZonePosition < -1 || t.ZonePosition > source.Controller.BoardZone.SlotCount) ||
                t.ChooseOne < -1 || t.ChooseOne > (source.ChooseOnePlayables?.Length ?? 0))
                throw new SerializationException("Invalid Rewind replay metadata.");
            var target = t.TargetId == 0 ? null : baseline.IdEntityDic[t.TargetId];
            if (t.IsHeroPowerActivation
                ? !HeroPowerLegal(baseline, source, t.TargetId, t.ChooseOne)
                : !Generic.PrePlayPhase(source.Controller, source, target, t.ZonePosition, t.ChooseOne))
                throw new SerializationException("Invalid Rewind replay action.");
            if (t.Stage == RewindStage.Offered)
            {
                var choice = game.ControllerById(t.ControllerId).Choice;
                if (t.Used >= t.Budget || choice == null || choice.ChoiceAction != ChoiceAction.REWIND ||
                    choice.DecisionId != t.OfferChoiceId || choice.SourceId != t.SourceId || choice.ChoiceType != ChoiceType.GENERAL ||
                    !choice.Choices.SequenceEqual(new[] { t.RewindEntityId, t.KeepEntityId }) ||
                    !game.IdEntityDic.TryGetValue(t.RewindEntityId, out var rewind) || rewind.Card != RewindOffer(true) ||
                    !game.IdEntityDic.TryGetValue(t.KeepEntityId, out var keep) || keep.Card != RewindOffer(false))
                    throw new SerializationException("Invalid Rewind offer.");
            }
            return baseline;
        }
    }
}
