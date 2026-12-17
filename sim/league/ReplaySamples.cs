using System.Text.Json;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

// 重放记录 → 样本文件（solostone-samples/2）。负责人真实对局的记录（solostone-replay/1，replay_from_log.py
// 从 Power.log 转出来的，或引擎自己录的）走 ReplayPlayer 的重放——局面逐步照记录校齐，每个决定（换牌、
// 打出、攻击、英雄技能、回合结束、选择）在动作执行前取观察和答案，写成两个座位的 .ls2。
// 文件的 tag 带 owner-replay：evaluate 读到这个 tag 就把它的吻合率作为「负责人吻合率」一行报出来。
// 重放走「接着比」模式：做不了的决定不写样本，按数和原因报出来（不静默）。
// 答案的写法和 RecordingPolicy 一致：普通决定是合法清单的下标，换牌是「留」的位掩码；阶段 1（换牌）、3（普通）。
public static class ReplaySamples
{
    public sealed class Result
    {
        public string[] Files;
        public int[] Decisions;
        // 重放做不了的决定数（步数口径：该走的 option/end_turn/choice 步 + 有记录的换牌，减去实际写下的）
        public int Skipped;
        public List<string> Notes = new();
    }

    public static Result Convert(ReplayRecord record, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var result = new Result { Decisions = new int[2] };
        // 原型对：记录内嵌的牌表按「同一批卡牌 ID」对元数据文件的牌表清单，对上的是哪个原型就是哪个；
        // 对不上（或记录没带牌表）就是 -1，候选行仍按对方的职业摆。
        var deckLists = DeckList.AllFromMetaFile(DeckList.FindFile("data/league/wild-meta-2026-12.json"));
        int arch1 = ArchetypeOf(record, 1, deckLists, result.Notes);
        int arch2 = ArchetypeOf(record, 2, deckLists, result.Notes);

        string baseName = $"{record.Source?.Session ?? "record"}-{record.Source?.Game.ToString() ?? "0"}";
        var streams = new[] { new MemoryStream(), new MemoryStream() };
        var writers = new SampleWriter[2];
        var steps = new int[2];
        for (int seat = 0; seat < 2; seat++)
            writers[seat] = new SampleWriter(streams[seat], $"owner-replay-{baseName}");

        int emitted = 0;
        // 重试会把同一步重执行一遍：一个决定只采第一次（按「行动方 + 步号」去重，换牌的步号记 -1）。
        var seen = new HashSet<(int Actor, int Step)>();
        void Emit(ReplayDecision point)
        {
            int seat = point.Actor - 1;
            if (seat is not (0 or 1)) throw new InvalidOperationException($"the record's actor p{point.Actor} is not seat 1 or 2");
            if (!seen.Add((point.Actor, point.Mulligan ? -1 : point.StepIndex))) return;
            // 座位号就是 Controller.PlayerId（1、2）；别拿 Controller.Id（实体号）当座位。
            Controller actor = point.Game.Player1.PlayerId == point.Actor ? point.Game.Player1 : point.Game.Player2;
            Observation observation = Observation.Build(point.Game, actor, point.Legal);
            int label = observation.Mulligan
                ? RecordingPolicy.KeepOrIndex(observation, point.Chosen, point.Legal)
                : IndexOf(point.Legal, point.Chosen);
            if (label < 0) throw new InvalidOperationException($"the record's action at turn {point.Game.Turn} is not among the engine's legal list");
            if (observation.Overflow || (label >= observation.Actions && !observation.Mulligan))
            {
                result.Skipped++;
                return;
            }
            writers[seat].Decision(steps[seat]++, seat + 1, point.Game.Turn, observation, label,
                observation.Mulligan ? 1 : 3, float.NaN);
            result.Decisions[seat]++;
            emitted++;
        }

        ReplayReport report = ReplayPlayer.Replay(record, verbose: false, continueOnMismatch: true, onDecision: Emit);

        // 做不了的决定按步数口径对账：记录里每个 option/end_turn/choice 步一个决定、有记录的换牌一家一个；
        // 钩子没认到的才算「重放没走到」，写入规则主动跳过的已经数在 Skipped 里，不重复计。
        var expectedSteps = new List<StepInfo>(record.Steps ?? new List<StepInfo>());
        var unseen = expectedSteps.Select((step, index) => (step, index))
            .Where(pair => pair.step.Kind is "option" or "end_turn" or "choice" && !seen.Contains((pair.step.Actor, pair.index))).ToList();
        int mulligansWanted = new[] { 1, 2 }.Count(player => record.MulliganOf(player)?.Keep != null);
        int mulligansSeen = seen.Count(pair => pair.Item2 == -1);
        int notTaken = unseen.Count + Math.Max(0, mulligansWanted - mulligansSeen);
        if (notTaken > 0)
        {
            result.Skipped += notTaken;
            var byKind = unseen.GroupBy(pair => $"{pair.step.Kind}(p{pair.step.Actor})").OrderBy(group => group.Key, StringComparer.Ordinal);
            result.Notes.Add($"{notTaken} decisions were not sampled: the replay could not take their steps"
                + (report.Mismatches.Count != 0 ? " (first: " + report.Mismatches[0] + ")" : "")
                + " [" + string.Join(", ", byKind.Select(group => $"{group.Key}×{group.Count()}")) + "]");
        }

        int winner = record.Result?.Winner ?? 0;
        bool finished = winner != 0;
        int turns = record.Final?.Turn ?? (record.Steps is { Count: > 0 } ? record.Steps[^1].State?.Turn ?? 0 : 0);
        var files = new string[2];
        for (int seat = 0; seat < 2; seat++)
        {
            writers[seat].End(finished, winner, turns, steps[seat], new int[SampleWriter.Stats],
                seat == 0 ? arch1 : arch2, seat == 0 ? arch2 : arch1);
            files[seat] = Path.Combine(outDir, $"{baseName}-seat{seat + 1}.ls2");
            File.WriteAllBytes(files[seat], streams[seat].ToArray());
        }
        result.Files = files;
        return result;
    }

    // 记录一家的牌表 → 原型序号：同一批卡牌 ID（顺序无关，多重集相等）就算同一副牌表；平手取第一个，对不上是 -1。
    private static int ArchetypeOf(ReplayRecord record, int player, IReadOnlyList<DeckList> deckLists, List<string> notes)
    {
        DeckInfo deck = record.DeckOf(player);
        if (deck?.Cards == null) return -1;
        string want = string.Join("|", deck.Cards.OrderBy((string id) => id, StringComparer.Ordinal));
        foreach (DeckList candidate in deckLists)
        {
            if (candidate.Archetype == null) continue;
            string have = string.Join("|", candidate.Cards.Select(card => card.Id).OrderBy((string id) => id, StringComparer.Ordinal));
            if (have == want)
            {
                int index = Archetypes.IndexOf(candidate.Archetype);
                if (index >= 0) return index;
            }
        }
        notes.Add($"p{player}'s deck is in no meta deck list; its archetype is unknown (-1)");
        return -1;
    }

    // IReadOnlyList 没有下标查找：答案按引用在这份合法清单里找位次（和 RecordingPolicy.KeepOrIndex 的普通分支一样）。
    private static int IndexOf(IReadOnlyList<PlayerTask> legal, PlayerTask task)
    {
        for (int i = 0; i < legal.Count; i++)
            if (ReferenceEquals(legal[i], task)) return i;
        return -1;
    }
}
