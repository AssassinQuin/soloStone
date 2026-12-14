using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 样本文件（sim/league/Samples.cs）：策略的每个决定写成一行（局面、合法动作、答案、阶段、胜率），一局写一次输赢。
// 钉住：写出来的和读回来的一样，条数等于策略做决定的次数；答案普通决定是合法清单的下标、换牌是「留」的位；
// 每局的结果对得上模拟器的结果；同样的种子重跑写出同样的字节；落到磁盘上再读也一样。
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
        Tapes first = Record(), second = Record();
        Check(first.Results.Count == 2, "two games were played");
        int decisions = 0;
        for (int seat = 0; seat < 2; seat++)
        {
            Check(first.Bytes[seat].SequenceEqual(second.Bytes[seat]), $"seat {seat + 1}: the same seeds write the same bytes");
            Check(first.Skipped[seat] == 0, $"seat {seat + 1} recorded every decision ({first.Skipped[seat]} skipped)");
            SampleSet set;
            using (var stream = new MemoryStream(first.Bytes[seat])) set = SampleSet.Read(stream);
            Check(set.Vocab.Length == CardIndex.Count && set.Vocab.SequenceEqual(CardIndex.Ids), "the file carries the whole card vocabulary in order");
            Check(set.Width == Observation.Width && set.Tag == "proof", "the file carries the width and its tag");
            Check(set.Games.Count == first.Results.Count, $"seat {seat + 1}: one game block per game");
            for (int g = 0; g < set.Games.Count; g++)
            {
                SampleGame game = set.Games[g];
                GameResult result = first.Results[g];
                Check(game.Index == g && game.Winner == result.Winner && game.Finished == (result.Finished ? 1 : 0) && game.Turns == result.Turns,
                    $"seat {seat + 1}, game {g}: the block's result is the simulator's (winner {result.Winner}, finished {result.Finished}, turn {result.Turns})");
                Check(game.Decisions.Count == first.Choices[seat][g] && game.Steps == game.Decisions.Count && game.Stats[0] == game.Decisions.Count,
                    $"seat {seat + 1}, game {g}: {game.Decisions.Count} decisions written, {first.Choices[seat][g]} made");
                int mulligans = 0;
                for (int d = 0; d < game.Decisions.Count; d++)
                {
                    SampleDecision decision = game.Decisions[d];
                    Check(decision.Step == d && decision.Seat == seat + 1 && decision.Turn >= 0, $"seat {seat + 1}, game {g}, decision {d}: step, seat and turn");
                    int rows = Observation.FixedRows + decision.Hand + decision.Mine + decision.Theirs + decision.Counts + decision.Actions;
                    Check(decision.Rows == rows && decision.Num.Length == rows * set.Width, $"seat {seat + 1}, game {g}, decision {d}: the row blocks add up");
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
            string path = Path.Combine(Path.GetTempPath(), "league-samples-" + Guid.NewGuid().ToString("N") + ".ls1");
            File.WriteAllBytes(path, first.Bytes[seat]);
            SampleSet fromDisk;
            using (var file = File.OpenRead(path)) fromDisk = SampleSet.Read(file);
            File.Delete(path);
            Check(fromDisk.Games.Count == set.Games.Count && fromDisk.Games.Sum(game => game.Decisions.Count) == set.Games.Sum(game => game.Decisions.Count),
                $"seat {seat + 1}: the file reads the same from disk");
        }
        Check(decisions > 100, $"enough decisions were written to mean something ({decisions})");
        Console.WriteLine($"PASS league samples: every decision of two Boarlock mirror games is written once with its result, the labels are"
            + $" legal indices and keep masks, the same seeds write the same bytes and the file reads the same from disk;"
            + $" {decisions} decisions, {first.Bytes[0].Length + first.Bytes[1].Length} bytes, vocabulary {CardIndex.Count} cards");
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
                });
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
}
