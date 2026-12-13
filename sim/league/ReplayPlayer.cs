using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using System.Reflection;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>一局记录的回放结果：比了哪些步、第一处对不上的地方（含全部差异）、合法动作清单的出入、重放时的发现。</summary>
public sealed class ReplayReport
{
    public string Stage { get; internal set; } = "step";        // setup / mulligan / step / final
    public int StepsCompared { get; internal set; }
    public int StepsMatched { get; internal set; }
    public int FirstMismatchStep { get; internal set; } = -1;   // 0 基步骤号；Steps.Count = final/winner
    public int FirstMismatchTurn { get; internal set; }
    public List<string> Details { get; } = new();               // 第一个对不上的步骤的全部差异
    public List<string> LegalFindings { get; } = new();         // E5 的出入：是发现，不算对不上
    public List<string> Notes { get; } = new();                 // 重放时照记录补的东西（隐藏信息、随机结果）：是发现，不算对不上
    public List<string> Retries { get; } = new();               // 每次重试成功的行
    internal readonly HashSet<string> Noted = new();            // 记过一次的发现（同一条每一步都会再碰见）
    public bool FullyMatched => FirstMismatchStep < 0;
    public string WinnerLine { get; internal set; }

    public override string ToString() => FullyMatched
        ? $"{StepsCompared} steps compared, {StepsMatched} matched{WinnerLine}"
        : Stage is "setup" or "mulligan"
            ? $"{Stage} mismatch: {Details.FirstOrDefault()}"
            : $"first mismatch at {(Stage == "final" ? "final" : $"step {FirstMismatchStep + 1} (turn {FirstMismatchTurn})")}";
}

/// <summary>
/// 读一份回放记录，在引擎里把这一局重演一遍，每一步之前比可见状态（E4），按记录执行动作（E3）。
/// 只经 Runner.Legal / Runner.Act 行动；牌库按记录摆（DeckScripting）。
/// 记录有两种来路，走的是同一条路：
///   引擎自己写的（RecordedGame）：两边都不洗牌、同一个 RandomSeed，随机数和写记录的那一局同流，不用重试；
///   日志生成的（tools/league/replay_from_log.py，格式见它开头的 RECORD FORMAT）：牌表、对手的手牌和洗回牌库的
///   位置这些记录里没有，靠记录点到哪张、就照着摆到哪；带着随机的步骤对不上时回到那一步之前换一条随机数流重做。
/// </summary>
public static class ReplayPlayer
{
    // 换牌重来时最多取走多少个随机数
    private const int MaxMulliganBurns = 255;
    // 手牌清单里没揭晓的牌（null）计数时用的名字
    private const string Unknown = "(unknown)";

    public static ReplayReport Replay(ReplayRecord record, bool verbose)
    {
        var report = new ReplayReport();
        string setupError = Setup(record, report, out Game game);
        if (setupError != null)
        {
            report.Stage = "setup";
            report.FirstMismatchStep = 0;
            report.Details.Add(setupError);
            return report;
        }
        string mulliganError = ReplayMulligan(game, record, report, out game);
        if (mulliganError != null)
        {
            report.Stage = "mulligan";
            report.FirstMismatchStep = 0;
            report.Details.Add(mulliganError);
            return report;
        }
        ReplaySteps(game, record, report, verbose);
        return report;
    }

    // —— 开局 ——

    private static string Setup(ReplayRecord record, ReplayReport report, out Game game)
    {
        game = null;
        if (record.FirstPlayer is not (1 or 2)) return $"first_player must be 1 or 2, record says {record.FirstPlayer}";
        if (record.MulliganOf(1)?.Opening == null || record.MulliganOf(2)?.Opening == null)
            return "the record has no opening hands";
        Card filler = DeckScripting.FillerCard();
        string hero1 = StartingHero(record, 1);
        string hero2 = StartingHero(record, 2);
        if (hero1 == null || hero2 == null) return "the record names a hero the engine does not have";
        long seed = IsEngineRecord(record) ? record.Source.Game : 1;
        var config = new GameConfig {
            Player1Name = "Player 1", Player2Name = "Player 2",
            Player1HeroCard = Cards.FromId(hero1), Player1HeroClass = Cards.FromId(hero1).Class,
            Player1Deck = DeckScripting.OpeningDeck(record.MulliganOf(1).Opening, filler),
            Player2HeroCard = Cards.FromId(hero2), Player2HeroClass = Cards.FromId(hero2).Class,
            Player2Deck = DeckScripting.OpeningDeck(record.MulliganOf(2).Opening, filler),
            FormatType = FormatType.FT_WILD, WildLeague = true,
            StartPlayer = record.FirstPlayer, Shuffle = false, RandomSeed = seed,
            SkipMulligan = false, History = false, Logging = false
        };
        game = new Game(config);
        game.StartGame();
        foreach (int player in new[] { 1, 2 })
        {
            var zone = (player == 1 ? game.Player1 : game.Player2).HandZone;
            var expected = record.MulliganOf(player).Opening;
            // 开局手牌的次序照记录换过来：引擎发牌的次序和真实对局不一样的地方（带任务的牌，引擎先把任务抽到
            // 手上、排在最前；日志里它可能排在起手牌中间），只换位置、不换牌。
            if (!IsEngineRecord(record)) ReorderOpening(zone, expected, player, report);
            var engine = zone.Select(card => card.Card.Id).ToList();
            for (int i = 0; i < Math.Max(engine.Count, expected.Count); i++)
            {
                string have = i < engine.Count ? engine[i] : null;
                string want = i < expected.Count ? expected[i] : null;
                if (want == null) continue;   // 日志没揭晓的那张，什么牌都行
                // 引擎没有的卡（日志生成的记录里才有）：开局牌里给它占位的是填充卡，放过去，之后在状态里记一笔。
                if (have != null && (ReplayCapture.SameCard(have, want)
                    || !IsEngineRecord(record) && ReplayCapture.CardOf(want) == null)) continue;
                if (have == null || !ReplayCapture.SameCard(have, want))
                {
                    game = null;
                    return $"opening hand mismatch for p{player} at position {i + 1}: engine {have ?? "-"} vs record {want}";
                }
            }
        }
        return null;
    }

    // 开局手牌的次序换成记录里的次序：逐个位置看，记录在这一位点名的那张牌引擎手里有、却不在这一位，就换过来。
    // 引擎手里没有的（记录里是 null、或者引擎没有这张卡）不动。
    private static void ReorderOpening(HandZone zone, List<string> expected, int player, ReplayReport report)
    {
        int moved = 0;
        for (int i = 0; i < zone.Count && i < expected.Count; i++)
        {
            string want = expected[i];
            if (want == null || ReplayCapture.SameCard(zone[i].Card.Id, want)) continue;
            IPlayable elsewhere = null;
            for (int j = 0; j < zone.Count && elsewhere == null; j++)
                if (j != i && ReplayCapture.SameCard(zone[j].Card.Id, want) && (j >= expected.Count || expected[j] != want))
                    elsewhere = zone[j];
            if (elsewhere == null) continue;
            zone.Swap(zone[i], elsewhere);
            moved++;
        }
        if (moved != 0)
            report.Notes.Add($"p{player}'s opening hand reordered to the record's order ({moved} swap(s); the engine deals a different order)");
    }

    // 引擎自己写的记录（RecordedGame）：开局重演得出来，第一步之前的状态差了就是对不上，不照记录补隐藏信息。
    private static bool IsEngineRecord(ReplayRecord record) => record.Source is { Session: "solostone" };

    // 开局的英雄牌取第一步之前状态里的那张：players 里的 hero 是日志结束时英雄是哪张，对局里打出过英雄牌的
    // 就不是开局的英雄了。皮肤英雄（HERO_07a）落回基名（HERO_07）；基名引擎没有就试试原样。
    private static string StartingHero(ReplayRecord record, int player)
    {
        string id = record.StartState?.Player(player)?.Hero?.Card ?? record.PlayerOf(player)?.Hero;
        if (id == null) return null;
        string baseId = ReplayCapture.BaseHeroId(id);
        if (ReplayCapture.CardOf(baseId) != null) return baseId;
        return ReplayCapture.CardOf(id) != null ? id : null;
    }

    // —— 换牌 ——

    // 一方的换牌：留下哪几张、换牌时牌库顶从上往下依次要抽到哪几张（null = 那一深随便）。
    private sealed class MulliganPlan
    {
        internal int Player;
        internal bool NoRecord;            // 记录里没有这一方 = 全留
        internal bool Inferred;            // 有记录里没记下的抽牌，是从第一步之前的手牌里推出来的
        internal List<string> Keep = new();
        internal List<string> Top = new();
    }

    // 引擎的换牌：每换掉一张，先从牌库顶抽一张补上（补上的牌占被换那张的手牌位置），再把换掉的牌洗回牌库的
    // 随机位置。真实对局里洗回到哪儿日志不记；顶上摆好要抽的牌以后，洗回的牌要是落在还没抽的牌上面，
    // 抽出来的就不是记录里的那张。所以整段换牌连着重来：先按写记录那一局的随机流（k = 0，引擎自己写的
    // 记录这样才分毫不差），不对再取走 k 个随机数重来，取第一条“换完之后的状态和记录第一步之前一样”的流。
    private static string ReplayMulligan(Game game, ReplayRecord record, ReplayReport report, out Game adopted)
    {
        adopted = game;
        string planError = PlanMulligans(game, record, out var plans);
        if (planError != null) return planError;
        StateInfo after = record.StartState;
        string firstError = null;
        for (int k = 0; k <= MaxMulliganBurns; k++)
        {
            Game clone = game.CloneExact();
            BurnRandom(clone, k);
            string error = AnswerMulligans(clone, plans);
            if (error == null && after != null)
            {
                // 日志生成的记录里，牌库张数、英雄的血量和护甲取决于整副牌表，这一刻的差随后照记录定下来
                // （AdoptStart），这里不比；引擎自己写的记录都比。
                var diffs = CompareState(clone, after, record.LocalPlayer, report, logRecord: !IsEngineRecord(record),
                    skipHiddenStart: !IsEngineRecord(record));
                if (diffs.Count != 0)
                    error = "after the mulligan the engine's state differs from the record's first state: " + string.Join("; ", diffs);
            }
            if (error == null)
            {
                if (k > 0) report.Retries.Add($"mulligan: matched on retry ({k} random draws burned)");
                foreach (var plan in plans)
                    if (plan.Inferred)
                        // 抽牌没记全：少记的是换回去又被抽回来的开局牌，本地玩家的从第一步之前的手牌里读出来，对手的随便。
                        report.Notes.Add($"mulligan of p{plan.Player}: {string.Join(", ", plan.Top.Select(id => id ?? "any"))} on top;"
                            + " the record lists fewer draws than were made (a returned opening card drawn again is left out of the log),"
                            + " the rest was read off the first state's hand or left to whatever is on top");
                adopted = clone;
                AdoptStart(clone, record, report);
                return null;
            }
            if (k == 0) firstError = error;
        }
        return firstError;
    }

    private static string PlanMulligans(Game game, ReplayRecord record, out List<MulliganPlan> plans)
    {
        plans = new List<MulliganPlan>();
        foreach (int player in new[] { 2, 1 })       // 引擎里后手先答（Runner.Legal 的次序），照这个次序答
        {
            var controller = Player(game, player);
            if (controller.Choice?.ChoiceType != ChoiceType.MULLIGAN) continue;
            var info = record.MulliganOf(player);
            var plan = new MulliganPlan { Player = player };
            plans.Add(plan);
            if (info == null)
            {
                plan.NoRecord = true;                // 没有记录 = 全留
                continue;
            }
            // 留下的清单里没揭晓的（null）：引擎手里那张是填充卡，照填充卡留。
            plan.Keep.AddRange((info.Keep ?? new List<string>()).Select(id => id ?? DeckScripting.FillerCard().Id));
            var opening = info.Opening;
            int returned = Returned(opening, plan.Keep);
            int slots = returned + (player == record.FirstPlayer ? 1 : 0);   // 先手第一回合开局还抽 1 张
            var listed = (info.Draws ?? new List<DrawEntry>()).Where(draw => draw.Player == player).Select(draw => draw.Card).ToList();
            if (listed.Count > slots)
                return $"mulligan of p{player} does not add up: {listed.Count} draws listed but only {slots} cards were drawn";
            plan.Top.AddRange(listed);
            if (listed.Count == slots) continue;
            plan.Inferred = true;
            // 记录里的 draws 只记了“不是开局发到的”抽牌：换回去的开局牌要是又被抽回来，日志分不出它和留下的牌，
            // 就没记。本地玩家的手牌看得见：补上的牌占被换那张的手牌位置，第一步之前手牌上那个位置的就是那一次
            // 抽到的牌；先手第一回合抽的那张从手牌里去掉留下的和补上的，剩的正好一张就是它。
            var hand = record.StartState?.Player(player)?.Hand;
            if (player == record.LocalPlayer && hand != null)
            {
                plan.Top.Clear();
                foreach (int position in ReturnedPositions(opening, plan.Keep))
                    plan.Top.Add(position <= hand.Count ? hand[position - 1] : null);
                if (player == record.FirstPlayer)
                {
                    var left = Multiset(hand.Where(id => id != null));
                    foreach (string id in plan.Keep.Concat(plan.Top))
                        if (id != null && left.TryGetValue(id, out int count) && count > 0) left[id] = count - 1;
                    var remaining = left.Where(pair => pair.Value > 0).ToList();
                    plan.Top.Add(remaining.Count == 1 && remaining[0].Value == 1 ? remaining[0].Key : null);
                }
            }
            else
            {
                while (plan.Top.Count < slots) plan.Top.Add(null);   // 对手的牌没揭晓：那一深随便
            }
        }
        return null;
    }

    // 开局手牌里被换掉的是第几张（1 起）：开局发到的牌去掉留下的那几张，剩下的位置。没揭晓的牌（null）也是
    // 一张牌：留下的清单里的 null 留下一张没揭晓的，其余没揭晓的都算换掉了。
    private static IEnumerable<int> ReturnedPositions(List<string> opening, List<string> keep)
    {
        var pool = Multiset(opening.Where(id => !ReplayCapture.IsCoin(id)).Select(id => id ?? Unknown));
        foreach (string id in keep)
        {
            string key = id ?? Unknown;
            if (pool.TryGetValue(key, out int count) && count > 0) pool[key] = count - 1;
        }
        for (int i = 0; i < opening.Count; i++)
        {
            string id = opening[i];
            if (ReplayCapture.IsCoin(id)) continue;
            string key = id ?? Unknown;
            if (pool.TryGetValue(key, out int count) && count > 0)
            {
                pool[key] = count - 1;
                yield return i + 1;
            }
        }
    }

    private static int Returned(List<string> opening, List<string> keep) => ReturnedPositions(opening, keep).Count();

    private static string AnswerMulligans(Game game, IReadOnlyList<MulliganPlan> plans)
    {
        foreach (var plan in plans)
        {
            var legal = Runner.Legal(game);
            var keepTask = legal.OfType<ChooseTask>()
                .FirstOrDefault(t => t.Controller.Choice?.ChoiceType == ChoiceType.MULLIGAN);
            if (keepTask == null) return $"the engine did not ask p{plan.Player} for a mulligan";
            var offers = legal.OfType<ChooseTask>().Where(t => t.Controller == keepTask.Controller).ToList();
            string error = DeckScripting.ScriptTop(game, keepTask.Controller, plan.Top, new HashSet<int>());
            if (error != null) return $"cannot replay mulligan of p{plan.Player}: {error}";
            ChooseTask chosen = plan.NoRecord
                ? offers.OrderByDescending(t => t.Choices.Count).First()   // 没有记录 = 全留
                : MatchKeepTask(game, offers, plan.Keep);
            if (chosen == null)
                return $"cannot replay mulligan of p{plan.Player}: keep [{string.Join(", ", plan.Keep)}] is not among the engine's keep choices";
            if (!Runner.Act(game, chosen)) return "the engine rejected the mulligan answer";
        }
        return null;
    }

    private static ChooseTask MatchKeepTask(Game game, List<ChooseTask> offers, List<string> keep)
    {
        string Sort(List<string> ids) => ids == null ? "" : string.Join("|", ids
            .Where(id => !ReplayCapture.IsCoin(id))
            .OrderBy(id => id, StringComparer.Ordinal));
        string wanted = Sort(keep);
        return offers.FirstOrDefault(task => Sort(task.Choices.Select(id => game.IdEntityDic[id].Card.Id).ToList()) == wanted);
    }

    // 开局的隐藏信息照日志生成的记录第一步之前的状态定。记录里没有牌表：对手的牌库全是填充卡，本地玩家没揭晓过的
    // 牌也是。牌库有多少张、英雄开局多少血、多少护甲，取决于整副牌表（比如里面有 REV_018 就是 40 张牌、40 点血），
    // 引擎推不出来，只能照记录摆成一样；之后每一步里牌库、血量的增减才是引擎自己的事。
    // 引擎自己写的记录不走这一步：它的开局重演得出来，差了就是对不上（LeagueReplayProof 弄坏第一步的血量来验这一点）。
    private static void AdoptStart(Game game, ReplayRecord record, ReplayReport report)
    {
        var after = record.StartState;
        if (after == null || IsEngineRecord(record)) return;
        foreach (int player in new[] { 1, 2 })
        {
            var controller = Player(game, player);
            var expected = after.Player(player);
            if (expected == null) continue;
            if (controller.DeckZone.Count != expected.Deck)
            {
                int had = controller.DeckZone.Count;
                if (DeckScripting.Resize(game, controller, expected.Deck))
                    report.Notes.Add($"p{player}: deck sized to {expected.Deck} cards as the record's first state says (the engine had {had}; the record has no deck list)");
            }
            var hero = controller.Hero;
            if (expected.Hero != null && hero.Health != expected.Hero.Health)
            {
                int had = hero.Health;
                hero.BaseHealth += expected.Hero.Health - had;
                report.Notes.Add($"p{player}: hero health set to {expected.Hero.Health} as the record's first state says (the engine had {had})");
            }
            if (expected.Hero != null && hero.Armor != expected.Hero.Armor)
            {
                int had = hero.Armor;
                hero.Armor = expected.Hero.Armor;
                report.Notes.Add($"p{player}: hero armor set to {expected.Hero.Armor} as the record's first state says (the engine had {had})");
            }
        }
    }

    // —— 步骤 ——

    private sealed class Snapshot
    {
        internal int StepIndex;    // 快照属于“这一步开始之前”
        internal Game Game;
    }

    private static void ReplaySteps(Game game, ReplayRecord record, ReplayReport report, bool verbose)
    {
        var snapshots = new List<Snapshot>();
        int local = record.LocalPlayer;
        for (int s = 0; s < record.Steps.Count; s++)
        {
            var step = record.Steps[s];
            int number = s + 1;

            Game retry;
            var bridged = CompareBefore(game, record, s, report, out var diffs);
            if (bridged != null) game = bridged;
            if (diffs.Count != 0)
            {
                // 这一步之前的状态是上一步执行出来的：上一步里有记录罩不住的随机（随机目标、随机弃牌、抽样本）。
                // 回到上一步之前，换一条随机数流把这一步重做一遍。
                if ((retry = TryRetry(record, report, snapshots, s - 1, s, null)) != null) { game = retry; continue; }
                // 随机救不了：上一步之后要是有牌自己从牌库里出来了（记录里没有牌表），补种进牌库再重做。
                if ((retry = TryDeckOuts(game, record, report, snapshots, s)) != null) { game = retry; continue; }
                Fail(report, s, step.Turn, diffs);
                return;
            }
            report.StepsCompared = report.StepsMatched = s + 1;
            if (verbose)
                Console.WriteLine($"{number} turn {step.Turn} p{step.Actor} {step.Kind} {step.Source?.Card ?? "-"}"
                    + $" -> {step.Target?.Card ?? "-"} : ok");

            // 本地玩家发出了选项，日志里却没有跟来动作块，记录到这一步为止、final 和这一步之前一样：
            // 这一下没有结算（对局在同一刻结束了），没有什么可重演的。
            if (UnresolvedLastOption(game, record, s))
            {
                report.Notes.Add($"step {number}: the log has no action block for this option and nothing changed after it; nothing to replay");
                break;
            }

            snapshots.Add(new Snapshot { StepIndex = s, Game = game.CloneExact() });
            snapshots.RemoveAll(snap => snap.StepIndex < s - 1);

            CompareLegal(game, record, s, report);

            string error = ExecuteStep(game, record, s, report);
            if (error != null)
            {
                // 决定清单在挂起的选择之外是确定的，重掷随机数救不了它；只有选择本身是随机的（抽样本、发现），
                // 那时选择还挂着：单独的 choice 步回到开着它的上一步之前，动作里带着的选择回到这一步之前。
                int baseStep = HasPendingChoice(game) ? (step.Kind == "choice" ? s - 1 : s) : -1;
                var pick = DeckPick(record, s);
                (int Player, string Card, int Copies)? plant = pick.HasValue ? (pick.Value.Player, pick.Value.Card, 1) : null;
                if (baseStep >= 0 && (retry = TryRetry(record, report, snapshots, baseStep, s, plant)) != null)
                {
                    game = retry;
                    continue;
                }
                    Fail(report, s, step.Turn, new[] { error });
                return;
            }
        }

        var finalDiffs = CompareState(game, record.Final, local, report, !IsEngineRecord(record));
        if (finalDiffs.Count != 0)
        {
            report.Stage = "final";
            report.FirstMismatchStep = record.Steps.Count;
            report.FirstMismatchTurn = record.Final.Turn;
            report.Details.AddRange(finalDiffs.Select(d => $"final: {d}"));
            return;
        }
        report.StepsCompared = report.StepsMatched = record.Steps.Count;
        int recordWinner = record.Result?.Winner ?? 0;
        int engineWinner = game.Player1.PlayState == PlayState.WON ? 1 : game.Player2.PlayState == PlayState.WON ? 2 : 0;
        report.WinnerLine = $", winner {engineWinner} = record {recordWinner}";
        if (recordWinner == 0 || engineWinner == recordWinner) return;
        if (engineWinner == 0 && !AnyoneDead(record.Final))
        {
            // 日志里没有投降这一步：真实对局常常是对面投降、掉线结束的，记录的步骤到不了“分出胜负”的那一下。
            // 最后的状态都对上了，引擎的对局还开着，也没人死：这不算对不上。
            report.WinnerLine = $", record's winner {recordWinner}, the engine's game still open (it ended outside the recorded steps)";
            report.Notes.Add("the record's game ended outside the recorded steps (a concede leaves no step); the engine's game is still open");
            return;
        }
        report.Stage = "final";
        report.FirstMismatchStep = record.Steps.Count;
        report.FirstMismatchTurn = record.Final.Turn;
        report.Details.Add($"winner engine {engineWinner} vs record {recordWinner}");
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

    // 一步执行不了或状态对不上时：回到那一步之前的快照，把这一段重做一遍，第一条比过去的流算赢。两类：
    //  - 带着随机的效果（抽样本、发现、洗回）：先试“如数取走 k 个随机数”，再试换一条独立种子的流
    //    （CloneForSimulation，作用等于先取走一大把随机数）；
    //  - 记录里没有牌表，牌库里少了一张该有的牌：从牌库里发现（pick 点名的牌是 deck 里挑走的，见 DeckPick）、
    //    或者自己从牌库里跳出来的牌（见 DeckOuts）。把它补种进牌库，先照原流重做（第一次一个随机数也不取：
    //    这样的牌多是确定性地被带出来的），不对再换流。
    // 重做这一段时每一步之前都重新拍快照：后面各步再要对不上，回到的是这条流上的快照。
    // 返回重做出来的那一局；没有一条流比得过返回 null，调用方手里的那一局不动。
    private static Game TryRetry(ReplayRecord record, ReplayReport report, List<Snapshot> snapshots,
        int baseStep, int failedStep, (int Player, string Card, int Copies)? plant)
    {
        if (baseStep < 0) return null;
        var snapshot = snapshots.FirstOrDefault(snap => snap.StepIndex == baseStep);
        if (snapshot == null) return null;
        if (plant.HasValue && ReplayCapture.CardOf(plant.Value.Card) == null) return null;
        for (int k = 1; k <= 128; k++)
        {
            Game clone;
            string how;
            if (plant.HasValue)
            {
                var seeded = plant.Value;
                clone = snapshot.Game.CloneExact();
                if (!DeckScripting.Plant(clone, seeded.Player, seeded.Card, seeded.Copies)) return null;
                BurnRandom(clone, k - 1);
                how = $"{k - 1} random draws burned, {seeded.Copies} x {seeded.Card} planted in p{seeded.Player}'s deck";
            }
            else if (k <= 64)
            {
                clone = snapshot.Game.CloneExact();
                BurnRandom(clone, k);
                how = $"{k} random draws burned";
            }
            else
            {
                clone = snapshot.Game.CloneForSimulation(k - 63);
                how = $"reseeded ({k - 63})";
            }
            var taken = new List<Snapshot>();
            bool ok = true;
            for (int i = baseStep; ok && i <= failedStep; i++)
            {
                taken.Add(new Snapshot { StepIndex = i, Game = clone.CloneExact() });
                ok = ReplayOneOnClone(clone, record, i);
            }
            if (!ok) continue;
            snapshots.RemoveAll(snap => snap.StepIndex >= baseStep);   // 换了流，后面的快照都是旧局的了
            snapshots.AddRange(taken);
            report.StepsCompared = report.StepsMatched = failedStep + 1;
            report.Retries.Add($"step {failedStep + 1}: matched on retry ({how})");
            return clone;
        }
        return null;
    }

    // 取走 k 个随机数。Game.Random 是引擎内部属性，这里用一处受控的反射拿到；引擎更新时这里会显式抛错，不会悄悄算错。
    private static void BurnRandom(Game game, int draws)
    {
        if (draws <= 0) return;
        var property = typeof(Game).GetProperty("Random", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("the engine no longer exposes its random source (Game.Random)");
        if (property.GetValue(game) is not Util.DeepCloneableRandom random)
            throw new InvalidOperationException("the engine's random source is not Util.DeepCloneableRandom");
        for (int i = 0; i < draws; i++) random.Next();
    }

    // 在克隆上把一步完整走一遍（比状态、摆牌库、执行）。克隆上不写报告，行不行只看结果。
    private static bool ReplayOneOnClone(Game clone, ReplayRecord record, int s)
    {
        clone = CompareBefore(clone, record, s, null, out var diffs) ?? clone;
        return diffs.Count == 0 && ExecuteStep(clone, record, s, null) == null;
    }

    private static bool HasPendingChoice(Game game) =>
        game.Resolution.HasSuspendedEffect
        || game.Player1.Choice != null && game.Player1.Choice.ChoiceType != ChoiceType.MULLIGAN
        || game.Player2.Choice != null && game.Player2.Choice.ChoiceType != ChoiceType.MULLIGAN;

    // 这一步的选择点名的牌是从牌库里挑走的：选项取自牌库内容，而记录里没有牌表；pick 证明那张卡本来就在
    // 写记录那方的牌库里，牌库里没有就把它补种进去（TryRetry）。单独的 choice 步上生成器给这种抽牌带 "deck"
    // （没带的不算：粘液虚空之室是从手牌里选一张弃掉，恰好又抽到同名的牌）；动作里带着的选择（对手的 block 步）
    // 没有标记，看这一步里这一方是不是从牌库进了这一张，牌库底的（"bottom"）不算。
    private static (int Player, string Card)? DeckPick(ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        string pick = step.PickedCard;
        if (pick == null) return null;
        foreach (var draw in step.DrawsOf(step.Actor))
        {
            if (draw.Card == null || !ReplayCapture.SameCard(draw.Card, pick)) continue;
            if (draw.Tag == DrawEntry.Deck || step.Kind != "choice" && draw.Tag == null) return (step.Actor, pick);
        }
        return null;
    }

    // 上一步之后有牌自己从牌库里出来了（打出海盗以后 CFM_637 自己从牌库跳出来这类）：它不进手牌，不算抽牌，
    // 记录里没有它，只看得出牌库少了几张、战场上多了几张。记录里没有牌表，重演的牌库里没揭晓过的都是填充卡；
    // 结果里多出来的那张就是从牌库里出来的，补种进牌库再重做这一步（TryDeckOuts）。
    private static Game TryDeckOuts(Game game, ReplayRecord record, ReplayReport report, List<Snapshot> snapshots, int s)
    {
        foreach (var plant in DeckOuts(game, record, s))
        {
            Game retry = TryRetry(record, report, snapshots, s - 1, s, plant);
            if (retry == null) continue;
            report.Notes.Add($"step {s}: p{plant.Player}'s deck gained {plant.Copies} x {plant.Card}"
                + " (it came out of the deck by itself; the record has no deck list)");
            return retry;
        }
        return null;
    }

    private static List<(int Player, string Card, int Copies)> DeckOuts(Game game, ReplayRecord record, int s)
    {
        var plants = new List<(int, string, int)>();
        if (s == 0 || IsEngineRecord(record)) return plants;
        var step = record.Steps[s - 1];
        var actual = ReplayCapture.CaptureState(game);
        foreach (int player in new[] { 1, 2 })
        {
            var before = step.State?.Player(player);
            var after = record.Steps[s].State?.Player(player);
            var have = actual.Player(player);
            if (before == null || after == null || have == null) continue;
            // 牌库少掉的张数里，抽牌解释不了的那几张。
            int extra = before.Deck - after.Deck - step.DrawsOf(player).Count();
            if (extra <= 0) continue;
            var pairs = new[] {
                (after.Board.Select(minion => minion.Card).ToList(), have.Board.Select(minion => minion.Card).ToList()),
                (after.Hand.Where(card => card != null).ToList(), have.Hand.ToList()) };
            foreach (var (theirs, mine) in pairs)
            {
                var engineHas = Multiset(mine);
                // 按张数比（同一张牌记录里可能来了两份）：引擎少的那些补种，补到记录里来了几份。
                foreach (var gained in Multiset(theirs))
                {
                    engineHas.TryGetValue(gained.Key, out int count);
                    if (count >= gained.Value) continue;
                    if (ReplayCapture.CardOf(gained.Key) != null) plants.Add((player, gained.Key, gained.Value));
                }
            }
        }
        return plants;
    }

    // 第 s 步之前先比状态。对不上、又正是对手的一次交易留下的出入时，在克隆上补做那次交易再比：
    // 比过了返回克隆（调用方换上它），diffs 清空；否则返回 null，diffs 是原来那些出入。
    private static Game CompareBefore(Game game, ReplayRecord record, int s, ReplayReport report, out List<string> diffs)
    {
        bool log = !IsEngineRecord(record);
        diffs = CompareState(game, record.Steps[s].State, record.LocalPlayer, report, log);
        if (diffs.Count == 0) return null;
        Game trial = BridgeHiddenTrade(game, record, s, diffs);
        if (trial == null) return null;
        var after = CompareState(trial, record.Steps[s].State, record.LocalPlayer, report, log);
        if (after.Count != 0) return null;
        report?.Notes.Add($"step {s + 1}: p{3 - record.LocalPlayer} spent 1 mana on a trade before this step (a trade is a DECK_ACTION"
            + " block in the log and leaves no step); replayed as a trade of an unrevealed card");
        diffs = after;
        return trial;
    }

    // 对手的交易（可交易：花 1 法力把这张手牌放回牌库、抽一张）在日志里是 DECK_ACTION 块，不成步。记录里没有
    // 这一步，只有状态看得出：轮到他之后法力少了 1，手牌、牌库的张数和别的都没变（记录的 block_types 里也数着
    // DECK_ACTION 块）。重演时替他补做一次：把一张记录里没揭晓的手牌（引擎手里是填充卡）换成可交易的卡，照引擎的
    // 规则交易，交易完把牌库、手牌恢复成原来的填充卡——他换掉的是哪张、抽上来的是哪张，记录里都没有，
    // 能比的只有那 1 点法力。在克隆上做；不是这个样子就返回 null。
    private static Game BridgeHiddenTrade(Game game, ReplayRecord record, int s, List<string> diffs)
    {
        if (IsEngineRecord(record) || diffs.Count == 0) return null;
        int opponent = 3 - record.LocalPlayer;
        string prefix = $"p{opponent}.mana_left engine ";
        foreach (string diff in diffs)
        {
            // 只有“对手的法力少了 1”这一种出入才补；多一样别的出入都照常报。
            if (!diff.StartsWith(prefix, StringComparison.Ordinal)) return null;
            string[] ends = diff.Substring(prefix.Length).Split(" vs record ");
            if (ends.Length != 2 || !int.TryParse(ends[0], out int engine) || !int.TryParse(ends[1], out int recorded)
                || engine - recorded != 1)
                return null;
        }
        if (record.BlockTypes != null && !(record.BlockTypes.TryGetValue("DECK_ACTION", out int blocks) && blocks > 0)) return null;
        var actor = Player(game, opponent);
        if (game.CurrentPlayer != actor || HasPendingChoice(game)) return null;
        Card tradeable = TradeableCard();
        if (tradeable == null) return null;
        var known = Multiset((record.Steps[s].State?.Player(opponent)?.Hand ?? new List<string>()).Where(id => id != null));
        var unnamed = new List<IPlayable>();
        foreach (var held in actor.HandZone)
        {
            if (known.TryGetValue(held.Card.Id, out int count) && count > 0)
            {
                known[held.Card.Id] = count - 1;
                continue;
            }
            unnamed.Add(held);
        }
        // 记录此刻没点名的手里，先挑引擎里本身就可交易的那张（真实对局里换掉的就是它），没有就动一张填充卡。
        IPlayable victim = unnamed.FirstOrDefault(card => ReplayCapture.CardOf(card.Card.Id) is Card own && own[GameTag.TRADEABLE] == 1)
            ?? unnamed.FirstOrDefault(card => DeckScripting.IsFillerId(card.Card.Id));
        if (victim == null) return null;

        Game trial = game.CloneExact();
        actor = Player(trial, opponent);
        var slot = actor.HandZone.FirstOrDefault(card => card.Id == victim.Id);
        if (slot == null) return null;
        bool ownCard = ReplayCapture.CardOf(slot.Card.Id) is Card definition && definition[GameTag.TRADEABLE] == 1;
        int index = slot.ZonePosition;
        IPlayable traded = slot;
        if (!ownCard)
        {
            actor.HandZone.Remove(slot);
            actor.SetasideZone.Add(slot);
            traded = Entity.FromCard(actor, tradeable);
            actor.HandZone.Add(traded, index);
        }
        if (!Runner.Act(trial, TradeCardTask.Any(actor, traded))) return null;
        if (ownCard) return trial;   // 换掉的是它自己：它回了牌库，真实对局里也是
        // 换回牌库的那张拿走，填充卡放回它的位置：手牌、牌库里就还是清一色的填充卡。
        if (actor.DeckZone.FirstOrDefault(card => card.Id == traded.Id) is { } back)
        {
            int at = back.ZonePosition;
            actor.DeckZone.Remove(back);
            actor.SetasideZone.Add(back);
            actor.SetasideZone.Remove(slot);
            actor.DeckZone.Add(slot, at);
        }
        return trial;
    }

    private static Card _tradeableCard;

    // 任意一张引擎实现了的可交易的卡（补做对手的交易时用它）：按卡牌 ID 排序取第一张，每次是同一张。
    private static Card TradeableCard() => _tradeableCard ??= Cards.All
        .Where(card => card.Implemented && card[GameTag.TRADEABLE] == 1)
        .OrderBy(card => card.Id, StringComparer.Ordinal)
        .FirstOrDefault();

    // 一份记录里只记一次的发现（克隆上试重做时 report 为 null，不记）。
    private static void NoteOnce(ReplayReport report, string key, string text)
    {
        if (report == null || !report.Noted.Add(key)) return;
        report.Notes.Add(text);
    }

    // 执行一步（状态已经比过、快照已经拍过）：摆牌库、补手牌、找到合法的决定、执行、答这一步里带着的选择。
    // 返回 null 表示走通了；report 为 null 时不记发现。
    private static string ExecuteStep(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        int number = s + 1;
        try
        {
            string scriptError = ScriptDecks(record, s, game, report);
            if (scriptError != null) return $"cannot script step {number} (turn {step.Turn}): {scriptError}";
            // 记录点名的牌引擎没有、或者有这张卡没有行为：先记一笔，这一步之后对不上时就看得出是哪儿的事。
            // 英雄攻击和英雄技能不记：这两项按玩家认，不按卡牌 ID（皮肤英雄、皮肤技能的 ID 引擎里没有）。
            var src = step.Source;
            if (report != null && step.Kind != "choice" && src?.Card != null && src.Kind != "HERO" && src.Kind != "HERO_POWER")
            {
                Card played = ReplayCapture.CardOf(src.Card);
                if (played == null)
                    report.Notes.Add($"step {number}: the engine does not have card {src.Card} that p{step.Actor} plays");
                else if (!played.Implemented)
                    report.Notes.Add($"step {number}: the engine has card {src.Card} but no behaviour for it (p{step.Actor} plays a blank)");
            }
            string handError = EnsureHandCard(game, record, s, report);
            if (handError != null) return handError;

            var legal = Runner.Legal(game);
            string error = FindTask(game, legal, record, s, out var task);
            if (error != null) return error;
            if (!Runner.Act(game, task))
                return $"cannot replay step {number} (turn {step.Turn}): the engine rejected the action"
                    + $" ({ReplayCapture.DescribeTask(task, game)}); legal were: {DescribeLegal(game, legal)}";

            // 对手做的选择日志里和他自己的动作在同一个动作块里，记在这一步的 pick 上：动作执行完选择还挂着，接着答。
            // 一次动作可能连着几轮选择（发现两张的那类），生成器一步只存得下第一笔：第一轮照记录的 pick 答，
            // 后面的轮次照第一项答（对手选了什么日志多半也没揭晓）。pick 点名的牌不在引擎的选项里时：它是从
            // 牌库里挑来的（选项取自牌库内容）就报出去，重试的路上把它补种进牌库重做（TryRetry 的 plant）；
            // 是从随机池里发现的就照第一项答，答完把进手的那张换成点名的牌（池子随机抽，换流也抽不中），记一笔发现。
            // 引擎自己写的记录不走这条路：它的每个选择都单成一步，记录本身就是完整的。
            if (!IsEngineRecord(record) && step.Kind != "choice" && step.Actor != record.LocalPlayer)
            {
                for (int round = 0; round < 4 && HasPendingChoice(game); round++)
                {
                    var offers = Runner.Legal(game).OfType<ChooseTask>()
                        .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
                        .Where(t => NumberOf(game, t.Controller) == step.Actor).ToList();
                    if (offers.Count == 0) break;
                    string CardOfOffer(ChooseTask offer) => offer.Choices.Count != 0 && game.IdEntityDic.ContainsKey(offer.Choices[0])
                        ? game.IdEntityDic[offer.Choices[0]].Card.Id : "?";
                    string want = round == 0 ? step.PickedCard : null;
                    bool swapped = false;
                    ChooseTask chosen;
                    if (want == null)
                    {
                        chosen = offers[0];
                    }
                    else
                    {
                        chosen = offers.FirstOrDefault(offer => ReplayCapture.SameCard(CardOfOffer(offer), want));
                        if (chosen == null)
                        {
                            var deckPick = DeckPick(record, s);
                            if (deckPick.HasValue && ReplayCapture.SameCard(deckPick.Value.Card, want))
                                return $"cannot replay step {number} (turn {step.Turn}): pick {want} is not among the engine's"
                                    + $" offers [{string.Join(", ", offers.Select(CardOfOffer))}]";
                            chosen = offers[0];
                            swapped = true;
                        }
                    }
                    var handBefore = Player(game, step.Actor).HandZone.Select(card => card.Id).ToHashSet();
                    if (!Runner.Act(game, chosen))
                        return $"cannot replay step {number} (turn {step.Turn}): the engine rejected the answer to the choice";
                    if (swapped)
                    {
                        string swapError = SwapEnteredCard(game, handBefore, step.Actor, want, report, number);
                        if (swapError != null) return $"cannot replay step {number} (turn {step.Turn}): {swapError}";
                        NoteOnce(report, $"pick {want}", $"step {number}: the record's pick {want} was not among the engine's offers"
                            + " (a discover from a random pool the replay cannot draw); answered with the first offer and put"
                            + $" {want} in its place");
                    }
                }
            }
            return null;
        }
        catch (Exception caught) when (caught is InvalidOperationException or ArgumentException or NullReferenceException)
        {
            return $"the engine threw {caught.GetType().Name} at step {number} (turn {step.Turn}): {caught.Message}";
        }
    }

    // —— E4：可见状态 ——

    // report 为 null 时不记发现（在克隆上试重做）。logRecord 是日志生成的记录：两处放松，手牌里引擎没有的卡
    // （CompareHand）和武器耐久的基数（CompareWeapon）。skipHiddenStart：开局那一刻的牌库张数、血量、护甲不比，
    // 它们取决于整副牌表，记录里没有，随后照记录定下来（AdoptStart）。
    private static List<string> CompareState(Game game, StateInfo expected, int localPlayer, ReplayReport report = null,
        bool logRecord = false, bool skipHiddenStart = false)
    {
        var diffs = new List<string>();
        if (expected == null) return diffs;
        var actual = ReplayCapture.CaptureState(game);
        if (actual.Turn != expected.Turn)
            diffs.Add($"turn engine {actual.Turn} vs record {expected.Turn}");
        foreach (int p in new[] { 1, 2 })
        {
            string x = $"p{p}";
            var a = actual.Player(p);
            var e = expected.Player(p);
            if (e == null) continue;
            if (a.Mana != e.Mana) diffs.Add($"{x}.mana engine {a.Mana} vs record {e.Mana}");
            if (a.ManaLeft != e.ManaLeft) diffs.Add($"{x}.mana_left engine {a.ManaLeft} vs record {e.ManaLeft}");
            CompareHero(x, a.Hero, e.Hero, diffs, skipHiddenStart);
            CompareBoard(x, a, e, diffs);
            CompareHand(x, a, e, p == localPlayer, diffs, report, logRecord);
            if (!skipHiddenStart && a.Deck != e.Deck) diffs.Add($"{x}.deck engine {a.Deck} vs record {e.Deck}");
            if (a.Secrets != e.Secrets) diffs.Add($"{x}.secrets engine {a.Secrets} vs record {e.Secrets}");
            if (a.Power != null && e.Power != null && a.Power.Used != e.Power.Used)
                diffs.Add($"{x}.power.used engine {a.Power.Used} vs record {e.Power.Used}");
            Weapon weapon = Player(game, p).Hero.Weapon;
            CompareWeapon(x, a.Weapon, e.Weapon, weapon == null ? 0 : weapon[GameTag.DURABILITY] - weapon.Durability, logRecord, report, diffs);
        }
        return diffs;
    }

    // 血量是减过 DAMAGE 的（受伤只改 DAMAGE），直接和引擎现在的血量比。
    private static void CompareHero(string x, HeroState a, HeroState e, List<string> diffs, bool skipHiddenStart)
    {
        // 英雄牌 ID 不比（皮肤）：记录 HERO_07a、引擎 HERO_07 说的是同一个英雄。
        if (e == null) return;
        if (!skipHiddenStart && a.Health != e.Health) diffs.Add($"{x}.hero.health engine {a.Health} vs record {e.Health}");
        if (!skipHiddenStart && a.Armor != e.Armor) diffs.Add($"{x}.hero.armor engine {a.Armor} vs record {e.Armor}");
        if (a.Attack != e.Attack) diffs.Add($"{x}.hero.atk engine {a.Attack} vs record {e.Attack}");
        if (a.Frozen != e.Frozen) diffs.Add($"{x}.hero.frozen engine {a.Frozen} vs record {e.Frozen}");
        if (a.Immune != e.Immune) diffs.Add($"{x}.hero.immune engine {a.Immune} vs record {e.Immune}");
    }

    private static void CompareBoard(string x, PlayerState a, PlayerState e, List<string> diffs)
    {
        var engineBoard = a.Board ?? new List<MinionState>();
        var recordBoard = e.Board ?? new List<MinionState>();
        if (engineBoard.Count != recordBoard.Count)
            diffs.Add($"{x}.board engine {engineBoard.Count} minions vs record {recordBoard.Count}");
        int last = Math.Min(engineBoard.Count, recordBoard.Count);
        for (int i = 0; i < last; i++)
        {
            var m = engineBoard[i];
            var r = recordBoard[i];
            string f = $"{x}.board[{i + 1}]";
            if (!ReplayCapture.SameCard(m.Card, r.Card)) diffs.Add($"{f}.card engine {m.Card} vs record {r.Card}");
            if (m.Kind != r.Kind) diffs.Add($"{f}.kind engine {m.Kind} vs record {r.Kind}");
            if (m.Attack != r.Attack) diffs.Add($"{f}.atk engine {m.Attack} vs record {r.Attack}");
            if (m.Health != r.Health) diffs.Add($"{f}.health engine {m.Health} vs record {r.Health}");
            if (m.Pos != r.Pos) diffs.Add($"{f}.pos engine {m.Pos} vs record {r.Pos}");
            Flag(f, "taunt", m.Taunt, r.Taunt, diffs);
            Flag(f, "shield", m.Shield, r.Shield, diffs);
            Flag(f, "stealth", m.Stealth, r.Stealth, diffs);
            Flag(f, "frozen", m.Frozen, r.Frozen, diffs);
            Flag(f, "silenced", m.Silenced, r.Silenced, diffs);
            Flag(f, "immune", m.Immune, r.Immune, diffs);
            Flag(f, "exhausted", m.Exhausted, r.Exhausted, diffs);
            Flag(f, "reborn", m.Reborn, r.Reborn, diffs);
            Flag(f, "windfury", m.Windfury, r.Windfury, diffs);
        }
    }

    private static void CompareHand(string x, PlayerState a, PlayerState e, bool indexWise, List<string> diffs,
        ReplayReport report, bool logRecord)
    {
        var engineHand = a.Hand;
        var recordHand = e.Hand ?? new List<string>();
        int engineCount = engineHand.Count;
        if (engineCount != recordHand.Count)
            diffs.Add($"{x}.hand engine {engineCount} cards vs record {recordHand.Count}");
        // 引擎没有的卡只会出现在日志生成的记录里：这张牌重演不出来，占位的是一张填充卡。这里放过去，只记一笔发现；
        // 到它被打出来、或者它的效果该发生的那一步才对不上，报在那儿。
        bool Missing(int i) => logRecord && i < recordHand.Count && recordHand[i] != null
            && ReplayCapture.CardOf(recordHand[i]) == null;
        void StandIn(int i) => NoteOnce(report, $"{x}.hand {recordHand[i]}",
            $"the engine does not have card {recordHand[i]} that sits in {x}'s hand; a filler card stands in until it is played");
        if (indexWise)
        {
            // 本地方：手牌顺序日志里是确切的，按下标比；null 项（没揭晓）跳过。费用只比记录里有的。
            int last = Math.Min(engineCount, recordHand.Count);
            for (int i = 0; i < last; i++)
            {
                if (recordHand[i] == null) continue;
                if (ReplayCapture.SameCard(engineHand[i], recordHand[i])) continue;
                if (!Missing(i))
                {
                    diffs.Add($"{x}.hand[{i + 1}] engine {engineHand[i]} vs record {recordHand[i]}");
                    continue;
                }
                // 占位的只能是填充卡；那个位置上要是别的牌，说明手牌错位了，照常报。
                if (DeckScripting.IsFillerId(engineHand[i])) StandIn(i);
                else diffs.Add($"{x}.hand[{i + 1}] engine {engineHand[i]} vs record {recordHand[i]}");
            }
            var costs = e.Costs;
            for (int i = 0; i < last; i++)
                if (!Missing(i) && costs != null && i < costs.Count && costs[i] is int want && want != a.Costs[i])
                    diffs.Add($"{x}.costs[{i + 1}] engine {a.Costs[i]} vs record {want}");
        }
        else
        {
            // 对手的手牌：日志不记换位，顺序是推测的，按集合比——张数要相等，记录里已揭晓的 ID（非 null）
            // 都要在引擎手里。没揭晓的那些引擎手里是什么都行：日志生成的记录里它们是 null，对手随机发现的牌
            // 重演时多半是另一张，要到打出来才看得出（见 EnsureHandCard）。
            var engine = Multiset(engineHand);
            var record = Multiset(recordHand.Where((id, i) => id != null && !Missing(i)));
            foreach (var pair in record)
                if (!engine.TryGetValue(pair.Key, out int have) || have < pair.Value)
                    diffs.Add($"{x}.hand engine is missing {pair.Value} x {pair.Key} the record knows");
            for (int i = 0; i < recordHand.Count; i++)
                if (Missing(i)) StandIn(i);
            if (e.Costs != null)
            {
                var engineCosts = Multiset(a.Costs.Select(cost => (int?)cost));
                for (int i = 0; i < e.Costs.Count; i++)
                {
                    if (e.Costs[i] is not int want || Missing(i)) continue;
                    if (engineCosts.TryGetValue(want, out int have) && have > 0) engineCosts[want] = have - 1;
                    else diffs.Add($"{x}.costs engine has no card costing {want} the record knows");
                }
            }
        }
    }

    private static Dictionary<string, int> Multiset(IEnumerable<string> ids)
    {
        var counts = new Dictionary<string, int>();
        foreach (string id in ids) counts[id] = counts.GetValueOrDefault(id) + 1;
        return counts;
    }

    private static Dictionary<int?, int> Multiset(IEnumerable<int?> values)
    {
        var counts = new Dictionary<int?, int>();
        foreach (int? value in values) counts[value] = counts.GetValueOrDefault(value) + 1;
        return counts;
    }

    // 武器的耐久。引擎自己写的记录记的是剩下的耐久，照数比。日志生成的记录里没有基数：记录里每把武器装上时
    // 都是 0，之后每用一下 −1、−2（卡表里它们是 3 点、1 点），也就是只记了用掉几点。所以日志记录另认一种对法：
    // 引擎用掉的耐久（DURABILITY 标签减剩下的）等于记录里耐久的相反数。耐久加过也成立（加的是 DURABILITY）。
    // 这个样子第一次碰见时记一笔发现。
    private static void CompareWeapon(string x, WeaponState a, WeaponState e, int engineDamage, bool logRecord,
        ReplayReport report, List<string> diffs)
    {
        if (a == null && e == null) return;
        if (a == null || e == null)
        {
            diffs.Add($"{x}.weapon engine {(a == null ? "none" : a.Card)} vs record {(e == null ? "none" : e.Card)}");
            return;
        }
        if (!ReplayCapture.SameCard(a.Card, e.Card)) diffs.Add($"{x}.weapon.card engine {a.Card} vs record {e.Card}");
        if (a.Attack != e.Attack) diffs.Add($"{x}.weapon.atk engine {a.Attack} vs record {e.Attack}");
        if (a.Durability == e.Durability) return;
        if (!logRecord || engineDamage != -e.Durability)
        {
            diffs.Add($"{x}.weapon.durability engine {a.Durability} vs record {e.Durability}");
            return;
        }
        NoteOnce(report, "weapon durability", $"{x}'s weapon {e.Card}: the record says durability {e.Durability} where the engine has {a.Durability};"
            + " log-derived records carry no durability base (a weapon starts at 0 and counts down), so durability is compared as points used");
    }

    private static void Flag(string field, string name, bool engine, bool record, List<string> diffs)
    {
        if (engine != record) diffs.Add($"{field}.{name} engine {engine} vs record {record}");
    }

    // —— E5：合法动作清单（发现，不算对不上） ——

    private static void CompareLegal(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        if (step.Legal == null || step.Kind is not ("option" or "end_turn") || step.Actor != record.LocalPlayer) return;
        // 英雄和英雄技能只按类型比（记录里可能是皮肤的 ID）；幸运币的几种 ID 算同一张。
        string Normalize(string[] entry) => entry == null || entry.Length < 1 ? ""
            : entry[0] is "HERO" or "HERO_POWER" ? entry[0]
            : $"{entry[0]} {(entry.Length > 1 && entry[1] != null ? ReplayCapture.EngineId(entry[1]) : "-")}";
        var want = step.Legal.Select(Normalize).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var have = ReplayCapture.LegalSignature(Runner.Legal(game)).Select(Normalize).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var engineOnly = have.Except(want).ToList();
        var recordOnly = want.Except(have).ToList();
        if (engineOnly.Count == 0 && recordOnly.Count == 0) return;
        report.LegalFindings.Add($"step {s + 1}: legal actions differ: engine has [{string.Join(", ", engineOnly)}]"
            + $" not in the record; record has [{string.Join(", ", recordOnly)}] the engine does not offer");
    }

    // —— 牌库摆位：先底段后顶部 ——

    private static string ScriptDecks(ReplayRecord record, int s, Game game, ReplayReport report)
    {
        var step = record.Steps[s];
        var reserved = new HashSet<int>();
        // 引擎没有的卡摆不了，记一笔；抽到它时状态会对不上。
        if (report != null)
            foreach (string id in (step.Draws ?? new List<DrawEntry>()).Select(draw => draw.Card)
                .Concat((step.DeckBottom?.Values ?? Enumerable.Empty<List<string>>()).SelectMany(ids => ids).ToList()))
                if (id != null && ReplayCapture.CardOf(id) == null)
                    report.Notes.Add($"step {s + 1}: the engine does not have card {id} that the record names");
        foreach (int player in new[] { 1, 2 })
        {
            var segment = step.DeckBottomOf(player);
            if (segment == null || segment.Count == 0) continue;
            // 挑选（打出 WW_092）那一步的 deck_bottom 是选择提供出来的次序，第一张在最底下；交换（打出 TSC_908）
            // 那一步是从这一段的上面往下面排，最后一张在最底下。按打出的牌分。
            bool offers = ReplayCapture.SameCard(step.Source?.Card, RecordedGame.FrackingCardId);
            string error = offers
                ? DeckScripting.ScriptBottomOffers(game, Player(game, player), segment, reserved)
                : DeckScripting.ScriptBottom(game, Player(game, player), segment, reserved);
            if (error != null) return $"p{player}'s deck bottom: {error}";
        }
        foreach (int player in new[] { 1, 2 })
        {
            // draws 带第三项的不摆到牌库顶："bottom" 已经由 deck_bottom 摆在牌库底，"deck" 是从牌库中间挑走的（见 DeckPick）。
            var tops = step.DrawsOf(player).Where(entry => entry.Tag == null).Select(entry => entry.Card).ToList();
            if (tops.Count == 0) continue;
            string error = DeckScripting.ScriptTop(game, Player(game, player), tops, reserved);
            if (error != null) return $"p{player}'s deck top: {error}";
        }
        return null;
    }

    // 对手打出的手牌，日志到打出时才揭晓。重演时引擎手里那张可能是随机生成的另一张（发现、随机给牌），
    // 或者引擎根本没生成出来。记录说此刻手里有它而引擎手里没有：照记录换进来，换掉一张记录里没揭晓的牌，
    // 手牌张数不变。这是重放时照记录补的，记一笔发现，不算对不上。
    private static string EnsureHandCard(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        if (step.Kind == "choice" || step.Actor == record.LocalPlayer || step.Source?.Zone != "HAND" || step.Source.Card == null)
            return null;
        var actor = Player(game, step.Actor);
        string want = step.Source.Card;
        if (actor.HandZone.Any(card => ReplayCapture.SameCard(card.Card.Id, want))) return null;
        Card card = ReplayCapture.CardOf(want);
        if (card == null) return $"cannot replay step {s + 1} (turn {step.Turn}): p{step.Actor} plays {want}: the engine does not have this card";
        var known = Multiset((step.State?.Player(step.Actor)?.Hand ?? new List<string>()).Where(id => id != null));
        var engineCards = actor.HandZone.Select(item => (IPlayable)item).ToList();
        IPlayable victim = null;
        foreach (var held in engineCards)
        {
            string id = held.Card.Id;
            if (known.TryGetValue(id, out int count) && count > 0)
            {
                known[id] = count - 1;
                continue;
            }
            // 引擎手里多出来、记录没揭晓的那几张里，优先换记录说的那个手牌位置上的。
            if (victim == null || step.Source.Pos == held.ZonePosition + 1) victim = held;
            if (step.Source.Pos == held.ZonePosition + 1) break;
        }
        // 手里的牌记录都点名了，没有能换的：不补，照常去找合法的决定，找不到就在那儿报。
        if (victim == null) return null;
        int index = victim.ZonePosition;
        actor.HandZone.Remove(victim);
        actor.SetasideZone.Add(victim);
        var created = Entity.FromCard(actor, card);
        actor.HandZone.Add(created, index);
        report?.Notes.Add($"step {s + 1}: p{step.Actor} plays {want}: the replay's hand did not hold it (it was generated at random), put in place of an unrevealed card");
        // 换进来的牌带着引擎默认的费用；这一下出不起时（记录里出得起，费用被重演看不见的效果降过——
        // 发现降费那类），把费用设成现在剩的法力。设多了还是出不起、设少了之后法力对不上，都会报在那一步。
        if (created.Cost > actor.RemainingMana)
        {
            int had = created.Cost;
            created.Cost = Math.Max(0, actor.RemainingMana);
            report?.Notes.Add($"step {s + 1}: {want}'s cost clamped from {had} to {created.Cost}"
                + " (the record plays it with less mana than the engine's price; the reduction came from an effect the replay cannot see)");
        }
        return null;
    }

    // 答完选择后这一下进手的那张（不在 handBefore 里的）换成 pick 点名的牌：发现池是随机的，重放抽不中
    // 就照记录补。进手的就是 pick 点名的那张、没有新进手的（选完直接施放那类）、或者引擎根本没有 pick
    // 点名的这张卡时什么都不做（最后那种记一笔发现，对不上会在那张牌露面的那一步报出来）。
    private static string SwapEnteredCard(Game game, HashSet<int> handBefore, int playerNumber, string want, ReplayReport report, int number)
    {
        var actor = Player(game, playerNumber);
        Card card = ReplayCapture.CardOf(want);
        if (card == null)
        {
            NoteOnce(report, $"missing pick {want}", $"step {number}: the engine does not have card {want} that the record picks");
            return null;
        }
        IPlayable drawn = null;
        foreach (var held in actor.HandZone)
            if (!handBefore.Contains(held.Id) && !ReplayCapture.SameCard(held.Card.Id, want)) { drawn = held; break; }
        if (drawn == null) return null;
        int index = drawn.ZonePosition;
        actor.HandZone.Remove(drawn);
        actor.SetasideZone.Add(drawn);
        var created = Entity.FromCard(actor, card);
        actor.HandZone.Add(created, index);
        return null;
    }

    // —— E3：把记录里的一步对到引擎的合法决定 ——

    private static string FindTask(Game game, IReadOnlyList<PlayerTask> legal, ReplayRecord record, int s, out PlayerTask found)
    {
        found = null;
        var step = record.Steps[s];
        int number = s + 1;
        switch (step.Kind)
        {
            case "end_turn":
            {
                int current = NumberOf(game, game.CurrentPlayer);
                if (current != step.Actor)
                    return $"cannot replay step {number} (turn {step.Turn}): it is p{current}'s turn in the engine";
                found = legal.OfType<EndTurnTask>().FirstOrDefault(t => NumberOf(game, t.Controller) == step.Actor);
                if (found == null)
                    return $"cannot replay step {number} (turn {step.Turn}): p{step.Actor} cannot end the turn now; legal were: {DescribeLegal(game, legal)}";
                return null;
            }
            case "choice":
            {
                // 挂着的选择有两种：GENERAL（发现、样本）和 TARGET（效果接着问目标），都按同一份记录答。
                string error = FindPick(game, record, s, out found);
                return error == null ? null : $"cannot replay step {number} (turn {step.Turn}): {error}";
            }
            default:
                return MatchAction(game, legal, record, s, out found);
        }
    }

    // 在挂着的选择里找记录选中的那一张：pick 是选中的牌的卡牌 ID，没揭晓（null）时随便哪一张都行。
    private static string FindPick(Game game, ReplayRecord record, int s, out PlayerTask found)
    {
        found = null;
        var step = record.Steps[s];
        var offers = Runner.Legal(game).OfType<ChooseTask>()
            .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
            .Where(t => NumberOf(game, t.Controller) == step.Actor).ToList();
        if (offers.Count == 0)
            return $"no choice is pending for p{step.Actor} in the engine";
        string want = step.PickedCard;
        if (want == null)
        {
            found = offers[0];
            return null;
        }
        string CardOf(ChooseTask offer) => offer.Choices.Count != 0 && game.IdEntityDic.ContainsKey(offer.Choices[0])
            ? game.IdEntityDic[offer.Choices[0]].Card.Id : "?";
        found = offers.FirstOrDefault(offer => ReplayCapture.SameCard(CardOf(offer), want));
        if (found == null)
            return $"pick {want} is not among the engine's offers [{string.Join(", ", offers.Select(CardOf))}]";
        return null;
    }

    // option（本地玩家的选项）和 block（对手在顶层发起的动作块）都按来源对。
    private static string MatchAction(Game game, IReadOnlyList<PlayerTask> legal, ReplayRecord record, int s, out PlayerTask found)
    {
        found = null;
        var step = record.Steps[s];
        int number = s + 1;
        var src = step.Source;
        if (src == null) return $"cannot replay step {number}: the step has no source";
        var actor = Player(game, step.Actor);
        if (HasPendingChoice(game))
            return $"cannot replay step {number} (turn {step.Turn}): a choice is still pending in the engine but the record's step"
                + $" is not a choice; legal were: {DescribeLegal(game, legal)}";
        int current = NumberOf(game, game.CurrentPlayer);
        if (current != step.Actor)
            return $"cannot replay step {number} (turn {step.Turn}): it is p{current}'s turn in the engine";
        if (src.Card == null)
            return $"cannot replay step {number} (turn {step.Turn}): the record does not name the card p{step.Actor} acts with"
                + " (it was never revealed in the log)";

        string targetError = ResolveTarget(game, step, out var target);
        if (targetError != null) return $"cannot replay step {number} (turn {step.Turn}): {targetError}";
        bool wantsTarget = step.Target != null;

        if (src.Kind == "HERO" && src.Zone != "HAND")
        {
            // 英雄攻击：HeroAttackTask 没有来源实体，攻的就是行动方的英雄。
            var attacks = legal.OfType<HeroAttackTask>().Where(t => t.Controller == actor).ToList();
            found = attacks.FirstOrDefault(t => t.ActionTarget == target)
                ?? (wantsTarget ? null : attacks.FirstOrDefault());
            return found == null ? NoMatch(game, legal, step, number) : null;
        }
        if (src.Kind == "HERO_POWER")
        {
            // 英雄技能只按玩家认（皮肤记录里的技能 ID 和引擎的不同）；目标用来挑。
            var powers = legal.OfType<HeroPowerTask>().Where(t => t.Controller == actor).ToList();
            found = powers.FirstOrDefault(t => t.ActionTarget == target)
                ?? (wantsTarget ? null : powers.FirstOrDefault());
            return found == null ? NoMatch(game, legal, step, number) : null;
        }
        if (src.Kind == "STARSHIP")
        {
            // 发射星舰：等待发射的船不建实体，记录里是造出来的 STARSHIP 来源（RecordedGame.SourceRef）；按玩家认，
            // 船的卡牌 ID 用来挑（哪一艘只看主人的职业，正常只有一种）。
            var launches = legal.OfType<LaunchStarshipTask>().Where(t => t.Controller == actor).ToList();
            found = launches.FirstOrDefault(t => step.PickedCard != null && ReplayCapture.SameCard(t.Ship.Id, step.PickedCard))
                ?? launches.FirstOrDefault();
            return found == null ? NoMatch(game, legal, step, number) : null;
        }
        if (src.Zone == "HAND")
        {
            // 出手牌（引擎把少数手牌当“激活”给，比如 BE_017 这类：来源对上就行）。
            var same = legal.Where(t => t.Controller == actor && t.Source != null && t.Source.Zone != null
                && t.Source.Zone.Type == Zone.HAND && ReplayCapture.SameCard(t.Source.Card.Id, src.Card));
            // 没有动作块的是交易（日志里是 DECK_ACTION 块，目标就是它自己）这类不出牌的动作：先认交易、备战、手牌动作（熔锻），
            // 认不到再当出牌（对局在选项发出后同一刻结束，那一下没有块、也没结算，见 UnresolvedLastOption）。
            IOrderedEnumerable<PlayerTask> ordered = step.Block == null
                ? same.OrderByDescending(t => t is TradeCardTask).ThenByDescending(t => t is PrepareCardTask).ThenByDescending(t => t is HandActionTask).ThenByDescending(t => t is PlayCardTask)
                : same.OrderByDescending(t => t is PlayCardTask);
            int? zonePosition = PlayedZonePosition(record, s);
            found = ordered
                .ThenByDescending(t => wantsTarget && t.ActionTarget == target)
                .ThenByDescending(t => t is PlayCardTask play && play.Source is (Minion or BoardObject)
                    && zonePosition is int position && play.ZonePosition == position)
                .FirstOrDefault();
            if (found == null || wantsTarget && found.ActionTarget != target) return NoMatch(game, legal, step, number);
            return null;
        }
        if (src.Zone == "PLAY" && src.Kind is "MINION" or "LOCATION")
        {
            var source = BoardAt(actor, src.Pos);
            if (source == null || !ReplayCapture.SameCard(source.Card.Id, src.Card))
                source = actor.BoardZone.Slots.FirstOrDefault(card => ReplayCapture.SameCard(card.Card.Id, src.Card));
            if (source == null)
                return $"cannot replay step {number} (turn {step.Turn}): p{step.Actor} has no {src.Kind} {src.Card} on the board";
            found = legal.Where(t => t.Controller == actor && t.Source == source)
                // 有目标就是攻击，没有目标才是它自己的激活（古神、地标那类）。泰坦的 pick 说的是哪个技能，排在最前。
                .OrderByDescending(t => wantsTarget ? t.ActionTarget == target : t is not MinionAttackTask)
                .ThenByDescending(t => t is TitanTask titanUse && step.PickedCard != null
                    && ReplayCapture.SameCard(titanUse.Ability.Id, step.PickedCard))
                .FirstOrDefault();
            if (found == null || wantsTarget && found.ActionTarget != target) return NoMatch(game, legal, step, number);
            return null;
        }
        // 别的来源（墓地里、牌库里的牌发起的动作）：只按卡牌 ID 对。
        found = legal.FirstOrDefault(t => t.Controller == actor && t.Source != null && ReplayCapture.SameCard(t.Source.Card.Id, src.Card));
        return found == null ? NoMatch(game, legal, step, number) : null;
    }

    private static string NoMatch(Game game, IReadOnlyList<PlayerTask> legal, StepInfo step, int number)
    {
        string verb = step.Source?.Zone == "HAND" ? "plays"
            : step.Source?.Kind is "MINION" or "HERO" ? "attacks"
            : step.Source?.Kind == "HERO_POWER" ? "uses"
            : step.Source?.Kind == "LOCATION" ? "activates" : "acts with";
        string target = step.Target == null ? "-" : $"p{step.Target.Player} {step.Target.Card ?? step.Target.Kind}";
        return $"cannot replay step {number} (turn {step.Turn}): p{step.Actor} {verb} {step.Source?.Card ?? "-"} -> {target};"
            + $" legal were: {DescribeLegal(game, legal)}";
    }

    private static string DescribeLegal(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var items = legal.Select(t => ReplayCapture.DescribeTask(t, game)).ToList();
        return "[" + string.Join("; ", items.Take(20)) + (items.Count > 20 ? "; ..." : "") + "]";
    }

    // 摆的位置：记录的 position 是客户端的 selectedPosition，战场从左数第几个（1 起），引擎的 ZonePosition 从 0 数。
    // 对手打出随从、地标时日志没有这一项：看这一步之后的战场。它插在原来的随从之间，原来的随从次序不变、只是
    // 往后挪。之后的战场只多它一张时，去掉它正好是之前的战场，去掉的那一位就是；多出来好几张时（战吼召唤的排在
    // 它后面），它在从左往右第一个和原来不一样的位置上，扣掉它和后面召唤出来的，剩下的和原来一样。
    // 两种都认不出来就不管（引擎按默认位置摆），对不上就报。
    private static int? PlayedZonePosition(ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        if (step.Source == null || step.Source.Card == null) return null;
        if (step.Position is int position) return position > 0 ? position - 1 : null;
        var before = step.State?.Player(step.Actor)?.Board;
        var after = (s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final)?.Player(step.Actor)?.Board;
        if (before == null || after == null || after.Count <= before.Count) return null;
        bool Same(MinionState left, MinionState right) =>
            ReplayCapture.SameCard(left.Card, right.Card) && left.Kind == right.Kind;
        bool IsThePlayed(MinionState minion) =>
            ReplayCapture.SameCard(minion.Card, step.Source.Card) && minion.Kind == step.Source.Kind;
        if (after.Count == before.Count + 1)
            for (int i = 0; i < after.Count; i++)
            {
                if (!IsThePlayed(after[i])) continue;
                bool same = true;
                for (int j = 0; j < after.Count && same; j++)
                {
                    if (j == i) continue;
                    int rest = j < i ? j : j - 1;
                    same = Same(after[j], before[rest]);
                }
                if (same) return i;
            }
        int extra = after.Count - before.Count - 1;
        for (int i = 0; i <= before.Count; i++)
        {
            if (i < before.Count && Same(after[i], before[i])) continue;
            if (!IsThePlayed(after[i])) return null;
            for (int j = i; j < before.Count; j++)
                if (!Same(after[j + 1 + extra], before[j])) return null;
            return i;
        }
        return null;
    }

    // 目标参照落到引擎实体：kind HERO 就是那方的英雄（卡牌 ID 忽略，皮肤）；PLAY 上的 MINION/LOCATION
    // 是那方战场第 pos 个；HAND 是那方手牌第 pos 张；SECRET 是那方第 pos 个奥秘。记录给出非 null 的卡牌 ID 时
    // 必须对得上：那个位置上的不是它，就按卡牌 ID 再找一次（日志不记对手手牌里的位置变动，位置可能是旧的）。
    private static string ResolveTarget(Game game, StepInfo step, out IPlayable target)
    {
        target = null;
        var t = step.Target;
        if (t == null) return null;
        var player = t.Player is int owner ? Player(game, owner) : Player(game, step.Actor);
        IPlayable entity;
        if (t.Kind == "HERO") entity = player.Hero;
        else if (t.Zone == "HAND") entity = t.Pos >= 1 && t.Pos <= player.HandZone.Count ? player.HandZone[t.Pos - 1] : null;
        else if (t.Zone == "PLAY") entity = t.Pos >= 1 && t.Pos <= player.BoardZone.Slots.Count ? player.BoardZone.Slots[t.Pos - 1] : null;
        else if (t.Zone == "SECRET") entity = player.SecretZone.FirstOrDefault(secret => secret.ZonePosition + 1 == t.Pos);
        else entity = null;
        if (entity != null && t.Card != null && t.Kind != "HERO" && !ReplayCapture.SameCard(entity.Card.Id, t.Card))
        {
            IPlayable byCard = t.Zone == "HAND"
                ? player.HandZone.FirstOrDefault(card => ReplayCapture.SameCard(card.Card.Id, t.Card))
                : t.Zone == "PLAY" ? player.BoardZone.Slots.FirstOrDefault(card => ReplayCapture.SameCard(card.Card.Id, t.Card)) : null;
            if (byCard == null)
                return $"the record's target does not match the engine (engine {entity.Card.Id} vs record {t.Card} at p{t.Player} {t.Zone}/{t.Kind}@{t.Pos})";
            entity = byCard;
        }
        if (entity == null)
            return $"the record points at a target the engine does not have (p{t.Player} {t.Zone}/{t.Kind}@{t.Pos} {t.Card ?? ""})";
        target = entity;
        return null;
    }

    private static IPlayable BoardAt(Controller player, int pos)
    {
        var slots = player.BoardZone.Slots;
        return pos >= 1 && pos <= slots.Count ? slots[pos - 1] : null;
    }

    private static Controller Player(Game game, int number) => number == 1 ? game.Player1 : game.Player2;

    private static int NumberOf(Game game, Controller player) => player == game.Player1 ? 1 : 2;
}
