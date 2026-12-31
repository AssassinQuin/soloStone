using LeagueSim;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 重放记录 → 样本（sim/league/ReplaySamples.cs）：负责人真实对局的记录走重放器，在每个决定上取观察和答案，
// 写成 solostone-samples/5 的样本文件。钉住：同一种子的镜像局，重放转换出的样本和 RecordingPolicy 直接记的
// 样本逐决定一致（局面状态行、动作块、答案、阶段、换牌掩码、原型对、结果头；换牌的决定不带动作块）；每局块
// 的我的画像是记录内嵌牌表的画像（Archetypes.Profile，设计第 2 节），原型对不上时画像仍按记录的牌表算；
// 记录没带牌表时转换照走、画像传 null（观察自己从可见段算），并按方报出来；做不了的决定按数报，不静默。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ReplaySamplesProof
{
    private const int MulliganPhase = 1, PlainPhase = 2;

    [GroupProof("league-replay-samples")]
    internal static void Run()
    {
        int Seed(string session, int game) => ReplaySamples.GroupSeed(new SourceInfo { Session = session, Game = game });
        Check(Seed("a", 1) == Seed("a", 1) && Seed("a", 1) != Seed("b", 1)
            && Seed("a", 1) != Seed("a", 2) && Seed("solostone", 7) == 7, "holdout grouping must include the log session");
        // 原型表装载一次（重复装载也没关系，装载是整体替换）。
        Archetypes.Load(DeckList.FindFile("data/league/wild-meta-2026-12.json"));
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile("data/league/wild-meta-2026-12.json"));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);

        ReplayRecord mirrorRecord = null;
        for (int seed = 1; seed <= 2; seed++)
        {
            // 一局出两份产物：RecordingPolicy 标什么打什么（打的就是标的），一边写样本一边被 RecordedGame 录记录；
            // 转换器重放这份记录写出来的样本，必须和直接记的那份逐决定一致。
            byte[][] direct = DirectSamples(boarlock, seed, out ReplayRecord record, out GameResult directResult, out int directSkipped);
            mirrorRecord = record;
            ReplaySamples.Result converted = ReplaySamples.Convert(record, Path.Combine(Path.GetTempPath(),
                "league-replay-samples-" + Guid.NewGuid().ToString("N")));
            Check(converted.Skipped == directSkipped, $"seed {seed}: the converter skips exactly what the direct recording"
                + $" skipped ({converted.Skipped} vs {directSkipped};" + string.Join(" | ", converted.Notes) + ")");
            for (int seat = 0; seat < 2; seat++)
            {
                Check(converted.Files[seat].EndsWith(".ls5"),
                    $"seed {seed}, seat {seat + 1}: the file is .ls5 ({Path.GetFileName(converted.Files[seat])})");
                SampleSet mine = Read(direct[seat]);
                SampleSet theirs = Read(File.ReadAllBytes(converted.Files[seat]));
                Check(theirs.Games.Count == 1, $"seed {seed}, seat {seat + 1}: one game block ({theirs.Games.Count})");
                Check(theirs.Games[0].Quality == SampleQuality.Known, $"seed {seed}, seat {seat + 1}: a matched replay has known quality");
                Check(theirs.GamesCrashed == 0, $"seed {seed}, seat {seat + 1}: no game crashed while converting ({theirs.GamesCrashed})");
                Check(theirs.Games[0].Seed == record.Source.Game && theirs.Games[0].First == record.FirstPlayer,
                    $"seed {seed}, seat {seat + 1}: the block carries the record's game seed ({record.Source.Game}) and first player ({record.FirstPlayer})");
                Check(theirs.Games[0].MineDeck == "" && theirs.Games[0].TheirDeck == "",
                    $"seed {seed}, seat {seat + 1}: the record carries no deck ids, the block's are empty");
                Check(theirs.Games[0].Trace.Length == 0, $"seed {seed}, seat {seat + 1}: the record carries no play trace");
                Check(mine.Games.Count == 1 && mine.Games[0].Decisions.Count == theirs.Games[0].Decisions.Count,
                    $"seed {seed}, seat {seat + 1}: {mine.Games[0].Decisions.Count} decisions recorded both ways ({theirs.Games[0].Decisions.Count} converted)");
                if (mine.Games.Count != 1 || theirs.Games.Count != 1
                    || mine.Games[0].Decisions.Count != theirs.Games[0].Decisions.Count) continue;
                Check(theirs.Games[0].Winner == directResult.Winner && theirs.Games[0].Finished == (directResult.Finished ? 1 : 0)
                    && theirs.Games[0].Turns == directResult.Turns,
                    $"seed {seed}, seat {seat + 1}: the block's result header matches the game");
                Check(theirs.Games[0].MineArch == Archetypes.IndexOf("Boarlock") && theirs.Games[0].TheirArch == Archetypes.IndexOf("Boarlock"),
                    $"seed {seed}, seat {seat + 1}: the block names both seats' archetype (a Boarlock mirror)");
                // 我的画像（每局块）：记录内嵌牌表的画像（Archetypes.Profile，设计第 2 节）。直记那份的画像是观察
                // 自己从可见段现算的（ProfileOf），和牌表画像合法地不同（后手的硬币在手里、不在牌表里），所以画像
                // 按「记录的牌表」对，不拿两份文件互相对。
                Check(theirs.Games[0].MineProfile != null
                    && theirs.Games[0].MineProfile.SequenceEqual(Archetypes.Profile(record.DeckOf(seat + 1).Cards)),
                    $"seed {seed}, seat {seat + 1}: the game block's profile is the record's embedded deck list's profile");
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
                    // 状态行（格式 3 的状态行里没有动作行）。
                    Check(want.Card.SequenceEqual(got.Card) && want.Card2.SequenceEqual(got.Card2)
                        && want.Deck.SequenceEqual(got.Deck) && want.Num.SequenceEqual(got.Num),
                        $"seed {seed}, seat {seat + 1}, decision {d}: the state rows differ");
                    // 动作块（动作张量，和合法清单同序）。
                    Check(want.ActionCard.SequenceEqual(got.ActionCard) && want.ActionCard2.SequenceEqual(got.ActionCard2)
                        && want.ActionNum.SequenceEqual(got.ActionNum),
                        $"seed {seed}, seat {seat + 1}, decision {d}: the action block differs ({want.Actions} action rows);"
                        + $" want ac=[{string.Join(",", want.ActionCard)}] ac2=[{string.Join(",", want.ActionCard2)}]"
                        + $" an=[{string.Join(",", want.ActionNum)}];"
                        + $" got ac=[{string.Join(",", got.ActionCard)}] ac2=[{string.Join(",", got.ActionCard2)}]"
                        + $" an=[{string.Join(",", got.ActionNum)}]");
                    Check(got.Rollouts == 0 && !got.Labelled,
                        $"seed {seed}, seat {seat + 1}, decision {d}: a converted decision carries no roll-forward label (rollouts {got.Rollouts})");
                    // 质量块（格式 5）只有搜索座位给：重演转换没有搜索，两份文件的决定头都是全 0。
                    Check(got.Flags == DecisionQualityFlags.None && got.Attempts == 0 && got.Completed == 0 && got.Refused == 0
                            && got.Voided == 0 && got.Fault == 0 && got.Dead == 0 && got.Unindexed == 0
                            && want.Flags == DecisionQualityFlags.None && want.Attempts == 0 && want.Completed == 0,
                        $"seed {seed}, seat {seat + 1}, decision {d}: both files carry an all-zero quality block (converted flags {got.Flags},"
                        + $" direct flags {want.Flags}, attempts {got.Attempts}/{want.Attempts})");
                    if (got.Mulligan)
                        Check(got.Actions == 0 && got.ActionCard.Length == 0 && got.ActionCard2.Length == 0 && got.ActionNum.Length == 0,
                            $"seed {seed}, seat {seat + 1}, decision {d}: a mulligan decision carries no action rows");
                }
            }
        }

        // 原型对不上：一副不在统计文件里的牌表（野猪术换掉一张，补一张河流鳄鱼 CS2_120，经典填充怪）自打一局，
        // 引擎自己写记录、牌表内嵌。转换出来的两个座位：原型对是 -1；画像仍按记录的内嵌牌表算——对不上原型
        // 不改变画像的来源。
        DeckList odd = OddDeck(boarlock);
        RecordedGame.Play(new GameSpec(odd, odd, 1, 1) { Shuffled = false }, new FirstPolicy(), new FirstPolicy(),
            out ReplayRecord oddRecord);
        ReplaySamples.Result oddResult = ReplaySamples.Convert(oddRecord, Path.Combine(Path.GetTempPath(),
            "league-replay-samples-" + Guid.NewGuid().ToString("N")));
        Check(oddResult.Skipped == 0, "the odd deck's own record replays without skips (" + oddResult.Skipped
            + "; " + string.Join(" | ", oddResult.Notes) + ")");
        for (int seat = 0; seat < 2; seat++)
        {
            SampleSet theirs = Read(File.ReadAllBytes(oddResult.Files[seat]));
            Check(theirs.Games.Count == 1 && theirs.Games[0].MineArch == -1 && theirs.Games[0].TheirArch == -1,
                $"odd deck, seat {seat + 1}: the block's archetype pair is -1 (got {theirs.Games[0].MineArch}/{theirs.Games[0].TheirArch})");
            Check(theirs.Games[0].Seed == oddRecord.Source.Game && theirs.Games[0].First == oddRecord.FirstPlayer
                && theirs.Games[0].MineDeck == "" && theirs.Games[0].TheirDeck == "" && theirs.Games[0].Trace.Length == 0
                && theirs.Games[0].Decisions.All(decision => decision.Rollouts == 0) && theirs.GamesCrashed == 0,
                $"odd deck, seat {seat + 1}: the block carries the record's seed and first player and no deck ids, trace or rollouts");
            Check(theirs.Games[0].MineProfile != null
                && theirs.Games[0].MineProfile.SequenceEqual(Archetypes.Profile(oddRecord.DeckOf(seat + 1).Cards)),
                $"odd deck, seat {seat + 1}: the profile is still the record's embedded deck list's profile");
        }

        // 记录没带牌表（日志写的记录就是这样，solostone-replay/1 的 decks 是可选的）：把镜像记录的牌表拿掉再转。
        // 画像显式传不了（null，观察自己从可见段现算，具体值不断言），原型对是 -1，Notes 里按方说明；转换照走，
        // 有记录的换牌照采。
        var wrongFinal = ReplayJson.Read(ReplayJson.Write(mirrorRecord));
        wrongFinal.Final.Turn++;
        ReplaySamples.Result mismatched = ReplaySamples.Convert(wrongFinal, Path.Combine(Path.GetTempPath(),
            "league-replay-samples-" + Guid.NewGuid().ToString("N")));
        foreach (string file in mismatched.Files)
        {
            SampleGame game = Read(File.ReadAllBytes(file)).Games.Single();
            Check(game.Winner == mirrorRecord.Result.Winner && game.Decisions.Count > 0
                && game.Quality == (SampleQuality.Known | SampleQuality.ReplayUnaligned),
                "a replay with a final-state mismatch keeps its default labels and records the alignment failure");
        }

        mirrorRecord.Decks = null;
        ReplaySamples.Result bare = ReplaySamples.Convert(mirrorRecord, Path.Combine(Path.GetTempPath(),
            "league-replay-samples-" + Guid.NewGuid().ToString("N")));
        Check(bare.Decisions[0] + bare.Decisions[1] >= 2, "the bare record still samples at least the two recorded mulligans ("
            + bare.Decisions[0] + " + " + bare.Decisions[1] + "; " + string.Join(" | ", bare.Notes) + ")");
        Check(bare.Notes.Count(note => note.Contains("no deck list")) == 2,
            "both missing deck lists are reported, not silent (" + string.Join(" | ", bare.Notes) + ")");
        for (int seat = 0; seat < 2; seat++)
        {
            SampleSet theirs = Read(File.ReadAllBytes(bare.Files[seat]));
            Check(theirs.Games.Count == 1 && theirs.Games[0].MineArch == -1 && theirs.Games[0].TheirArch == -1,
                $"bare record, seat {seat + 1}: the block's archetype pair is -1");
            Check(theirs.Games[0].Seed == mirrorRecord.Source.Game && theirs.Games[0].First == mirrorRecord.FirstPlayer
                && theirs.Games[0].MineDeck == "" && theirs.Games[0].TheirDeck == "" && theirs.Games[0].Trace.Length == 0
                && theirs.Games[0].Decisions.All(decision => decision.Rollouts == 0) && theirs.GamesCrashed == 0,
                $"bare record, seat {seat + 1}: the block still carries the record's seed and first player and no deck ids, trace or rollouts");
        }

        Check(Archetypes.Table.Count > 0, "the archetype table is loaded");
        Console.WriteLine("PASS league replay samples: a replay record converts to format-4 samples that match the"
            + " RecordingPolicy's own files decision by decision (state rows, action blocks, labels, phases, the"
            + " mulligan mask, the archetype pair and the result header); the game block's profile is the record's"
            + " embedded deck list's profile, still that when no archetype matches, and a record without deck lists"
            + " passes null through (reported, not silent); decisions the replay could not take are counted, not silent");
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

    // 一副不在统计文件里的牌表：野猪术换掉一张（先拿单张，没有单张就把两张的拿成一张），补一张河流鳄鱼
    // CS2_120（经典填充怪，野兽）。总数还是 30；换过之后的多重集对不上统计文件的任何一副原型。
    private static DeckList OddDeck(DeckList boarlock)
    {
        Deck raw = DeckSerializer.Deserialize(boarlock.Code);
        var single = raw.CardDbfIds.FirstOrDefault(pair => pair.Value == 1);
        if (single.Value == 1) raw.CardDbfIds.Remove(single.Key);
        else raw.CardDbfIds[raw.CardDbfIds.First(pair => pair.Value == 2).Key] = 1;
        Card crocolisk = Cards.FromId("CS2_120");
        Check(crocolisk != null, "River Crocolisk (CS2_120) is in the engine's card table");
        raw.CardDbfIds[crocolisk.AssetId] = raw.CardDbfIds.TryGetValue(crocolisk.AssetId, out int have) ? have + 1 : 1;
        Check(raw.CardDbfIds.Values.Sum() == 30, "the odd deck still holds 30 cards (" + raw.CardDbfIds.Values.Sum() + ")");
        return DeckList.FromCode(DeckSerializer.Serialize(raw, includeComments: false));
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
