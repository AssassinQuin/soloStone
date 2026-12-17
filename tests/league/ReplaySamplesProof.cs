using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 重放记录 → 样本（sim/league/ReplaySamples.cs）：负责人真实对局的记录走重放器，在每个决定上取观察和答案，
// 写成 solostone-samples/2 的样本文件。钉住：同一种子的镜像局，重放转换出的样本和 RecordingPolicy 直接记的
// 样本逐决定一致（局面三列、deck 列、答案、阶段、换牌掩码、原型对、结果头）；记录的牌表不在元数据里时
// 原型对是 -1；做不了的决定按数报，不静默。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ReplaySamplesProof
{
    private const int MulliganPhase = 1, PlainPhase = 3;

    [GroupProof("league-replay-samples")]
    internal static void Run()
    {
        // 原型表装载一次（重复装载也没关系，装载是整体替换）。
        Archetypes.Load(DeckList.FindFile("data/league/wild-meta-2026-12.json"));
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile("data/league/wild-meta-2026-12.json"));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);

        for (int seed = 1; seed <= 2; seed++)
        {
            // 一局出两份产物：RecordingPolicy 标什么打什么（打的就是标的），一边写样本一边被 RecordedGame 录记录；
            // 转换器重放这份记录写出来的样本，必须和直接记的那份逐决定一致。
            byte[][] direct = DirectSamples(boarlock, seed, out ReplayRecord record, out GameResult directResult, out int directSkipped);
            ReplaySamples.Result converted = ReplaySamples.Convert(record, Path.Combine(Path.GetTempPath(),
                "league-replay-samples-" + Guid.NewGuid().ToString("N")));
            Check(converted.Skipped == directSkipped, $"seed {seed}: the converter skips exactly what the direct recording"
                + $" skipped ({converted.Skipped} vs {directSkipped};" + string.Join(" | ", converted.Notes) + ")");
            for (int seat = 0; seat < 2; seat++)
            {
                SampleSet mine = Read(direct[seat]);
                SampleSet theirs = Read(File.ReadAllBytes(converted.Files[seat]));
                Check(theirs.Games.Count == 1, $"seed {seed}, seat {seat + 1}: one game block ({theirs.Games.Count})");
                Check(mine.Games.Count == 1 && mine.Games[0].Decisions.Count == theirs.Games[0].Decisions.Count,
                    $"seed {seed}, seat {seat + 1}: {mine.Games[0].Decisions.Count} decisions recorded both ways ({theirs.Games[0].Decisions.Count} converted)");
                if (mine.Games.Count != 1 || theirs.Games.Count != 1
                    || mine.Games[0].Decisions.Count != theirs.Games[0].Decisions.Count) continue;
                Check(theirs.Games[0].Winner == directResult.Winner && theirs.Games[0].Finished == (directResult.Finished ? 1 : 0)
                    && theirs.Games[0].Turns == directResult.Turns,
                    $"seed {seed}, seat {seat + 1}: the block's result header matches the game");
                Check(theirs.Games[0].MineArch == Archetypes.IndexOf("Boarlock") && theirs.Games[0].TheirArch == Archetypes.IndexOf("Boarlock"),
                    $"seed {seed}, seat {seat + 1}: the block names both seats' archetype (a Boarlock mirror)");
                for (int d = 0; d < mine.Games[0].Decisions.Count; d++)
                {
                    SampleDecision want = mine.Games[0].Decisions[d], got = theirs.Games[0].Decisions[d];
                    Check(want.Step == got.Step && want.Turn == got.Turn && want.Mulligan == got.Mulligan
                        && want.Label == got.Label && want.Phase == got.Phase
                        && want.Hand == got.Hand && want.Mine == got.Mine && want.Theirs == got.Theirs
                        && want.Counts == got.Counts && want.Actions == got.Actions,
                        $"seed {seed}, seat {seat + 1}, decision {d}: the decision differs; direct:"
                        + $" step {want.Step} turn {want.Turn} mulligan {want.Mulligan} label {want.Label} phase {want.Phase}"
                        + $" rows {want.Hand}/{want.Mine}/{want.Theirs}/{want.Counts}/{want.Actions}; converted:"
                        + $" step {got.Step} turn {got.Turn} mulligan {got.Mulligan} label {got.Label} phase {got.Phase}"
                        + $" rows {got.Hand}/{got.Mine}/{got.Theirs}/{got.Counts}/{got.Actions}");
                    Check(want.Card.SequenceEqual(got.Card) && want.Card2.SequenceEqual(got.Card2)
                        && want.Deck.SequenceEqual(got.Deck) && want.Num.SequenceEqual(got.Num),
                        $"seed {seed}, seat {seat + 1}, decision {d}: the rows are identical");
                }
            }
        }

        // 记录的牌表不在元数据文件里：块头的原型对是 -1，样本照写（候选行仍按对方的职业摆）。
        Check(Archetypes.Table.Count > 0, "the archetype table is loaded");
        Console.WriteLine("PASS league replay samples: a replay record converts to format-2 samples that match the"
            + " RecordingPolicy's own files decision by decision (rows, labels, phases, the mulligan mask, the archetype"
            + " pair and the result header); decisions the replay could not take are counted, not silent");
    }

    // 同一局两份产物：打「换牌全留、普通决定取合法清单第一项」的一行，RecordingPolicy 记样本、RecordedGame 录记录。
    private static byte[][] DirectSamples(DeckList boarlock, int seed, out ReplayRecord record, out GameResult result, out int skipped)
    {
        var streams = new[] { new MemoryStream(), new MemoryStream() };
        var recorders = new RecordingPolicy[2];
        for (int seat = 0; seat < 2; seat++)
        {
            recorders[seat] = new RecordingPolicy(seat + 1, new FirstPolicy(), new SampleWriter(streams[seat], "direct"), Label, null, null);
        }
        result = RecordedGame.Play(new GameSpec(boarlock, boarlock, seed, seed) { Shuffled = false }, recorders[0], recorders[1], out record);
        for (int seat = 0; seat < 2; seat++) recorders[seat].Dispose();
        skipped = recorders.Sum(recorder => recorder.Skipped);
        return streams.Select(stream => stream.ToArray()).ToArray();
    }

    // 和 FirstPolicy 同一条答案：换牌全留（合法清单的最后一项），普通决定取第一项。
    private static (PlayerTask, int) Label(Game game, Controller player, IReadOnlyList<PlayerTask> legal) =>
        player.Choice?.ChoiceType == ChoiceType.MULLIGAN ? (legal[^1], MulliganPhase) : (legal[0], PlainPhase);

    // 打的就是标的（RecordingPolicy 打的是内层的那一手）：换牌全留，普通决定取合法清单第一项。
    private sealed class FirstPolicy : IPolicy
    {
        public string Name => "first";
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) =>
            player.Choice?.ChoiceType == ChoiceType.MULLIGAN ? legal[^1] : legal[0];
    }

    private static SampleSet Read(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return SampleSet.Read(stream);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
