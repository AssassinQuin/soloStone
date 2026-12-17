using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 样本文件（sim/league/Samples.cs，格式 solostone-samples/2）：策略的每个决定写成一行（局面、合法动作、答案、阶段、胜率），一局写一次输赢。
// 钉住：写出来的和读回来的一样，条数等于策略做决定的次数；答案普通决定是合法清单的下标、换牌是「留」的位、
// 搜索自博弈的访问次数是 -2 加决定尾巴上的一串数；文件头带着原型词表，一局带着两个座位的原型序号；
// 每一行的原型序号（候选行之外是 -1）读写一样；每局的结果对得上模拟器的结果；同样的种子重跑写出同样的字节；落到磁盘上再读也一样。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SamplesProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int MulliganPhase = 1, PlainPhase = 3;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private sealed class Tapes
    {
        public byte[][] Bytes;
        public int[][] Choices;
        public int[] Skipped;
        public List<GameResult> Results = new();
    }

    [GroupProof("league-samples")]
    internal static void Run()
    {
        // 原型词表和一局的原型对都要有表在：装载一次（重复装载也没关系，装载是整体替换）。
        Archetypes.Load(DeckList.FindFile(MetaFile));
        Tapes first = Record(), second = Record();
        Check(first.Results.Count == 2, "two games were played");
        int decisions = 0;
        IReadOnlyList<string> warlockNames = Archetypes.ForClass(CardClass.WARLOCK).Select(entry => entry.Name).ToList();
        for (int seat = 0; seat < 2; seat++)
        {
            Check(first.Bytes[seat].SequenceEqual(second.Bytes[seat]), $"seat {seat + 1}: the same seeds write the same bytes");
            Check(first.Skipped[seat] == 0, $"seat {seat + 1} recorded every decision ({first.Skipped[seat]} skipped)");
            SampleSet set;
            using (var stream = new MemoryStream(first.Bytes[seat])) set = SampleSet.Read(stream);
            Check(set.Vocab.Length == CardIndex.Count && set.Vocab.SequenceEqual(CardIndex.Ids), "the file carries the whole card vocabulary in order");
            Check(set.Width == Observation.Width && set.Tag == "proof", "the file carries the width and its tag");
            Check(set.ArchetypeNames.SequenceEqual(Archetypes.Table.Select(entry => entry.Name))
                && set.ArchetypeClasses.SequenceEqual(Archetypes.Table.Select(entry => entry.Class))
                && set.ArchetypeShares.SequenceEqual(Archetypes.Table.Select(entry => entry.Share)),
                "the file carries the whole archetype vocabulary in the meta file's order");
            Check(set.Games.Count == first.Results.Count, $"seat {seat + 1}: one game block per game");
            for (int g = 0; g < set.Games.Count; g++)
            {
                SampleGame game = set.Games[g];
                GameResult result = first.Results[g];
                Check(game.Index == g && game.Winner == result.Winner && game.Finished == (result.Finished ? 1 : 0) && game.Turns == result.Turns,
                    $"seat {seat + 1}, game {g}: the block's result is the simulator's (winner {result.Winner}, finished {result.Finished}, turn {result.Turns})");
                Check(game.MineArch == Archetypes.IndexOf("Boarlock") && game.TheirArch == Archetypes.IndexOf("Boarlock"),
                    $"seat {seat + 1}, game {g}: the block names both seats' archetype (a Boarlock mirror)");
                Check(game.Decisions.Count == first.Choices[seat][g] && game.Steps == game.Decisions.Count && game.Stats[0] == game.Decisions.Count,
                    $"seat {seat + 1}, game {g}: {game.Decisions.Count} decisions written, {first.Choices[seat][g]} made");
                int mulligans = 0;
                for (int d = 0; d < game.Decisions.Count; d++)
                {
                    SampleDecision decision = game.Decisions[d];
                    Check(decision.Step == d && decision.Seat == seat + 1 && decision.Turn >= 0, $"seat {seat + 1}, game {g}, decision {d}: step, seat and turn");
                    int rows = Observation.FixedRows + decision.Hand + decision.Mine + decision.Theirs
                        + Observation.ActivationRows + decision.Counts + decision.Actions;
                    Check(decision.Rows == rows && decision.Num.Length == rows * set.Width, $"seat {seat + 1}, game {g}, decision {d}: the row blocks add up");
                    Check(decision.Deck.Length == rows && decision.Deck.Where((_, row) => row >= Observation.HeadRows && row < Observation.FixedRows)
                        .All(deck => warlockNames.Contains(set.ArchetypeNames[deck]))
                        && decision.Deck.Where((_, row) => row < Observation.HeadRows || row >= Observation.FixedRows).All(deck => deck == -1),
                        $"seat {seat + 1}, game {g}, decision {d}: the deck column names the opponent class's candidates and nothing else");
                    if (decision.Mulligan)
                    {
                        mulligans++;
                        Check(decision.Actions == 0 && decision.Hand >= 3 && decision.Label == (1 << decision.Hand) - 1 && decision.Phase == MulliganPhase,
                            $"seat {seat + 1}, game {g}, decision {d}: the mulligan is a keep mask over {decision.Hand} hand rows");
                    }
                    else
                    {
                        Check(decision.Actions >= 1 && decision.Label == 0 && decision.Phase == PlainPhase,
                            $"seat {seat + 1}, game {g}, decision {d}: the label is the index of the first legal action");
                        int type = decision.Num[(rows - decision.Actions) * set.Width];
                        Check(type >= 1 && type <= (int)PlayerTaskType.LAUNCH_STARSHIP + 1,
                            $"seat {seat + 1}, game {g}, decision {d}: the first action row carries a task type ({type})");
                    }
                }
                Check(mulligans == 1, $"seat {seat + 1}, game {g}: one mulligan decision per game ({mulligans})");
                decisions += game.Decisions.Count;
            }

            // 落到磁盘上再读：和从内存里读的一样。
            string path = Path.Combine(Path.GetTempPath(), "league-samples-" + Guid.NewGuid().ToString("N") + ".ls2");
            File.WriteAllBytes(path, first.Bytes[seat]);
            SampleSet fromDisk;
            using (var file = File.OpenRead(path)) fromDisk = SampleSet.Read(file);
            File.Delete(path);
            Check(fromDisk.Games.Count == set.Games.Count && fromDisk.Games.Sum(game => game.Decisions.Count) == set.Games.Sum(game => game.Decisions.Count),
                $"seat {seat + 1}: the file reads the same from disk");
        }
        Check(decisions > 100, $"enough decisions were written to mean something ({decisions})");
        VisitsAnswerRoundtrip();
        OldMagicIsRefused();
        ArchetypePairTracksItsOwnGame();
        Console.WriteLine($"PASS league samples: every decision of two Boarlock mirror games is written once with its result, the labels are"
            + $" legal indices, keep masks or visit counts, the archetype vocabulary and both seats' archetypes ride along,"
            + $" the same seeds write the same bytes and the file reads the same from disk;"
            + $" {decisions} decisions, {first.Bytes[0].Length + first.Bytes[1].Length} bytes, vocabulary {CardIndex.Count} cards"
            + $", archetype vocabulary {Archetypes.Table.Count}");
    }

    // 两局野猪术内战，贪心对贪心，两个座位都记。标答案的一方：换牌全留（阶段 1），其余指第一个合法动作（阶段 3）。
    private static Tapes Record()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        var streams = new[] { new MemoryStream(), new MemoryStream() };
        var choices = new[] { new List<int>(), new List<int>() };
        var recorders = new RecordingPolicy[2];
        var tapes = new Tapes { Choices = new int[2][], Skipped = new int[2] };
        for (int seat = 0; seat < 2; seat++)
        {
            var counting = new Counting(new GreedyPolicy(seat + 1), choices[seat]);
            recorders[seat] = new RecordingPolicy(seat + 1, counting, new SampleWriter(streams[seat], "proof"),
                (game, player, legal) => player.Choice?.ChoiceType == ChoiceType.MULLIGAN ? (legal[^1], MulliganPhase) : (legal[0], PlainPhase),
                (game, player, task, stats) =>
                {
                    stats[0]++;
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD) stats[1]++;
                },
                // 镜像局两边都是野猪术：真实接线（SeatPolicies 从牌表到原型序号）在对拍里过，这里钉的是这个对写进一局的两格。
                (game, player) => (Archetypes.IndexOf("Boarlock"), Archetypes.IndexOf("Boarlock")));
        }
        for (int seed = 1; seed <= 2; seed++)
        {
            choices[0].Add(0);
            choices[1].Add(0);
            tapes.Results.Add(Runner.Play(new GameSpec(boarlock, boarlock, seed, seed), recorders[0], recorders[1], check: true));
        }
        for (int seat = 0; seat < 2; seat++)
        {
            recorders[seat].Dispose();
            tapes.Skipped[seat] = recorders[seat].Skipped;
            tapes.Choices[seat] = choices[seat].ToArray();
        }
        tapes.Bytes = streams.Select(stream => stream.ToArray()).ToArray();
        return tapes;
    }

    // 一局的原型对要在这一局开始时读定：Close 要等下一局的第一个决定才跑，到那时真实接线里 SeatPolicies
    // 的牌表已经被下一局覆写（终审发现 2 的红测试）。这里用一块局间会换的表仿造那条接线。
    private static void ArchetypePairTracksItsOwnGame()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlockDeck = decks.First(deck => deck.Id == CommandLine.Boarlock);
        int boarlock = Archetypes.IndexOf("Boarlock"), seedlock = Archetypes.IndexOf("XL Seedlock");
        var table = new[] { (boarlock, seedlock), (seedlock, boarlock) };
        int current = 0;
        var stream = new MemoryStream();
        var recorder = new RecordingPolicy(1, new GreedyPolicy(1), new SampleWriter(stream, "proof"),
            null, null, (_, _) => table[current]);
        for (int seed = 1; seed <= 2; seed++)
        {
            GameResult result = Runner.Play(new GameSpec(boarlockDeck, boarlockDeck, seed, seed), recorder, new GreedyPolicy(2), check: true);
            Check(result.Finished, $"game {seed} finished (turns {result.Turns}, winner {result.Winner})");
            current = 1;   // 下一局开始前，真实接线已经把牌表换成下一局的
        }
        recorder.Dispose();   // 先收尾再取字节：Close 是懒的，最后一局的块在 Dispose 里才落地（Record() 同款次序）
        byte[] bytes = stream.ToArray();
        SampleSet set;
        using (var read = new MemoryStream(bytes)) set = SampleSet.Read(read);
        Check(set.Games.Count == 2, $"two games were recorded ({set.Games.Count})");
        Check(set.Games[0].MineArch == table[0].Item1 && set.Games[0].TheirArch == table[0].Item2,
            $"the first game's block names the pair read when it started ({table[0].Item1}, {table[0].Item2})");
        Check(set.Games[1].MineArch == table[1].Item1 && set.Games[1].TheirArch == table[1].Item2,
            $"the second game's block names the pair read when it started ({table[1].Item1}, {table[1].Item2})");
    }

    // 数一个策略做决定的次数，按局分开；每开一局先在 perGame 末尾放一个 0。
    private sealed class Counting : IPolicy
    {
        private readonly IPolicy _inner;
        private readonly List<int> _perGame;
        public Counting(IPolicy inner, List<int> perGame) { _inner = inner; _perGame = perGame; }
        public string Name => "counting " + _inner.Name;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            _perGame[_perGame.Count - 1]++;
            return _inner.Choose(game, player, legal);
        }
    }

    // 搜索自博弈的答案写法：访问次数（答案 -2 + 决定尾巴上的一串数）写出来读回来一样，局面三列跟着走；
    // 一局的原型对（我的、对方的）也在这里顺带钉上不对称的一对。visits 为 null 的重载直接拒绝。
    private static void VisitsAnswerRoundtrip()
    {
        Game game = LeagueCardsProof.NewGame(true, "GVG_076");
        Observation observation = Observation.Build(game, game.Player1, Runner.Legal(game));
        var stream = new MemoryStream();
        using (var writer = new SampleWriter(stream, "visits"))
        {
            writer.Decision(0, 1, game.Turn, observation, new[] { 3, 0, 7 }, PlainPhase, 0.5f);
            writer.End(true, 1, game.Turn, 1, new int[SampleWriter.Stats], Archetypes.IndexOf("Boarlock"), Archetypes.IndexOf("XL Seedlock"));
        }
        stream.Position = 0;
        SampleSet set = SampleSet.Read(stream);
        Check(set.Games.Count == 1 && set.Games[0].MineArch == Archetypes.IndexOf("Boarlock")
            && set.Games[0].TheirArch == Archetypes.IndexOf("XL Seedlock"), "the visit-count file carries the game's archetype pair");
        SampleDecision decision = set.Games[0].Decisions.Single();
        Check(decision.Label == -2 && decision.Visits.SequenceEqual(new[] { 3, 0, 7 }) && decision.Phase == PlainPhase && Math.Abs(decision.Value - 0.5f) < 1e-6,
            "the visit-count answer reads back as -2 plus the counts, in order, with phase and value");
        Check(decision.Card.SequenceEqual(observation.Card) && decision.Card2.SequenceEqual(observation.Card2)
            && decision.Deck.SequenceEqual(observation.Deck) && decision.Num.SequenceEqual(observation.Num),
            "the observation rows read back unchanged through the visit-count path");
        using (var writer = new SampleWriter(new MemoryStream(), "visits"))
            Check(Throws<ArgumentNullException>(() => writer.Decision(0, 1, 1, observation, (int[])null, 0, 0f)),
                "a visit-count answer is never null");
    }

    // 旧格式不再读：LSAMPLE1 开头的流在词表之前就被拒。
    private static void OldMagicIsRefused()
    {
        var stream = new MemoryStream();
        stream.Write(System.Text.Encoding.ASCII.GetBytes("LSAMPLE1"));
        stream.Write(new byte[16], 0, 16);
        stream.Position = 0;
        Check(Throws<InvalidDataException>(() => SampleSet.Read(stream)), "a format-1 file is refused before anything is read from it");
    }

    private static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); return false; }
        catch (T) { return true; }
        catch (Exception error) { throw new InvalidOperationException("the wrong exception came out: " + error.GetType().Name); }
    }
}
