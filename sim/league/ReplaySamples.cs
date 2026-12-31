using System.Text.Json;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

// 重放记录 → 样本文件（solostone-samples/5）。负责人真实对局的记录（solostone-replay/1，replay_from_log.py
// 从 Power.log 转出来的，或引擎自己录的）走 ReplayPlayer 的重放——局面逐步照记录校齐，每个决定（换牌、
// 打出、攻击、英雄技能、回合结束、选择）在动作执行前取观察和答案，写成两个座位的 .ls5（质量块全 0：重演没有搜索）。
// 文件的 tag 带 owner-replay：evaluate 读到这个 tag 就把它的吻合率作为「负责人吻合率」一行报出来。
// 重放走「接着比」模式：做不了的决定不写样本，按数和原因报出来（不静默）。
// 答案的写法和 RecordingPolicy 一致：普通决定是合法清单的下标，换牌是「留」的位掩码；阶段走全来源的下限：1（换牌）、2（普通）。
// 卡组画像（设计第 2 节）：每个座位的画像优先从记录的内嵌牌表算（ReplayRecord.DeckInfo → Archetypes.Profile），
// 显式传给 Build——每局一份，这个座位的全部决定共用，writer 存这局第一个决定的那份写进每局块；记录没带牌表
// （日志写的记录就没有）传 null，观察自己从可见段现算（Archetypes.ProfileOf），Notes 里按方说明。
// 动作不再是状态行：动作块由 writer 从观察的动作张量（ActionCount/ActionCard/ActionCard2/ActionNum）写，
// 这里只把观察递过去；跳过的口径也和 RecordingPolicy 一致（答案指到被截掉的动作行才跳，截断本身是诊断）。
// 第 6 步的往后模拟标签、终局痕迹不在这里采：重演不做往后模拟（rollouts 是 0）、痕迹不算（0 对）；记录里没有
// 牌表号（空串）；种子和先手照记录写（Source.Game、FirstPlayer）。文件尾照写：全 0。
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

    /// <summary>日志的局号在每个会话内重排，同局两座位使用相同的稳定分组。引擎记录保留原种子。</summary>
    internal static int GroupSeed(SourceInfo source)
    {
        if (source == null || string.IsNullOrEmpty(source.Session) || source.Session == "solostone")
            return source?.Game ?? 0;
        // 固定字节序，避免 string.GetHashCode 的进程随机盐改变训练留出集。
        uint hash = 2166136261;
        foreach (byte value in System.Text.Encoding.UTF8.GetBytes(source.Session))
            hash = unchecked((hash ^ value) * 16777619);
        return unchecked((int)((hash ^ (uint)source.Game) * 16777619));
    }

    private sealed class Pending(short[] profile1, short[] profile2)
    {
        // 普通步被撤销后，重试器只发布采纳分支的决定。按记录步号替换已编码的样本，重演结束再顺序写入。
        internal SortedDictionary<(int Step, int Seat), (Observation Observation, int Label, int Turn, bool BlankPlay)> Rows { get; } = new();
        internal void Collect(ReplayDecision point)
        {
            int seat = point.Actor - 1;
            if (seat is not (0 or 1)) throw new InvalidOperationException($"the record's actor p{point.Actor} is not seat 1 or 2");
            var key = (point.StepIndex, seat);
            if (point.Mulligan && Rows.ContainsKey(key)) return;
            // 座位号就是 Controller.PlayerId（1、2）；别拿 Controller.Id（实体号）当座位。
            Controller actor = point.Game.Player1.PlayerId == point.Actor ? point.Game.Player1 : point.Game.Player2;
            // 画像从记录的内嵌牌表来（没有牌表的一方是 null，观察自己从可见段算）。
            Observation observation = Observation.Build(point.Game, actor, point.Legal, seat == 0 ? profile1 : profile2);
            int label = observation.Mulligan
                ? RecordingPolicy.KeepOrIndex(observation, point.Chosen, point.Legal)
                : IndexOf(point.Legal, point.Chosen);
            if (label < 0) throw new InvalidOperationException($"the record's action at turn {point.Game.Turn} is not among the engine's legal list");
            Rows[key] = (observation, label, point.Game.Turn, point.BlankPlay);
        }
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
        // 卡组画像：记录内嵌牌表算好的那份，每局一份（设计第 2 节）；没有牌表的一方是 null，观察自己现算。
        short[] profile1 = ProfileOfRecord(record, 1, result.Notes);
        short[] profile2 = ProfileOfRecord(record, 2, result.Notes);

        string baseName = $"{record.Source?.Session ?? "record"}-{record.Source?.Game.ToString() ?? "0"}";
        var streams = new[] { new MemoryStream(), new MemoryStream() };
        var writers = new SampleWriter[2];
        var steps = new int[2];
        for (int seat = 0; seat < 2; seat++)
            writers[seat] = new SampleWriter(streams[seat], $"owner-replay-{baseName}");

        var samples = new Pending(profile1, profile2);
        var pending = samples.Rows;
        ReplayReport report = ReplayPlayer.Replay(record, verbose: false, continueOnMismatch: true, onDecision: samples.Collect);
        foreach (var (key, sample) in pending)
        {
            int seat = key.Seat;
            var (observation, label, turn, _) = sample;
            // 换牌的答案是手牌的「留」位，不指动作；普通决定的答案是动作张量里的下标，
            // 动作被上限截掉之后的答案没法落盘（和 RecordingPolicy 的口径一致，两边跳的才是同一批）。
            if (!observation.Mulligan && label >= observation.ActionCount)
            {
                result.Skipped++;
                continue;
            }
            writers[seat].Decision(steps[seat]++, seat + 1, turn, observation, label,
                observation.Mulligan ? 1 : 2, float.NaN);
            result.Decisions[seat]++;
        }

        // 做不了的决定按步数口径对账：记录里每个 option/end_turn/choice 步一个决定、有记录的换牌一家一个；
        // 钩子没认到的才算「重放没走到」，写入规则主动跳过的已经数在 Skipped 里，不重复计。
        var expectedSteps = new List<StepInfo>(record.Steps ?? new List<StepInfo>());
        var unseen = expectedSteps.Select((step, index) => (step, index))
            .Where(pair => pair.step.Kind is "option" or "end_turn" or "choice"
                && !pending.ContainsKey((pair.index, pair.step.Actor - 1))).ToList();
        int mulligansWanted = new[] { 1, 2 }.Count(player => record.MulliganOf(player)?.Keep != null);
        int mulligansSeen = pending.Keys.Count(key => key.Step == -1);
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
        SampleQuality quality = SampleQuality.Known;
        if (pending.Values.Any(sample => sample.BlankPlay)) quality |= SampleQuality.BlankPlayed;
        if (!report.FullyMatched || report.LegalFindings.Count != 0 || report.MissingCards.Count != 0 || result.Skipped > 0
            || report.SkippedSteps.Count != 0 || report.BlankCards.Count != 0 || report.InferredRewindSteps.Count != 0
            || report.InferredSideboards.Count != 0 || report.InferredMagneticSteps.Count != 0 || report.InferredPotionSteps.Count != 0
            || (!ReplayCommon.IsEngineRecord(record) && report.Retries.Count != 0))
            quality |= SampleQuality.ReplayUnaligned;
        int turns = record.Final?.Turn ?? (record.Steps is { Count: > 0 } ? record.Steps[^1].State?.Turn ?? 0 : 0);
        var files = new string[2];
        for (int seat = 0; seat < 2; seat++)
        {
            writers[seat].End(finished, winner, turns, steps[seat], new int[SampleWriter.Stats],
                seat == 0 ? arch1 : arch2, seat == 0 ? arch2 : arch1,
                seed: GroupSeed(record.Source), first: record.FirstPlayer, quality: quality);
            // 重演转换不做往后模拟：文件尾照写一份全 0 的（读得出，读数不可信）。
            writers[seat].Finish(new SampleRunSummary());
            files[seat] = Path.Combine(outDir, $"{baseName}-seat{seat + 1}.ls5");
            File.WriteAllBytes(files[seat], streams[seat].ToArray());
        }
        result.Files = files;
        return result;
    }

    // 记录一方内嵌的牌表 → 卡组画像（Archetypes.Profile，设计第 2 节）。记录没带牌表（日志写的记录就没有）
    // 传 null：观察自己从可见段现算（Archetypes.ProfileOf），Notes 里说明，不静默。
    private static short[] ProfileOfRecord(ReplayRecord record, int player, List<string> notes)
    {
        DeckInfo deck = record.DeckOf(player);
        if (deck?.Cards == null)
        {
            notes.Add($"p{player}'s record has no deck list; its profile is computed by the observation from the visible segments");
            return null;
        }
        return Archetypes.Profile(deck.Cards);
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
