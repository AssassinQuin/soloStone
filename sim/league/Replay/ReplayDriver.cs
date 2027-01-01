using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using System.Reflection;
using System.Text.RegularExpressions;
using SabberStoneCore.Tasks.PlayerTasks;
using static LeagueSim.ReplayCommon;
using static LeagueSim.ReplayState;
using static LeagueSim.ReplayResync;
using static LeagueSim.ReplayRetry;
using static LeagueSim.ReplayExecute;
using static LeagueSim.ReplaySubstitute;
using static LeagueSim.ReplayMatch;

namespace LeagueSim;

internal static class ReplayDriver
{
    // —— 步骤 ——

    internal static void ReplaySteps(Game game, ReplayRecord record, ReplayReport report, bool verbose, bool continueOnMismatch, Action<ReplayDecision> onDecision)
    {
        var snapshots = new List<Snapshot>();
        int alternated = -1;   // 刚被换答救回、重进来的那一步：重进后还比不上就不再换答（同一份快照同一组选项，结果一样）
        int local = record.LocalPlayer;
        for (int s = 0; s < record.Steps.Count; s++)
        {
            var step = record.Steps[s];
            int number = s + 1;

            if (report.BoundTargetSteps.Contains(number))
            {
                report.StepsCompared = number;
                report.DeferredSteps.Add(number);
                snapshots.Clear();
                continue;
            }
            // 接着比：先让引擎追到记录的这一步（结束的对局接回来、挂着的选择答掉、落下的回合结束掉），再比。
            if (continueOnMismatch)
            {
                Revive(game);
                if (step.Kind != "choice") Unstick(game);
                CatchUp(game, step.Turn);
            }
            Game retry;
            bool arrived = false;
            // 地点的那一段（只限日志记录）：动作步结算到一半（引擎的冷却已挂上、选择还开着），记录里
            // 「选择」那一步的状态是块开着那一刻拍的（冷却还没写进状态）：照它比必然对不上（Chamber of
            // Viscidus 那几局，诊断 a 的第 7 条）。这一步之前不比，延迟到选择答完的下一段状态
            // 再比——记录在那里的状态和引擎结算完的状态是同一刻的。引擎自己的记录不跳：它的选择步状态
            // 就是结算拍的，跳了反而把该重试的一步放过（league-replay 的 seed 101 就是这么红的）。
            bool deferredChoice = !IsEngineRecord(record) && step.Kind == "choice" && HasPendingChoice(game);
            if (deferredChoice) report.DeferredSteps.Add(number);
            if (!deferredChoice)
            {
                AlignLocalHand(game, record, s, report);
                SettleCounts(game, record, s, report);   // 数目跟记录走（B）：先把手牌/牌库贴回记录，再比可见状态
                var bridged = CompareBefore(game, record, s, report, out var diffs);
                if (bridged != null) game = bridged;
                if (diffs.Count != 0)
                {
                    // 上一步里答过一次记录没有答案的选择（感知宝珠那类）：换一项答再走一遍，最便宜的救法。
                    // 换答只担保这一步之前对上了；这一步本身还没执行，带着对上的局面回到这一步照常走（它做不了、
                    // 它自己开的私有选择，都走主流程自己的路）。
                    if (alternated != s && (retry = TryAlternateAnswer(record, report, snapshots, s, onDecision)) != null)
                    { report.RetriedSteps.Add(number); report.RedoneSteps++; alternated = s; game = retry; s--; continue; }
                    // 这一步之前的状态是上一步执行出来的：上一步里有记录罩不住的随机（随机目标、随机弃牌、抽样本）。
                    // 回到上一步之前，换一条随机数流把这一步重做一遍。
                    if ((retry = TryRetry(record, report, snapshots, s - 1, s, null, onDecision)) != null) { report.RetriedSteps.Add(number); report.RedoneSteps++; game = retry; continue; }
                    // 随机救不了：上一步之后要是有牌自己从牌库里出来了（记录里没有牌表），补种进牌库再重做。
                    if ((retry = TryDeckOuts(game, record, report, snapshots, s, onDecision)) != null) { report.RetriedSteps.Add(number); report.RedoneSteps++; game = retry; continue; }
                    // 烧随机数也撞不中（池大了以后一个候选的命中率太低）：随机召唤抽中了别的候选，把新到的
                    // 随从按记录强制成记录里那张（TryForcedSummon），此后照常比。
                    if ((retry = TryForcedSummon(record, report, snapshots, s, onDecision)) != null) { report.RetriedSteps.Add(number); report.RedoneSteps++; game = retry; continue; }
                    if (!continueOnMismatch)
                    {
                        Fail(report, s, step.Turn, diffs);
                        return;
                    }
                    // 接着比：这一处记下来，照记录把引擎的可见状态整个校正过来（Resync），下一步从记录里的状态出发：
                    // 后面再对不上就是那一步自己的事。回合数追不上的这一步做不了，照做不了记。
                    string line = MismatchLine(record, s, diffs);
                    report.ResyncedSteps.Add(number);
                    Resync(game, step.State, record, report, s > 0 ? record.Steps[s - 1] : null, s - 1);
                    bool inTurn = game.Turn == step.State.Turn;
                    if (!inTurn) line += $" — step not replayed: the engine could not get to turn {step.State.Turn}";
                    report.Mismatches.Add(line);
                    NoteFirst(report, s, step.Turn);
                    if (!inTurn) { report.SkippedSteps.Add(number); report.StepsCompared = number; continue; }
                    IgnoreLeftovers(game, step.State, record, report, number);
                }
                else
                {
                    arrived = true;
                    report.StepsClean++;
                }
            }
            report.StepsCompared = s + 1;
            if (verbose)
                Console.WriteLine($"{number} turn {step.Turn} p{step.Actor} {step.Kind} {step.Source?.Card ?? "-"}"
                    + $" -> {step.Target?.Card ?? "-"} : ok");

            // 本地玩家发出了选项，日志里却没有跟来动作块，记录到这一步为止、final 和这一步之前一样：
            // 这一下没有结算（对局在同一刻结束了），没有什么可重演的。
            if (UnresolvedLastOption(game, record, s))
            {
                report.SkippedSteps.Add(number);
                if (arrived) report.StepsClean--;
                report.Notes.Add($"step {number}: the log has no action block for this option and nothing changed after it; nothing to replay");
                break;
            }

            game = FitPotion(game, record, s, report) ?? game;
            snapshots.Add(new Snapshot { StepIndex = s, Game = game.CloneExact() });
            snapshots.RemoveAll(snap => snap.StepIndex < s - 1);

            CompareLegal(game, record, s, report);
            AdoptHeroPowers(game, step.State, record, report);

            string error;
            try
            {
                var recovered = ReplayHealing.TryEmptyPendant(game, record, s, report, onDecision)
                    ?? ReplayHealing.TryDoubleDredge(game, record, s, report, onDecision)
                    ?? ReplayHealing.TrySingletonHeal(game, record, s, report, onDecision);
                if (recovered != null)
                {
                    game = recovered;
                    error = null;
                }
                else
                {
                    ReplayHealing.MatchTitanSummon(game, record, s, report);
                    error = ExecuteStep(game, record, s, report, onDecision);
                }
            }
            catch (Exception caught) when (continueOnMismatch)
            {
                // 接着比时引擎抛了（没实现的英雄牌、塞不下的召唤……）也当这一步做不了：记下来，往下走。
                error = $"the engine threw {caught.GetType().Name}: {caught.Message}";
            }
            if (error != null)
            {
                // 决定清单在挂起的选择之外是确定的，重掷随机数救不了它；只有选择本身是随机的（抽样本、发现），
                // 那时选择还挂着：单独的 choice 步回到开着它的上一步之前，动作里带着的选择回到这一步之前。
                // 没有挂起的选择、记录这一步又是一次「从牌库里挑走」的回答（重演方的占位牌库喂不出候选，
                // 上一步的选择根本没开起来——game-2026_12_19_10_50_36-01 第 31/33 步这一类）：把点名的牌
                // 补种进牌库、也回到上一步之前重做。
                int baseStep = HasPendingChoice(game) ? (step.Kind == "choice" ? s - 1 : s)
                    : step.Kind == "choice" && DeckPick(record, s).HasValue ? s - 1 : -1;
                var pick = DeckPick(record, s);
                (int Player, List<string> Cards)? plant = pick.HasValue ? (pick.Value.Player, new List<string> { pick.Value.Card }) : null;
                if (plant.HasValue && MapSecondPick(record, s) is string second) plant.Value.Cards.Add(second);
                if (baseStep >= 0 && (retry = TryRetry(record, report, snapshots, baseStep, s, plant, onDecision)) != null)
                {
                    report.RetriedSteps.Add(number);
                    if (arrived) { report.StepsClean--; report.RedoneSteps++; }
                    game = retry;
                    continue;
                }
                if (!continueOnMismatch)
                {
                    Fail(report, s, step.Turn, new[] { error });
                    return;
                }
                // 接着比：这一步做不了（引擎没有这张卡、来源不在场上……）。记下来、跳过它。它的结果在下一段状态里：
                // 先把引擎推进到那儿（下一份状态不是在答一个选择时，挂着的选择答掉；落下的回合结束掉），再照那段状态
                // 校正，下一步从记录里的状态出发。
                report.SkippedSteps.Add(number);
                report.Mismatches.Add($"step {number} (turn {step.Turn}): cannot replay: {error}");
                NoteFirst(report, s, step.Turn);
                if (arrived) report.StepsClean--;
                var next = s + 1 < record.Steps.Count ? record.Steps[s + 1] : null;
                var nextState = next?.State ?? record.Final;
                if (nextState != null)
                {
                    if (next?.Kind != "choice") Unstick(game);
                    CatchUp(game, nextState.Turn);
                    report.ResyncedSteps.Add(number);
                    Resync(game, nextState, record, report, step, s);
                    IgnoreLeftovers(game, nextState, record, report, number);
                }
                continue;
            }
            if (!report.ResyncedSteps.Contains(number) && !report.InferredRewindSteps.Contains(number)
                && !report.InferredMagneticSteps.Contains(number) && !report.InferredPotionSteps.Contains(number)
                && !report.RetriedSteps.Contains(number)) report.FirstPassActions++;
            // 这一步走通了：替身发现的选择要是把点名的牌落在了棋盘上（选项实体被召唤吃掉的那一类），
            // 趁下一步比较之前按可见结果采用（AdoptPickOutcome）；古神激活之后棋盘若与记录下一状态
            // 同一批随从、只是次序不同（军团召唤与亡语级联的落位差，patch 37.2 后的零售行为以记录为准），
            // 照记录重排（AdoptActivationLanding）。
            if (report != null)
            {
                AdoptPickOutcome(game, record, s, report);
                AdoptActivationLanding(game, record, s, report);
                AdoptPlayedStandIn(game, record, s, report);
            }
        }

        // 一步都没有的记录（对局在第一步之前就结束了，对方投了）：没有「最后一步」可对齐，直接比 final。
        // 终局的手牌对齐照 final 摆（不是最后一步之前的状态：最后一步打出的那张会被塞回去，见 AlignFinalHand）。
        AlignFinalHand(game, record, report);
        foreach (int player in new[] { 1, 2 })
            AlignHandCosts(game, player, record.Final?.Player(player)?.Costs, report);
        // 终局的英雄血量把记录首步血量一起传进去：40 血局的死亡结算口径在 CompareHero 里归一。这一路
        // 差异清零之后，下面的 RetryFinal 对这类局就没有触发条件（它只在 finalDiffs 非空时跑），不用另加守卫。
        var finalDiffs = CompareState(game, record.Final, local, report, !IsEngineRecord(record),
            startState: record.StartState);
        int engineWinner = game.Player1.PlayState == PlayState.WON ? 1 : game.Player2.PlayState == PlayState.WON ? 2 : 0;
        if (finalDiffs.Count != 0 && RetryFinal(record, report, snapshots, engineWinner) is { } retried)
            finalDiffs = CompareState(retried, record.Final, local, null, true);
        if (finalDiffs.Count != 0 && !continueOnMismatch)
        {
            report.Stage = "final";
            report.FirstMismatchStep = record.Steps.Count;
            report.FirstMismatchTurn = record.Final.Turn;
            report.Details.AddRange(finalDiffs.Select(d => $"final: {d}"));
            return;
        }
        int recordWinner = record.Result?.Winner ?? 0;
        report.WinnerLine = $", winner {engineWinner} = record {recordWinner}";
        if (continueOnMismatch)
        {
            // 走到头了：第一处对不上的地方照旧报在 FirstMismatchStep 上（外面按它算对没对上），差异都在 Mismatches 里。
            report.WinnerLine = $", engine's winner {engineWinner}, record's {recordWinner}";
            if (finalDiffs.Count != 0)
                report.Mismatches.Add($"final (turn {record.Final.Turn}): {string.Join("; ", finalDiffs.Take(8))}");
            if (recordWinner != 0 && engineWinner != recordWinner && !(engineWinner == 0 && !AnyoneDead(record.Final)))
            {
                report.WinnerLine = $", winner engine {engineWinner} vs record {recordWinner}";
                report.Mismatches.Add(report.WinnerLine);
            }
            report.Continued = true;       // 不再中途停：记录的步骤总是走完（最后一步没有动作块那种照旧算走完）
            if (report.Mismatches.Count != 0 && report.FirstMismatchStep < 0)
            {
                report.Stage = "final";
                report.FirstMismatchStep = record.Steps.Count;
                report.FirstMismatchTurn = record.Final.Turn;
            }
            if (report.Mismatches.Count != 0)
            {
                report.StepsCompared = Math.Max(report.StepsCompared, report.FirstMismatchStep);
                report.StepsMatched = report.FirstMismatchStep;
                return;
            }
            report.StepsCompared = report.StepsMatched = record.Steps.Count;
            return;
        }
        report.StepsCompared = report.StepsMatched = record.Steps.Count;
        if (recordWinner == 0 || engineWinner == recordWinner) return;
        if (engineWinner == 0 && !AnyoneDead(record.Final))
        {
            // 日志里没有投降这一步：真实对局常常是对面投降、掉线结束的，记录的步骤到不了“分出胜负”的那一下。
            // 最后的状态都对上了，引擎的对局还开着，也没人死：这不算对不上。
            report.WinnerLine = $", record's winner {recordWinner}, the engine's game still open (it ended outside the recorded steps)";
            report.Notes.Add("the record's game ended outside the recorded steps (a concede leaves no step); the engine's game still open");
        }
    }

    // 引擎这边的对局已经分出胜负、记录还在走（上一处多算的伤害把人打死了，照记录校正之后没人死）：把对局接回来。
    // 引擎跑到了记录前面（回合数多了）是退不回去的。
    private static void Revive(Game game)
    {
        if (game.Step != Step.FINAL_GAMEOVER) return;
        game.Step = Step.MAIN_ACTION;
        game.NextStep = Step.MAIN_ACTION;
        game.Player1.PlayState = PlayState.PLAYING;
        game.Player2.PlayState = PlayState.PLAYING;
    }

    // 接着比时引擎的回合落在了记录后面（有一步结束回合没做成）：替现在的这个玩家结束回合，直到回合数追上要到的那个。
    // 追不上（挂着选择、没有结束回合这个动作）就算了，那一步照常记成做不了。
    private static void CatchUp(Game game, int turn)
    {
        for (int i = 0; i < 8 && game.Turn < turn && !HasPendingChoice(game); i++)
        {
            var end = Runner.Legal(game).OfType<EndTurnTask>().FirstOrDefault();
            if (end == null || !Runner.Act(game, end)) return;
        }
    }

    // 一步做不了之后引擎里可能挂着没人答的选择（这一步的，或者上一步留下的），后面每一步都会卡在它上面：
    // 照第一项答掉，让对局能往下走。答错了不要紧，下一步之前照记录校正。
    private static void Unstick(Game game)
    {
        for (int i = 0; i < 4 && HasPendingChoice(game); i++)
        {
            var offer = Runner.Legal(game).OfType<ChooseTask>().FirstOrDefault();
            if (offer == null)
            {
                // 合法项为空时的挂起选择（零 offer 空放，同 ExecuteStep 的口径）在这里同样无人能答：清掉之后
                // 由循环条件重新判定；清不掉的（选项非空却没有合法任务的怪态）照旧停在这里。
                foreach (var player in new[] { game.Player1, game.Player2 })
                    if (player.Choice != null && player.Choice.Choices.Count == 0)
                        player.Choice = null;
                return;
            }
            if (!Runner.Act(game, offer)) return;
        }
    }

    private static void NoteFirst(ReplayReport report, int s, int turn)
    {
        if (report.FirstMismatchStep >= 0) return;
        report.FirstMismatchStep = s;
        report.FirstMismatchTurn = turn;
    }

    // 接着比时一处差异写成一行：第几步、之前那一步是谁的什么动作、差在哪。差异多半是上一步的效果带来的，
    // 按这一行里的那张卡归并，就是「哪些卡引擎做错了」的清单。
    private static string MismatchLine(ReplayRecord record, int s, List<string> diffs)
    {
        var step = record.Steps[s];
        var before = s > 0 ? record.Steps[s - 1] : null;
        string action = before == null ? "the start" : $"step {s} (turn {before.Turn}) p{before.Actor} {before.Kind}/{before.Block ?? "-"}"
            + $" {before.Source?.Card ?? "-"} -> {before.Target?.Card ?? "-"}{(before.PickedCard != null ? $" pick {before.PickedCard}" : "")}";
        return $"step {s + 1} (turn {step.Turn}) after {action}: {string.Join("; ", diffs.Take(8))}{(diffs.Count > 8 ? $" (+{diffs.Count - 8})" : "")}";
    }

    private static void AdoptHeroPowers(Game game, StateInfo expected, ReplayRecord record, ReplayReport report)
    {
        if (IsEngineRecord(record) || expected == null) return;
        foreach (int p in new[] { 1, 2 })
        {
            var power = expected.Player(p)?.Power;
            string want = power?.Card;
            var current = Player(game, p).Hero.HeroPower;
            if (want == null || current == null || ReplayCapture.SameCard(current.Card.Id, want)) continue;
            Card card = ReplayCapture.CardOf(want);
            // 记录里的 ID 折回去就是槽里这张卡（别名把皮肤技能 ID 解析到了本体）：不换——换会另起一个实体，
            // 用没用过的标记就丢了（别名分支上三局 power.used 的回退就是这个）。
            if (card == null || !card.Implemented || card == current.Card) continue;
            // 用没用过的标记照记录换牌前的那一刻写回（owner 的裁决 #4：从记录的状态拿，和 Resync
            // 同一条规矩）；ReplaceHeroPower 另起新实体、旧的那个带着 used 一起进了旁区，不写回就是 False。
            // 这一步的动作要用它的话引擎自己会再写 1。
            bool used = power.Used;
            new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(card).Process(game, current.Controller, current, null, null);
            var adopted = Player(game, p).Hero.HeroPower;
            if (adopted != null)
            {
                // IsExhausted 是实体上的字段（tag 只在开历史/日志时同步）；写 tag 不改变它对捕获的读数。
                adopted.IsExhausted = used;
                adopted[GameTag.EXHAUSTED] = used ? 1 : 0;
                // 新技能的触发（每回合切换的子弹那类）也要挂上：ReplaceHeroPower 自己不激活，换来的技能
                // 否则到回合结束不会换（重演库 19_15_50_05-20 第 85 步、12_08_18_56_32-13 第 60 步的
                // power.used 差就是这个：用了子弹以后没换成下一颗）。
                if (adopted.Power?.Trigger != null && adopted.ActivatedTrigger == null)
                    adopted.Power.Trigger.Activate(adopted);
            }
            report.Notes.Add($"p{p}'s hero power set to {want} as the record says (the engine had {current.Card.Id};"
                + " the card that swapped it is in a deck the record does not carry)");
        }
    }

    private static void Fail(ReplayReport report, int s, int turn, IEnumerable<string> details)
    {
        report.FirstMismatchStep = s;
        report.FirstMismatchTurn = turn;
        report.StepsMatched = s;
        report.Details.AddRange(details);
    }

    private static bool AnyoneDead(StateInfo state) =>
        state != null && new[] { state.P1, state.P2 }.Any(player => player?.Hero != null && player.Hero.Health <= 0);

    private static bool UnresolvedLastOption(Game game, ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        return step.Kind == "option" && step.Block == null && !IsSelfTarget(step)
            && s == record.Steps.Count - 1 && record.Final != null
            && CompareState(game, record.Final, record.LocalPlayer, null, !IsEngineRecord(record)).Count == 0;
    }

    // 交易那一步的目标是它自己（交易没有动作块）。
    private static bool IsSelfTarget(StepInfo step) =>
        step.Target != null && step.Source != null && step.Target.Zone == step.Source.Zone
        && step.Target.Pos == step.Source.Pos && ReplayCapture.SameCard(step.Target.Card, step.Source.Card);
}
