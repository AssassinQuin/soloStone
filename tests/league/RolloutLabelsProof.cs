using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 往后模拟的标签（sim/league/RolloutLabels.cs，第 0 轮采样）：在要标的决定上，标签器把局面克隆 K 份、用两个新建的
// 线策略往后各打一局，按结局分终结（我赢、轮到我）/威胁（对方赢、轮到对方）/其余（其余打完的），崩了的和没打完的单独计数。
// 钉住七件事：
// 1. Classify 的判定表：三个数（赢家、结束时轮到谁、我坐哪一号）定一格，坐 1 号、坐 2 号各一张；
// 2. 标签可复现：往后模拟的随机数由（局面种子、决定号、第几局）算出，同一局面同一决定号调两次四格逐一相等，五格之和等于 K；
// 3. 标注不改动对局：三局（种子 11、12、13）各记两次（带标注器 K=4、步数上限 400 / 不带），局数、结果头、决定数、
//    答案逐局逐个一样；带的那份至少一个决定被标、被标的决定四格不超 rollouts；原样再记一遍，字节逐字节相同
//    （Dispose 落的全 0 文件尾不带墙钟，字节才比得了）；
// 4. 没打完过半作废：步数上限 1 → K 局全没打完、标签作废；上限 400 → 内战剩下的步数远不到 400，崩 0、没打完不超 2；
// 5. 崩了的单独计数：永远抛的策略把 K 局全送进崩的一格、其余四格 0、标签作废，标签器记下崩的局数和第一次崩的原因；
// 6. 文件尾：没调 Finish 的 Dispose 落一份全 0 的文件尾，读得出、数全 0；文件尾被截断、开头是旧魔数 LSAMPLE3、
//    文件尾后面多出字节，都拒读；
// 7. 每局的新字段：种子、先手、两边的牌表号、终局痕迹（打过的牌按词表序号分组计数、升序），痕迹和同种子、同先手、
//    同样两个线策略重打一局的 PlayHistory 分组计数逐格相同（1 号座位对 Player1）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RolloutLabelsProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int PlainPhase = 3;
    private const int FirstSeed = 11, Games = 3;   // 第 3、7 条的三局：种子 11、12、13

    private static DeckList _deck;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-rollout-labels")]
    internal static void Run()
    {
        // 原型词表装载一次（重复装载也没关系，装载是整体替换）；画像和痕迹都要它已经在。
        Archetypes.Load(DeckList.FindFile(MetaFile));
        ClassifyTable();
        Trailer();
        FinishClosesThePendingGame();
        ReproducibleLabels();
        StepCapVoid();
        CrashesCounted();
        (byte[][] Bytes, SampleSet[] Sets) labelled = RecordingIsUnchanged();
        GameFields(labelled);
        Console.WriteLine("PASS league rollout labels: the classifier's table splits finished rollouts by winner and whose turn it is,"
            + " the same position labels the same twice and its five boxes add up to K, recording with and without the labeler plays the"
            + " same games with the same answers (the labelled run again byte for byte), a one-step cap voids the label while a 400-step"
            + " cap plays the mirror's remainder out, a throwing policy counts crashes with the first one's reason, the zero trailer of a"
            + " disposed writer reads back while cut, a Finish with a pending game closes it before the trailer, old-magic and over-long"
            + " files are refused, and every game block carries its seed, first player, deck ids and a trace equal to a replayed game's"
            + " play history");
    }

    [GroupProof("audit-rollout")]
    internal static void CompletedRollouts()
    {
        Archetypes.Load(DeckList.FindFile(MetaFile));
        Game early = Early(11, 6);
        Observation observation = Observation.Build(early, early.CurrentPlayer, Runner.Legal(early));
        var cases = new (int K, int Finish, int Threat, int Crash, int Unfinished, bool Valid, string Rates)[]
        {
            (4, 2, 1, 0, 0, true, "finish=0.5 threat=0.25"),
            (8, 2, 1, 2, 2, true, "finish=0.5 threat=0.25"),
            (9, 2, 1, 2, 3, false, "void"),
            (4, 0, 0, 1, 3, false, "void"),
            (4, 2, 0, 1, 1, true, "finish=1 threat=0"),
            (4, 0, 2, 1, 1, true, "finish=0 threat=1"),
            (0, 0, 0, 0, 0, false, "void"),
        };
        var bytes = new MemoryStream();
        using (var writer = new SampleWriter(bytes, "audit-rollout"))
        {
            for (int i = 0; i < cases.Length; i++)
            {
                var (k, finish, threat, crash, unfinished, valid, rates) = cases[i];
                var label = new RolloutLabel { K = k, Finish = finish, Threat = threat, Crash = crash, Unfinished = unfinished };
                Check(label.Valid == valid, $"rollout case {i}: preserve the half-invalid boundary");
                Check(label.ToString().EndsWith(rates, StringComparison.Ordinal),
                    $"rollout case {i}: expected diagnostic rates '{rates}', got '{label}'");
                writer.Decision(i, early.CurrentPlayer.PlayerId, early.Turn, observation, 0, PlainPhase, 0.5f, k > 0 ? label : null);
            }
            writer.End(true, 1, early.Turn, cases.Length, new int[SampleWriter.Stats]);
            Check((writer.Labelled, writer.LabelsVoid) == (6, 2),
                "the collection diagnostic counts only written rollout labels and marks both invalid labels void");
            writer.Finish(new SampleRunSummary());
        }
        SampleSet set = ReadAll(bytes.ToArray());
        var decisions = set.Games.Single().Decisions;
        Check(decisions.Select(d => d.LabelValid).SequenceEqual(cases.Select(c => c.Valid)),
            "sample readback preserves the same validity mask as the labeler");
        Check(decisions.Select(d => (d.Rollouts, d.Finish, d.Threat, d.Crash, d.Unfinished))
                .SequenceEqual(cases.Select(c => (c.K, c.Finish, c.Threat, c.Crash, c.Unfinished))),
            "sample readback preserves the raw outcome counts for the trainer");
        Check((set.Rollouts, set.RolloutCrashed, set.RolloutUnfinished) == (33, 7, 10),
            "the trailer keeps all attempts and records both failure counts separately");
    }

    // 第 1 条：Classify 的判定表。终结：对局结束时轮到我出牌、赢的是我；威胁：轮到对方出牌、赢的是对方；
    // 其余打完了的都是「其余」——我自己回合里死掉（卖血、疲劳）和赢家 0 都在这一格。
    private static void ClassifyTable()
    {
        Check(RolloutLabel.Classify(1, 1, 1) == RolloutOutcome.Finish, "seat 1, winner 1, seat 1 to act: Finish");
        Check(RolloutLabel.Classify(2, 2, 1) == RolloutOutcome.Threat, "seat 1, winner 2, seat 2 to act: Threat");
        Check(RolloutLabel.Classify(2, 1, 1) == RolloutOutcome.Other,
            "seat 1, winner 2, seat 1 to act: the opponent died on my turn is Other, not Threat");
        Check(RolloutLabel.Classify(1, 2, 1) == RolloutOutcome.Other,
            "seat 1, winner 1, seat 2 to act: I died on their turn is Other, not Finish");
        Check(RolloutLabel.Classify(0, 1, 1) == RolloutOutcome.Other, "seat 1, winner 0 (a draw): Other");
        Check(RolloutLabel.Classify(2, 2, 2) == RolloutOutcome.Finish, "seat 2, winner 2, seat 2 to act: Finish");
        Check(RolloutLabel.Classify(1, 1, 2) == RolloutOutcome.Threat, "seat 2, winner 1, seat 1 to act: Threat");
        Check(RolloutLabel.Classify(1, 2, 2) == RolloutOutcome.Other, "seat 2, winner 1, seat 2 to act: Other");
    }

    // 第 2 条：标签可复现。开局不久的局面（种子 11，贪心走 6 步）上，决定号 7 调两次：四格逐一相等；
    // 决定号 8 调一次：五格加起来等于 K。
    private static void ReproducibleLabels()
    {
        Game early = Early(11, 6);
        var labeler = new RolloutLabeler("line-boarlock");
        RolloutLabel twice = labeler.Label(early, early.CurrentPlayer, 7);
        RolloutLabel once = labeler.Label(early, early.CurrentPlayer, 7);
        Check(twice.Finish == once.Finish && twice.Threat == once.Threat && twice.Crash == once.Crash && twice.Unfinished == once.Unfinished,
            $"the same position and decision number label the same twice ({twice} then {once})");
        RolloutLabel next = labeler.Label(early, early.CurrentPlayer, 8);
        Check(next.Finish + next.Threat + next.Other + next.Crash + next.Unfinished == next.K,
            $"the five boxes of a label add up to its K ({next})");
    }

    // 第 4 条：没打完过半作废。步数上限 1：往后每一局走一步就被停摆，四局全没打完，(0+4)*2 > 4，标签作废。
    // 上限 400：内战平均 96 步，开局不久剩下的步数远不到 400——崩 0、没打完的不超 2；不是这样就是哪里不对。
    private static void StepCapVoid()
    {
        Game early = Early(11, 6);
        var one = new RolloutLabeler("line-boarlock", k: 4, stepCap: 1);
        RolloutLabel shortRun = one.Label(early, early.CurrentPlayer, 1);
        Check(shortRun.Unfinished == 4 && !shortRun.Valid && one.Unfinished == 4,
            $"a one-step cap finishes nothing: all four rollouts are unfinished and the label is void ({shortRun})");
        var whole = new RolloutLabeler("line-boarlock", k: 4, stepCap: 400);
        RolloutLabel full = whole.Label(early, early.CurrentPlayer, 1);
        Check(full.Crash == 0 && full.Unfinished <= 2,
            $"a 400-step cap plays the mirror's remainder out: no crash, at most two unfinished ({full})");
    }

    // 第 5 条：崩了的单独计数。内层策略第一步就抛：Runner 接住算崩了一局（Error 带异常名和消息），三局全崩、
    // 其余四格 0、标签作废，标签器记下崩的局数和第一次崩的原因。
    private static void CrashesCounted()
    {
        Game early = Early(11, 6);
        var labeler = new RolloutLabeler(seed => new ThrowingPolicy(), k: 3, stepCap: 50);
        RolloutLabel label = labeler.Label(early, early.CurrentPlayer, 1);
        Check(label.Crash == 3 && label.Finish == 0 && label.Threat == 0 && label.Other == 0 && label.Unfinished == 0,
            $"a policy that always throws puts every rollout in the crash box ({label})");
        Check(!label.Valid, "a fully crashed label is void");
        Check(labeler.Rollouts == 3 && labeler.Crashed == 3 && labeler.Unfinished == 0, "the labeler counted the three crashes");
        Check(labeler.FirstCrash != null && labeler.FirstCrash.Contains("boom"),
            $"the first crash carries the reason (\"{labeler.FirstCrash}\")");
    }

    /// <summary>永远在挑动作时抛的策略：标签器要把这样的局算成崩了的一局。</summary>
    private sealed class ThrowingPolicy : IPolicy
    {
        public string Name => "throwing";

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) =>
            throw new InvalidOperationException("boom");
    }

    // 第 6 条：文件尾。写完一局就 Dispose（没调 Finish）→ 落一份全 0 的文件尾，读得出、数全 0；
    // 截掉文件尾的一部分、开头换成 LSAMPLE3、文件尾后面多出字节，都拒读。
    private static void Trailer()
    {
        Game early = Early(11, 6);
        var stream = new MemoryStream();
        Observation observation = Observation.Build(early, early.CurrentPlayer, Runner.Legal(early));
        using (var writer = new SampleWriter(stream, "rollout-proof"))
        {
            // 访问次数的写法（答案 -2）：三个数随手给，读回一样就行，这里钉的是文件尾不是答案。
            writer.Decision(0, early.CurrentPlayer.PlayerId, early.Turn, observation, new[] { 3, 0, 7 }, PlainPhase, 0.5f);
            writer.End(true, 1, early.Turn, 1, new int[SampleWriter.Stats]);
        }   // Dispose 落文件尾：Finish 没调过，数全 0。
        byte[] bytes = stream.ToArray();
        SampleSet set;
        using (var read = new MemoryStream(bytes)) set = SampleSet.Read(read);
        Check(set.Games.Count == 1 && set.GamesUnfinished == 0 && set.GamesCrashed == 0 && set.Rollouts == 0
                && set.RolloutCrashed == 0 && set.RolloutUnfinished == 0 && set.GameMs == 0 && set.LabelMs == 0,
            "a writer disposed without Finish reads back with one game and an all-zero trailer");
        string cut = Thrown<InvalidDataException>(() => ReadAll(bytes[..^4]));
        Check(cut != null && cut.Contains("trailer"), $"a file cut inside the trailer is refused (\"{cut}\")");
        byte[] old = (byte[])bytes.Clone();
        System.Text.Encoding.ASCII.GetBytes("LSAMPLE3").CopyTo(old, 0);
        string refused = Thrown<InvalidDataException>(() => ReadAll(old));
        // 两种拼法都认：接口注释里是 format-3，实现的消息是「format 3 is no longer read」那句。
        Check(refused != null && (refused.Contains("format-3") || refused.Contains("format 3")),
            $"a format-3 magic is refused with a message that names the old format (\"{refused}\")");
        string over = Thrown<InvalidDataException>(() => ReadAll(bytes.Concat(new byte[] { 1, 2, 3, 4 }).ToArray()));
        Check(over != null && over.Contains("after the trailer"), $"four bytes after the trailer are refused (\"{over}\")");
    }

    private static SampleSet ReadAll(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return SampleSet.Read(stream);
    }

    // 第 6b 条：带着还没关的局调 Finish（模拟器收尾的形状：Program 在 Dispose 之前调 seats.Finish，而 Close 是懒的）。
    // Finish 必须先把最后一局关掉再写文件尾——不然整局块落在文件尾后面，读侧以 "bytes after the trailer" 拒读
    //（2026-12-18 第 0 轮采集的真实文件被训练器的读侧抓出来，proof 里从来没有这个形状）。
    private static void FinishClosesThePendingGame()
    {
        DeckList deck = Deck();
        var stream = new MemoryStream();
        var line = new BoarlockLinePolicy(new GreedyPolicy(1));
        var recorder = new RecordingPolicy(1, line, new SampleWriter(stream, "rollout-proof"),
            label: (game, player, legal) => line.Last,
            watch: (game, player, task, stats) => line.Watch(game, player, task, stats),
            archetypes: (game, player) => (Archetypes.IndexOf("Boarlock"), Archetypes.IndexOf("Boarlock")),
            decks: (game, player) => (CommandLine.Boarlock, CommandLine.Boarlock));
        GameResult result = Runner.Play(new GameSpec(deck, deck, FirstSeed, FirstSeed % 2 + 1), recorder, new GreedyPolicy(2));
        Check(result.Finished, $"seed {FirstSeed}: the mirror finished (winner {result.Winner}, turns {result.Turns})");
        recorder.Finish(gamesCrashed: 0, gameMs: 1234);   // 最后一局还挂着：Finish 要先关它
        byte[] bytes = stream.ToArray();
        SampleSet set = ReadAll(bytes);                   // 文件尾之后还有字节的话 Read 在这里就抛
        Check(set.Games.Count == 1, $"the pending game was closed before the trailer ({set.Games.Count} game block)");
        Check(set.Games[0].Decisions.Count > 0, "the closed game carries its decisions");
        Check(set.GamesCrashed == 0 && set.GameMs == 1234, $"the trailer carries the caller's numbers (crashed {set.GamesCrashed}, ms {set.GameMs})");
    }

    // SamplesProof 里的 Throws 帮手不出它那个类；这里自己写一份，把抓到的消息带回来（没抛是 null），好核消息里的字句。
    private static string Thrown<T>(Action action) where T : Exception
    {
        try { action(); return null; }
        catch (T error) { return error.Message; }
        catch (Exception error) { throw new InvalidOperationException("the wrong exception came out: " + error.GetType().Name); }
    }

    // 第 3 条：标注不改动对局。三局各记三次：A 带标注器（K=4，步数上限 400）、B 不带、A2 原样再记一遍。
    // A 和 B 局数一样、每局结果头一样、决定数一样、答案逐个一样；A 每个座位至少一个决定被标、被标的四格不超 rollouts；
    // A 和 A2 的字节逐字节相同。
    private static (byte[][] Bytes, SampleSet[] Sets) RecordingIsUnchanged()
    {
        DeckList deck = Deck();
        var labelled = Record(deck, new RolloutLabeler("line-boarlock", k: 4, stepCap: 400));
        var plain = Record(deck, null);
        var again = Record(deck, new RolloutLabeler("line-boarlock", k: 4, stepCap: 400));
        for (int seat = 0; seat < 2; seat++)
        {
            Check(labelled.Bytes[seat].SequenceEqual(again.Bytes[seat]),
                $"seat {seat + 1}: recording the same three games twice writes the same bytes");
            Check(labelled.Sets[seat].Games.Count == Games && plain.Sets[seat].Games.Count == Games,
                $"seat {seat + 1}: {Games} games with and without labels ({labelled.Sets[seat].Games.Count}/{plain.Sets[seat].Games.Count})");
            int labelledDecisions = 0;
            for (int g = 0; g < labelled.Sets[seat].Games.Count; g++)
            {
                SampleGame withLabels = labelled.Sets[seat].Games[g], without = plain.Sets[seat].Games[g];
                Check(withLabels.Finished == without.Finished && withLabels.Winner == without.Winner && withLabels.Turns == without.Turns,
                    $"seat {seat + 1}, game {g}: the result header is the same with and without labels"
                    + $" (finished {withLabels.Finished}, winner {withLabels.Winner}, turns {withLabels.Turns})");
                Check(withLabels.Decisions.Count == without.Decisions.Count,
                    $"seat {seat + 1}, game {g}: {withLabels.Decisions.Count} decisions recorded either way ({without.Decisions.Count} without)");
                for (int d = 0; d < withLabels.Decisions.Count; d++)
                    Check(withLabels.Decisions[d].Label == without.Decisions[d].Label,
                        $"seat {seat + 1}, game {g}, decision {d}: the answer is the same with and without labels ({withLabels.Decisions[d].Label})");
                labelledDecisions += withLabels.Decisions.Count(decision => decision.Labelled);
                Check(withLabels.Decisions.Where(decision => decision.Labelled)
                        .All(decision => decision.Finish + decision.Threat + decision.Crash + decision.Unfinished <= decision.Rollouts),
                    $"seat {seat + 1}, game {g}: every labelled decision's four boxes stay within its rollouts");
            }
            Check(labelledDecisions > 0, $"seat {seat + 1}: at least one decision was labelled ({labelledDecisions})");
        }
        return labelled;
    }

    // 三个种子各打一局野猪术内战，两个座位都记。标答案的委托：老师自己打的，它刚才那一步就是答案，不重判
    // （Sampling.Label 的同一条路）；往后模拟的委托：标签器在这一局上标，决定号用录音记的第几步。
    private static (byte[][] Bytes, SampleSet[] Sets) Record(DeckList deck, RolloutLabeler labeler)
    {
        var streams = new[] { new MemoryStream(), new MemoryStream() };
        var recorders = new RecordingPolicy[2];
        Func<Game, Controller, int, RolloutLabel> rollout = labeler == null
            ? null
            : (game, player, decision) => labeler.Label(game, player, decision);
        for (int seat = 0; seat < 2; seat++)
        {
            var line = new BoarlockLinePolicy(new GreedyPolicy(seat + 1));
            recorders[seat] = new RecordingPolicy(seat + 1, line, new SampleWriter(streams[seat], "rollout-proof"),
                label: (game, player, legal) => line.Last,
                watch: (game, player, task, stats) => line.Watch(game, player, task, stats),
                archetypes: (game, player) => (Archetypes.IndexOf("Boarlock"), Archetypes.IndexOf("Boarlock")),
                decks: (game, player) => (CommandLine.Boarlock, CommandLine.Boarlock),
                rollout: rollout);
        }
        var results = new List<GameResult>();
        for (int seed = FirstSeed; seed < FirstSeed + Games; seed++)
            results.Add(Runner.Play(new GameSpec(deck, deck, seed, seed % 2 + 1), recorders[0], recorders[1]));
        for (int i = 0; i < results.Count; i++)
            Check(results[i].Finished, $"seed {FirstSeed + i}: the mirror finished (winner {results[i].Winner}, turns {results[i].Turns})");
        for (int seat = 0; seat < 2; seat++)
            recorders[seat].Dispose();   // 先收尾再取字节：Close 是懒的，最后一局的块在 Dispose 里才落地（SamplesProof.Record 同款次序）
        byte[][] bytes = streams.Select(stream => stream.ToArray()).ToArray();
        var sets = new SampleSet[2];
        for (int seat = 0; seat < 2; seat++)
            using (var stream = new MemoryStream(bytes[seat])) sets[seat] = SampleSet.Read(stream);
        return (bytes, sets);
    }

    // 第 7 条：每局的新字段。种子、先手照 GameSpec 的数，牌表号是两边的 deck_id；痕迹和同种子、同先手、同样两个线策略
    // （座位 1 配 GreedyPolicy(1)、座位 2 配 GreedyPolicy(2)，Record 的同款）重打一局的 PlayHistory 分组计数逐格相同。
    private static void GameFields((byte[][] Bytes, SampleSet[] Sets) labelled)
    {
        DeckList deck = Deck();
        for (int seat = 0; seat < 2; seat++)
        for (int g = 0; g < labelled.Sets[seat].Games.Count; g++)
        {
            int seed = FirstSeed + g;
            SampleGame game = labelled.Sets[seat].Games[g];
            Check(game.Seed == seed && game.First == seed % 2 + 1,
                $"seat {seat + 1}, game {g}: the block carries the game's seed ({game.Seed}) and first player ({game.First})");
            Check(game.MineDeck == CommandLine.Boarlock && game.TheirDeck == CommandLine.Boarlock,
                $"seat {seat + 1}, game {g}: the block carries both deck ids ({game.MineDeck}/{game.TheirDeck})");
            bool trace = game.Trace.Length > 0;
            for (int i = 0; trace && i < game.Trace.Length; i++)
                trace = game.Trace[i].Copies >= 1 && (i == 0 || game.Trace[i - 1].Card < game.Trace[i].Card);
            Check(trace, $"seat {seat + 1}, game {g}: the trace lists {game.Trace.Length} distinct played cards, copies >= 1, ascending");
            Game plain = Runner.NewGame(new GameSpec(deck, deck, seed, seed % 2 + 1));
            Runner.Play(plain, new BoarlockLinePolicy(new GreedyPolicy(1)), new BoarlockLinePolicy(new GreedyPolicy(2)));
            (int Card, int Copies)[] replayed = TraceOf(seat == 0 ? plain.Player1 : plain.Player2);
            Check(game.Trace.SequenceEqual(replayed),
                $"seat {seat + 1}, game {g}: the trace is the replayed game's play history, grouped by card index ({replayed.Length} distinct cards)");
        }
    }

    /// <summary>开一局内战，用贪心走 steps 步（前两步是两边的换牌），停在一个决定的边界上。</summary>
    private static Game Early(int seed, int steps)
    {
        Game game = Runner.NewGame(new GameSpec(Deck(), Deck(), seed, seed % 2 + 1));
        var greedy = new GreedyPolicy(seed);
        for (int i = 0; i < steps && game.State != State.COMPLETE; i++)
        {
            var legal = Runner.Legal(game);
            Runner.Act(game, greedy.Choose(game, legal[0].Controller, legal));
        }
        return game;
    }

    // 一个座位打过的牌：PlayHistory 的源卡按词表序号分组计数，按序号升序（RecordingPolicy 落盘的同一条口径，这里独立再算一遍）。
    private static (int Card, int Copies)[] TraceOf(Controller player) =>
        player.PlayHistory
            .GroupBy(entry => CardIndex.Of(entry.SourceCard.Id))
            .Select(group => (Card: group.Key, Copies: group.Count()))
            .OrderBy(pair => pair.Card)
            .ToArray();

    // 野猪术的默认牌表（CommandLine.Boarlock 指的那一副）。
    private static DeckList Deck() => _deck ??= DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile)).First(deck => deck.Id == CommandLine.Boarlock);
}
