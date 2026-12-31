using System.Buffers.Binary;
using System.Diagnostics;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 样本文件（sim/league/Samples.cs，格式 solostone-samples/5）：策略的每个决定写成一段（状态行块、动作块、答案、阶段、胜率），一局写一次输赢。
// 钉住：Magic 是 LSAMPLE5；原型词表每条带 52 个 short 的卡组画像，每局块在两个原型序号之后带这局的我的画像 52 个 short；
// 一个决定 = 84 字节头（格式 4 的 52 字节：末尾是 rollouts；actions 字段是动作张量的行数；再加格式 5 的质量块 8 个 int：
// 旗标、尝试、回传、拒答、作废、故障、死路加截断、词表外行数——搜索座位按出口分账，守恒 尝试 = 回传 + 拒答 + 死路 + 作废，
// 其余座位全 0）+ 状态行块（行数 int + 每行 44 字节，没有种类 11 的动作行）
// + 动作块（动作数 int + 每行 44 字节，行数和逐格等于观察的动作张量）+ 答案照旧。
// 答案普通决定是合法清单的下标、换牌是「留」的位、搜索自博弈的访问次数是 -2 加决定尾巴上的一串数；
// -2 的访问段在写侧开了逐动作均值（SOLOSTONE_RECORD_Q=1，头说明带 record-q=1）时扩成 访问数、哨兵 -1、每个动作一个
// 单精度均值（个数 2×动作数 + 1，读侧裁回；门关字节逐位不变）；均值跟着搜索自己的 LastMeanValues 走；
// 文件头带着原型词表，一局带着两个座位的原型序号；每一行的原型序号（候选行、我的卡组行之外是 -1）读写一样；
// 每局的结果对得上模拟器的结果；同样的种子重跑写出同样的字节；落到磁盘上再读也一样。
// 答案来源按配置定（SeatPolicies.SourceOf：线策略自己、--labeler 的老师、没配老师的 mcts 搜索自博弈、其余没有）：
// 搜索自博弈的普通决定一律 -2 加根访问分布、换牌是留位，没有 -1；配了老师的 mcts 答案是老师的下标；线策略带着对局日志答案不丢。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SamplesProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int MulliganPhase = 1, PlainPhase = 3;
    private const int KindAction = 11;   // 动作行的种类：格式 3 的状态行里不再有它，动作单独成块
    private const string SearchSimulations = "16", SearchWave = "8";   // 搜索自博弈场景的模拟数和波大小（fixture 模型，内战打得动就行）

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private sealed class Tapes
    {
        public byte[][] Bytes;
        public int[][] Choices;
        /// <summary>每个座位在每个决定当时编出的观察：文件读回来的行、动作张量和画像都要和它逐格对上。</summary>
        public List<Observation>[] Seen;
        public int[] Skipped;
        public List<GameResult> Results = new();
        /// <summary>每局的 GameSpec 记下来的种子和先手：读回来的每局块要和它对上。</summary>
        public List<int> Seeds = new();
        public List<int> Firsts = new();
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
            Check(System.Text.Encoding.ASCII.GetString(first.Bytes[seat], 0, SampleWriter.Magic.Length) == "LSAMPLE5",
                "the file starts with the LSAMPLE5 magic");
            SampleSet set;
            using (var stream = new MemoryStream(first.Bytes[seat])) set = SampleSet.Read(stream);
            Check(set.GamesCrashed == 0, $"seat {seat + 1}: no game crashed while recording ({set.GamesCrashed})");
            Check(set.Vocab.Length == CardIndex.Count && set.Vocab.SequenceEqual(CardIndex.Ids), "the file carries the whole card vocabulary in order");
            Check(set.Width == Observation.Width && set.Tag == "proof", "the file carries the width and its tag");
            Check(set.ArchetypeNames.SequenceEqual(Archetypes.Table.Select(entry => entry.Name))
                && set.ArchetypeClasses.SequenceEqual(Archetypes.Table.Select(entry => entry.Class))
                && set.ArchetypeShares.SequenceEqual(Archetypes.Table.Select(entry => entry.Share)),
                "the file carries the whole archetype vocabulary in the meta file's order");
            bool profiles = set.ArchetypeProfiles.Length == Archetypes.Table.Count;
            for (int i = 0; profiles && i < set.ArchetypeProfiles.Length; i++)
                profiles = set.ArchetypeProfiles[i].Length == Observation.ProfileLen
                    && set.ArchetypeProfiles[i].SequenceEqual(Archetypes.Table[i].Profile);
            Check(profiles, "each archetype entry carries its deck profile of " + Observation.ProfileLen + " shorts, the registry's numbers");
            Check(set.Games.Count == first.Results.Count, $"seat {seat + 1}: one game block per game");
            int at = 0;
            for (int g = 0; g < set.Games.Count; g++)
            {
                SampleGame game = set.Games[g];
                GameResult result = first.Results[g];
                Check(game.Index == g && game.Winner == result.Winner && game.Finished == (result.Finished ? 1 : 0) && game.Turns == result.Turns,
                    $"seat {seat + 1}, game {g}: the block's result is the simulator's (winner {result.Winner}, finished {result.Finished}, turn {result.Turns})");
                Check(game.Quality == SampleQuality.Known, $"seat {seat + 1}, game {g}: a clean simulation has known quality");
                Check(game.MineArch == Archetypes.IndexOf("Boarlock") && game.TheirArch == Archetypes.IndexOf("Boarlock"),
                    $"seat {seat + 1}, game {g}: the block names both seats' archetype (a Boarlock mirror)");
                Check(game.Seed == first.Seeds[g] && game.First == first.Firsts[g],
                    $"seat {seat + 1}, game {g}: the block carries the game's seed ({game.Seed}) and first player ({game.First})");
                bool ascending = game.Trace.Length > 0;
                for (int i = 0; ascending && i < game.Trace.Length; i++)
                    ascending = game.Trace[i].Copies >= 1 && (i == 0 || game.Trace[i - 1].Card < game.Trace[i].Card);
                Check(ascending,
                    $"seat {seat + 1}, game {g}: the trace lists {game.Trace.Length} distinct played cards, copies >= 1, ascending");
                Check(game.Decisions.Count > 0 && game.Decisions.Count == first.Choices[seat][g] && game.Steps == game.Decisions.Count
                        && game.Stats[0] == game.Decisions.Count,
                    $"seat {seat + 1}, game {g}: {game.Decisions.Count} decisions written, {first.Choices[seat][g]} made");
                List<Observation> seen = first.Seen[seat].GetRange(at, game.Decisions.Count);
                at += game.Decisions.Count;
                Check(game.MineProfile.Length == Observation.ProfileLen && game.MineProfile.SequenceEqual(seen[0].MineProfile),
                    $"seat {seat + 1}, game {g}: the block carries my deck profile ({Observation.ProfileLen} shorts,"
                    + $" the first decision's observation)");
                int mulligans = 0;
                for (int d = 0; d < game.Decisions.Count; d++)
                {
                    SampleDecision decision = game.Decisions[d];
                    Observation observation = seen[d];
                    Check(decision.Step == d && decision.Seat == seat + 1 && decision.Turn >= 0 && decision.Kind == (observation.Mulligan ? 0 : 1),
                        $"seat {seat + 1}, game {g}, decision {d}: step, seat, turn and kind");
                    Check(decision.Rollouts == 0 && !decision.Labelled,
                        $"seat {seat + 1}, game {g}, decision {d}: a directly recorded decision carries no roll-forward label (rollouts {decision.Rollouts})");
                    // 质量块只有搜索座位给：贪心录音的决定读回来全 0（旗标 0、五个计数 0、词表外行数 0）。
                    Check(decision.Flags == DecisionQualityFlags.None && decision.Attempts == 0 && decision.Completed == 0
                            && decision.Refused == 0 && decision.Voided == 0 && decision.Fault == 0 && decision.Dead == 0
                            && decision.Unindexed == 0,
                        $"seat {seat + 1}, game {g}, decision {d}: a non-search decision carries an all-zero quality block"
                        + $" (flags {decision.Flags}, attempts {decision.Attempts}, unindexed {decision.Unindexed})");
                    int rows = Observation.FixedRows + decision.Hand + decision.Mine + decision.Theirs
                        + Observation.ActivationRows + decision.Counts;
                    Check(decision.Rows == rows && decision.Num.Length == rows * set.Width,
                        $"seat {seat + 1}, game {g}, decision {d}: the state row blocks add up ({rows} rows, no action rows among them)");
                    Check(decision.Card.SequenceEqual(observation.Card) && decision.Card2.SequenceEqual(observation.Card2)
                            && decision.Deck.SequenceEqual(observation.Deck) && decision.Num.SequenceEqual(observation.Num),
                        $"seat {seat + 1}, game {g}, decision {d}: the state rows read back equal to the decision-time observation, cell for cell");
                    bool noActionKind = true;
                    for (int row = 0; noActionKind && row < observation.Rows; row++) noActionKind = observation.Kind(row) != KindAction;
                    Check(noActionKind, $"seat {seat + 1}, game {g}, decision {d}: no state row is of the action kind (11)");
                    Check(decision.Actions == observation.ActionCount
                            && decision.ActionCard.SequenceEqual(observation.ActionCard)
                            && decision.ActionCard2.SequenceEqual(observation.ActionCard2)
                            && decision.ActionNum.SequenceEqual(observation.ActionNum),
                        $"seat {seat + 1}, game {g}, decision {d}: the action block is the observation's action tensor"
                        + $" ({observation.ActionCount} rows), count and every cell");
                    int candidates = Observation.FixedRows - Observation.MaxCandidates, ownDeck = candidates - 1;
                    Check(decision.Deck.Length == rows && decision.Deck.Select((deck, row) => (deck, row)).All(pair =>
                            pair.row == ownDeck ? pair.deck == game.MineArch
                                : pair.row >= candidates && pair.row < Observation.FixedRows
                                    ? pair.deck == -1 || warlockNames.Contains(set.ArchetypeNames[pair.deck])
                                    : pair.deck == -1),
                        $"seat {seat + 1}, game {g}, decision {d}: the deck column names my own deck row and the opponent"
                        + $" class's candidate rows (empty ones -1), nothing else");
                    if (decision.Mulligan)
                    {
                        mulligans++;
                        Check(decision.Actions == 0 && decision.Hand >= 3 && decision.Label == (1 << decision.Hand) - 1 && decision.Phase == MulliganPhase,
                            $"seat {seat + 1}, game {g}, decision {d}: the mulligan is a keep mask over {decision.Hand} hand rows and no actions");
                    }
                    else
                    {
                        Check(decision.Actions >= 1 && decision.Label == 0 && decision.Phase == PlainPhase,
                            $"seat {seat + 1}, game {g}, decision {d}: the label is the index of the first legal action");
                        int type = decision.ActionNum[0];
                        Check(type >= 1 && type <= (int)PlayerTaskType.LAUNCH_STARSHIP + 1,
                            $"seat {seat + 1}, game {g}, decision {d}: the first action row carries a task type ({type})");
                    }
                }
                Check(mulligans == 1, $"seat {seat + 1}, game {g}: one mulligan decision per game ({mulligans})");
                decisions += game.Decisions.Count;
            }

            // 落到磁盘上再读：和从内存里读的一样。
            string path = Path.Combine(Path.GetTempPath(), "league-samples-" + Guid.NewGuid().ToString("N") + ".ls5");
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
        InvariantAssertion();
        RecordedPolicyKinds();
        SampleLogReconciliation();
        SearchSelfPlayAnswers();
        ParallelRunMatchesSerial();
        Console.WriteLine($"PASS league samples: every decision of two Boarlock mirror games is written once with its result, the labels are"
            + $" legal indices, keep masks or visit counts, the archetype vocabulary rides with each archetype's deck profile and each game"
            + $" block with my deck profile, every decision's state rows and action block read back equal to the decision-time observation"
            + $" cell for cell, the same seeds write the same bytes and the file reads the same from disk;"
            + $" {decisions} decisions, {first.Bytes[0].Length + first.Bytes[1].Length} bytes, vocabulary {CardIndex.Count} cards"
            + $", archetype vocabulary {Archetypes.Table.Count}; with the answer-index invariant on, line, greedy, neural and mcts fixtures"
            + $" record three games each on both seats, every plain answer sits inside its action rows and every keep mask inside the hand rows;"
            + " the answer source follows the configuration (the line policy judges for itself, a labeler teaches the other seats,"
            + " mcts without a labeler is search self-play, the rest have no answer): through SeatPolicies an mcts mirror answers -2"
            + " on every plain decision (one count per action row; under the gumbel root the improved-policy counts keep mass on every"
            + " action, without it the raw visit counts add up per seat to the searches' root visits) and the keep mask on the mulligan,"
            + " never -1; decision by decision the counts equal the search's own readouts"
            + " (length = legal count, and on the fallback path sum = root visits with the pick at the visit argmax),"
            + " and so do the per-action means behind the SOLOSTONE_RECORD_Q gate (bit for bit with LastMeanValues, the"
            + " gate-off bytes untouched); the format-5 quality block rides with every decision head (all zero off the search"
            + " seats; on them each decision conserves attempts = completed + refused + dead + voided and the per-seat sums equal"
            + " the policies' own counters), a block that does not add up is refused by the writer, LSAMPLE4 files are refused"
            + " with the resample message; a labelled mcts answers with the teacher's index;"
            + " a line policy behind the game-log wrapper keeps its answers; greedy answers -1");
    }

    // 两局野猪术内战，贪心对贪心，两个座位都记。标答案的一方：换牌全留（阶段 1），其余指第一个合法动作（阶段 3）。
    private static Tapes Record()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        var streams = new[] { new MemoryStream(), new MemoryStream() };
        var choices = new[] { new List<int>(), new List<int>() };
        var countings = new Counting[2];
        var recorders = new RecordingPolicy[2];
        var tapes = new Tapes { Choices = new int[2][], Skipped = new int[2], Seen = new List<Observation>[2] };
        for (int seat = 0; seat < 2; seat++)
        {
            countings[seat] = new Counting(new GreedyPolicy(seat + 1), choices[seat]);
            recorders[seat] = new RecordingPolicy(seat + 1, countings[seat], new SampleWriter(streams[seat], "proof"),
                (game, player, legal) => player.Choice?.ChoiceType == ChoiceType.MULLIGAN ? (legal[^1], MulliganPhase) : (legal[0], PlainPhase),
                (game, player, task, stats) =>
                {
                    stats[0]++;
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD) stats[1]++;
                },
                // 镜像局两边都是野猪术：真实接线（SeatPolicies 从牌表到原型序号）在对拍里过，这里钉的是这个对写进一局的两格。
                (game, player) => (Archetypes.IndexOf("Boarlock"), Archetypes.IndexOf("Boarlock")));
        }
        bool wasCheck = LeagueInvariants.Check;
        LeagueInvariants.Check = true;
        try
        {
            for (int seed = 1; seed <= 2; seed++)
            {
                choices[0].Add(0);
                choices[1].Add(0);
                var spec = new GameSpec(boarlock, boarlock, seed, seed);
                tapes.Seeds.Add(spec.Seed);
                tapes.Firsts.Add(spec.FirstPlayer);
                GameResult result = Runner.Play(spec, recorders[0], recorders[1], check: true);
                foreach (RecordingPolicy recorder in recorders) recorder.CompleteGame(result);
                tapes.Results.Add(result);
            }
        }
        finally { LeagueInvariants.Check = wasCheck; }
        for (int seat = 0; seat < 2; seat++)
        {
            recorders[seat].Dispose();
            tapes.Skipped[seat] = recorders[seat].Skipped;
            tapes.Choices[seat] = choices[seat].ToArray();
            tapes.Seen[seat] = countings[seat].Observations;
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

    // 不变值④的断言本身：开着 Check 时下标越界或指着另一个任务实例就抛，关着时只有一次字段读、不查。
    private static void InvariantAssertion()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        Game game = Runner.NewGame(new GameSpec(boarlock, boarlock, Seed: 7, FirstPlayer: 1));
        IReadOnlyList<PlayerTask> legal = Runner.Legal(game);
        Check(legal.Count >= 2, $"a fresh game offers at least two choices ({legal.Count})");
        bool wasCheck = LeagueInvariants.Check;
        try
        {
            LeagueInvariants.Check = true;
            LeagueInvariants.AnswerPointsAtTask(legal, legal[0], 0);
            Check(Throws<InvalidOperationException>(() => LeagueInvariants.AnswerPointsAtTask(legal, legal[0], legal.Count)),
                "an answer index past the legal list throws");
            Check(Throws<InvalidOperationException>(() => LeagueInvariants.AnswerPointsAtTask(legal, legal[0], 1)),
                "an answer index pointing at another task instance throws");
            LeagueInvariants.Check = false;
            LeagueInvariants.AnswerPointsAtTask(legal, legal[0], legal.Count);
        }
        finally { LeagueInvariants.Check = wasCheck; }
    }

    // 不变值④（设计第 3 节）：--check 下录音策略在每个决定上查答案下标指回策略交回来的任务实例。
    // 四种策略各三局、两个座位都录：line（自己会判，答案就是 Last）、greedy、neural fixture、mcts fixture（后三种请线策略标答案）。
    // 样本读回来的每个普通决定答案在动作行内，每个换牌掩码不超过手牌行数、每一位是 0 或 1；动作行数 = min(合法动作数, 512)（换牌是 0）。
    private static void RecordedPolicyKinds()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList priest = decks.First(deck => deck.Id == "953d43b55ac7");
        DeckList boarlock = decks.First(deck => deck.Id == "067cbecd0b99");
        int arch1 = Archetypes.IndexOf(priest.Archetype), arch2 = Archetypes.IndexOf(boarlock.Archetype);
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        string model = Path.Combine(root, "tests", "league-tools", "data", "tiny-evaluator.onnx");
        var kinds = new (string Name, Func<int, IPolicy> Make)[]
        {
            ("line", seed => new BoarlockLinePolicy(new GreedyPolicy(seed))),
            ("greedy", seed => new GreedyPolicy(seed)),
            ("neural", seed => new NeuralPolicy(model, seed)),
            ("mcts", seed => new MctsPolicy(new OnnxEvaluator(model), seed, 8) { WaveSize = 8 }),
        };
        bool wasCheck = LeagueInvariants.Check;
        LeagueInvariants.Check = true;
        try
        {
            foreach (var kind in kinds)
            {
                var streams = new[] { new MemoryStream(), new MemoryStream() };
                var acting = new[] { new Switchable(), new Switchable() };
                var teachers = new[] { new Switchable(), new Switchable() };
                var judges = new BoarlockLinePolicy[2];
                var legalCounts = new[] { new List<int>(), new List<int>() };
                var recorders = new RecordingPolicy[2];
                for (int seat = 0; seat < 2; seat++)
                {
                    int number = seat;
                    recorders[seat] = new RecordingPolicy(seat + 1, acting[seat], new SampleWriter(streams[seat], "proof-" + kind.Name),
                        (game, player, legal) => judges[number] != null
                            ? judges[number].Last
                            : ((BoarlockLinePolicy)teachers[number].Inner).Judge(game, player, legal),
                        null,
                        (game, player) => player.PlayerId == 1 ? (arch1, arch2) : (arch2, arch1));
                }
                int kindDecisions = 0;
                for (int game = 1; game <= 3; game++)
                {
                    int seed = 60001 + game - 1;
                    for (int seat = 0; seat < 2; seat++)
                    {
                        IPolicy policy = kind.Make(seed * 7919 + seat + 1);
                        judges[seat] = policy as BoarlockLinePolicy;
                        acting[seat].Inner = new Probe(policy, legalCounts[seat]);
                        teachers[seat].Inner = new BoarlockLinePolicy(new GreedyPolicy(seed * 7919 + 10 + seat));
                    }
                    Runner.Play(new GameSpec(priest, boarlock, Seed: seed, FirstPlayer: game % 2 == 1 ? 1 : 2),
                        recorders[0], recorders[1], check: true);
                }
                for (int seat = 0; seat < 2; seat++)
                {
                    recorders[seat].Dispose();
                    Check(recorders[seat].Skipped == 0, $"{kind.Name}, seat {seat + 1}: no decision was skipped ({recorders[seat].Skipped})");
                    SampleSet set;
                    using (var stream = new MemoryStream(streams[seat].ToArray())) set = SampleSet.Read(stream);
                    Check(set.Games.Count == 3, $"{kind.Name}, seat {seat + 1}: three game blocks were written ({set.Games.Count})");
                    int at = 0;
                    foreach (SampleGame game in set.Games)
                    {
                        int mine = seat == 0 ? arch1 : arch2, theirs = seat == 0 ? arch2 : arch1;
                        Check(game.MineArch == mine && game.TheirArch == theirs,
                            $"{kind.Name}, seat {seat + 1}, game {game.Index}: the block names both seats' archetypes ({game.MineArch}, {game.TheirArch})");
                        foreach (SampleDecision decision in game.Decisions)
                        {
                            int legalCount = legalCounts[seat][at++];
                            Check(decision.Actions <= Observation.MaxActions
                                && decision.Actions == (decision.Mulligan ? 0 : Math.Min(legalCount, Observation.MaxActions)),
                                $"{kind.Name}, seat {seat + 1}, game {game.Index}, decision {decision.Step}:"
                                + $" {decision.Actions} action rows for {legalCount} legal actions");
                            if (decision.Mulligan)
                            {
                                Check(decision.Label >= 0 && (decision.Label >> decision.Hand) == 0,
                                    $"{kind.Name}, seat {seat + 1}, game {game.Index}, decision {decision.Step}:"
                                    + $" the keep mask sits inside the {decision.Hand} hand rows");
                                for (int row = 0; row < decision.Hand; row++)
                                {
                                    int bit = (decision.Label >> row) & 1;
                                    Check(bit == 0 || bit == 1,
                                        $"{kind.Name}, seat {seat + 1}, game {game.Index}, decision {decision.Step}: keep mask bit {row} is {bit}");
                                }
                            }
                            else
                            {
                                Check(decision.Actions >= 1 && decision.Label >= 0 && decision.Label < decision.Actions,
                                    $"{kind.Name}, seat {seat + 1}, game {game.Index}, decision {decision.Step}:"
                                    + $" answer {decision.Label} points inside the {decision.Actions} action rows");
                            }
                            kindDecisions++;
                        }
                    }
                    Check(at == legalCounts[seat].Count,
                        $"{kind.Name}, seat {seat + 1}: one legal count per recorded decision ({at} / {legalCounts[seat].Count})");
                }
                Check(kindDecisions > 0, $"{kind.Name}: decisions were recorded on both seats ({kindDecisions})");
            }
        }
        finally { LeagueInvariants.Check = wasCheck; }
    }

    // 不变值⑪：带 --log-dir 录 3 局样本和对局日志（贪心对贪心，两个座位都记）。
    // 钉住：文件尾的对局数、决定数、没打完的局数和往后模拟的数等于实际读出来的；
    // 每个座位的样本文件里每一局的决定行数等于那一局对局日志里这个座位的「# decision, … seat N …」块数；
    // 打完了的局按决定座位算结果格（赢 1、输 0、平 0.5），取值集合 ⊆ {0, 0.5, 1}。
    private static void SampleLogReconciliation()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        string root = Path.Combine(Path.GetTempPath(), "league-samples-readback-" + Guid.NewGuid().ToString("N"));
        string sampleDir = Path.Combine(root, "samples");
        string logDir = Path.Combine(root, "logs");
        int decisions = 0, rows = 0, outcomes = 0;
        var outcomeValues = new SortedSet<double>();
        try
        {
            var options = CommandLine.Parse(new[]
            {
                "--policy", "greedy", "--opponent-policy", "greedy",
                "--samples-dir", sampleDir, "--log-dir", logDir, "--check",
            });
            var results = new List<GameResult>();
            using (var seats = SeatPolicies.Open(options, "readback"))
            {
                for (int game = 1; game <= 3; game++)
                {
                    int seed = 100 + game;
                    var spec = new GameSpec(boarlock, boarlock, seed, game % 2 == 1 ? 1 : 2);
                    var log = GameLog.Open(logDir, $"game-{spec.Seed}-first{spec.FirstPlayer}.log", spec,
                        seats.Description, options.Check,
                        "dotnet run -c Release --project sim/league/LeagueSim.csproj -- --deck " + boarlock.Id
                        + " --seed " + spec.Seed + " --games 1 --first " + spec.FirstPlayer);
                    seats.Log = log;
                    IPolicy first = seats.Seat(1, boarlock, spec.Seed);
                    IPolicy second = seats.Seat(2, boarlock, spec.Seed);
                    GameResult result = Runner.Play(spec, first, second, check: options.Check,
                        traced: (g, task, step, done) => log.Action(step, g.Turn, done, g));
                    log.Result(result);
                    log.Save();
                    results.Add(result);
                }
                seats.Finish(0, 0);   // 关掉最后一局的块再写文件尾（Close 是懒的）
            }
            for (int seat = 1; seat <= 2; seat++)
            {
                byte[] bytes = File.ReadAllBytes(Path.Combine(sampleDir, $"readback-seat{seat}.ls5"));
                SampleSet set;
                using (var stream = new MemoryStream(bytes)) set = SampleSet.Read(stream);
                var declared = SampleTrailer(bytes);
                int actualDecisions = set.Games.Sum(game => game.Decisions.Count);
                int actualRows = set.Games.Sum(game => game.Decisions.Sum(decision => decision.Rows));
                int actualSteps = set.Games.Sum(game => game.Steps);
                Check(declared.Games == results.Count && declared.Games == set.Games.Count,
                    $"seat {seat}: the trailer says {declared.Games} game(s), the file holds {set.Games.Count}");
                Check(declared.Decisions == actualDecisions && declared.Decisions == actualSteps,
                    $"seat {seat}: the trailer says {declared.Decisions} decision(s), the file holds {actualDecisions}"
                    + $" decision rows ({actualRows} state rows) over {actualSteps} steps");
                Check(declared.Unfinished == set.Games.Count(game => game.Finished == 0)
                        && declared.Unfinished == set.GamesUnfinished,
                    $"seat {seat}: the trailer says {declared.Unfinished} unfinished game(s), the file holds"
                    + $" {set.Games.Count(game => game.Finished == 0)}");
                Check(declared.Crashed == 0,
                    $"seat {seat}: the trailer says {declared.Crashed} crashed game(s)");
                Check(declared.Rollouts == 0 && declared.RolloutCrashed == 0 && declared.RolloutUnfinished == 0
                        && set.Rollouts == 0 && set.RolloutCrashed == 0 && set.RolloutUnfinished == 0,
                    $"seat {seat}: the trailer's roll-forward counts are zero for directly recorded games");
                for (int g = 0; g < set.Games.Count; g++)
                {
                    SampleGame game = set.Games[g];
                    GameResult result = results[g];
                    Check(game.Index == g && game.Seed == 100 + g + 1 && game.First == (g % 2 == 0 ? 1 : 2),
                        $"seat {seat}, game {g}: the block's index, seed ({game.Seed}) and first ({game.First})");
                    Check(game.Finished == (result.Finished ? 1 : 0) && game.Winner == result.Winner,
                        $"seat {seat}, game {g}: the block's result is the simulator's (winner {result.Winner},"
                        + $" finished {result.Finished})");
                    Check(game.Steps == game.Decisions.Count,
                        $"seat {seat}, game {g}: the block says {game.Steps} steps and holds"
                        + $" {game.Decisions.Count} decisions");
                    Check(game.Winner == 0 || game.Winner == 1 || game.Winner == 2,
                        $"seat {seat}, game {g}: the winner {game.Winner} is 0, 1 or 2");
                    foreach (SampleDecision decision in game.Decisions)
                    {
                        Check(decision.Seat == seat && decision.Rows == Observation.FixedRows
                                + Observation.ActivationRows + decision.Hand + decision.Mine
                                + decision.Theirs + decision.Counts,
                            $"seat {seat}, game {g}, decision {decision.Step}: seat {decision.Seat} and"
                            + $" {decision.Rows} state rows");
                        decisions++;
                        rows += decision.Rows;
                        if (game.Finished != 1) continue;
                        double outcome = game.Winner == 0 ? 0.5 : game.Winner == decision.Seat ? 1 : 0;
                        Check(outcome == 0 || outcome == 0.5 || outcome == 1,
                            $"seat {seat}, game {g}, decision {decision.Step}: outcome cell {outcome}");
                        outcomeValues.Add(outcome);
                        outcomes++;
                    }
                    // 非 mcts 座位每个决定在日志里正好一行「# decision, turn …, seat N …」（换牌也一样），
                    // 录音策略每个决定也正好落一行样本：两个数要相等。
                    string[] logLines = File.ReadAllLines(Path.Combine(logDir,
                        $"game-{game.Seed}-first{game.First}.log"));
                    int blocks = logLines.Count(line => line.StartsWith("# decision,", StringComparison.Ordinal)
                        && line.Contains($"seat {seat} ", StringComparison.Ordinal));
                    Check(blocks == game.Decisions.Count,
                        $"seat {seat}, game {g}: the game log holds {blocks} decision blocks for seat {seat},"
                        + $" the sample file {game.Decisions.Count}");
                }
            }
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
        Check(decisions > 100, $"enough decisions were reconciled ({decisions})");
        Check(outcomes > 0 && outcomeValues.All(value => value == 0 || value == 0.5 || value == 1),
            $"outcome cells are non-empty and inside 0, 0.5 or 1 ({outcomes} cells, values"
            + $" {string.Join(", ", outcomeValues)})");
        Console.WriteLine($"PASS invariant 11 sample reconciliation: 3 games with game logs, {decisions} decisions and"
            + $" {rows} state rows; the trailer counts equal the rows, each seat's game-log decision blocks equal"
            + $" its sample decision rows, the {outcomes} outcome cells are inside {{0, 0.5, 1}}");
    }

    // 搜索自博弈的答案（设计第 3、6、8 节）：没配老师的 mcts 座位每个普通决定的答案是 -2 加根访问分布，换牌是留位；
    // 答案来源按配置定（SeatPolicies.SourceOf），不从策略实现了哪个接口推。钉住：
    // ① 配置表；② 真实接线（SeatPolicies，mcts 对 mcts，--samples-dir）：普通决定全是 -2、计数和动作行同长、
    // 没有负数——Gumbel 根目标（缺省开）下答案是改进策略的量化计数（每动作 ≥ 1、和 ≥ 合法数），回退路径
    // （SOLOSTONE_GUMBEL=0）下是原始访问数（逐座位之和 = 搜索座位身上的 SumRootVisits 加唯一合法动作的决定数），
    // 没有 -1，换牌是全留的留位（fixture 的换牌头全留）；③ 手工接线逐决定对搜索自己的读数（和 = LastRootVisits、
    // 长度 = 合法动作数；终选的复算合同按 Gumbel 与回退分开钉——SOLOSTONE_PICK_TEMP 开（缺省 0＝argmax）时
    // 终选是访问分布的采样，复算合同只钉缺省关的路径）；④ 配了 --labeler 答案回到老师的下标，没有 -2；
    // ⑤ 线策略带 --log-dir 答案不丢（壳不转发接口，按类型推会把它推成「没有答案」）；⑥ 贪心不配老师照旧 -1。
    private static void SearchSelfPlayAnswers()
    {
        Check(SeatPolicies.SourceOf("line-boarlock", null) == AnswerSource.Self
                && SeatPolicies.SourceOf("line-boarlock", "line-boarlock") == AnswerSource.Self
                && SeatPolicies.SourceOf("mcts", null) == AnswerSource.Search
                && SeatPolicies.SourceOf("mcts", "line-boarlock") == AnswerSource.Teacher
                && SeatPolicies.SourceOf("neural", "line-boarlock") == AnswerSource.Teacher
                && SeatPolicies.SourceOf("greedy", null) == AnswerSource.None
                && SeatPolicies.SourceOf("random", null) == AnswerSource.None,
            "the answer source follows the configuration: the line policy judges for itself, a labeler teaches every other seat,"
            + " mcts without a labeler is search self-play, the rest have no answer");
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        string root = Path.Combine(Path.GetTempPath(), "league-samples-search-" + Guid.NewGuid().ToString("N"));
        try
        {
            SearchedAnswersThroughSeatPolicies(boarlock, Path.Combine(root, "search"));
            SearchedAnswersThroughSeatPolicies(boarlock, Path.Combine(root, "search-q"), recordQ: true);
            LoggingPreservesSearch(boarlock, Path.Combine(root, "transparent"));
            TeacherAnswersWithALabeler(boarlock, Path.Combine(root, "labelled"));
            LineAnswersSurviveTheLog(boarlock, Path.Combine(root, "logged"));
            GreedyHasNoAnswer(boarlock, Path.Combine(root, "greedy"));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
        SearchedAnswersAgainstTheSearchReadouts(boarlock);
    }

    // tiny-evaluator fixture（tools/league/train/fixture.py 生成的、没有网络的小模型）：换牌全留，值在 0.5 附近。
    private static string TinyEvaluator()
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        string model = Path.Combine(root, "tests", "league-tools", "data", "tiny-evaluator.onnx");
        Check(File.Exists(model), "the tiny evaluator fixture is in the tree (" + model + ")");
        return model;
    }

    // 走 SeatPolicies 的真实接线打一局野猪术内战（先手 1），返回两个座位的样本文件和座位上建过的 mcts 策略。
    // 给了 --log-dir 就照 Program 的路子开一局日志。
    private static (SampleSet[] Sets, IReadOnlyList<MctsPolicy> Seats) PlayThroughSeatPolicies(string[] arguments, DeckList deck, int seed, string tag)
    {
        var options = CommandLine.Parse(arguments);
        using var seats = SeatPolicies.Open(options, tag);
        var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: 1);
        GameLog log = options.LogDir == null ? null
            : GameLog.Open(options.LogDir, $"game-{spec.Seed}-first{spec.FirstPlayer}.log", spec, seats.Description, options.Check,
                "dotnet run -c Release --project sim/league/LeagueSim.csproj -- --deck " + deck.Id + " --seed " + spec.Seed);
        seats.Log = log;
        IPolicy first = seats.Seat(1, deck, deck, spec.Seed), second = seats.Seat(2, deck, deck, spec.Seed);
        GameResult result = Runner.Play(spec, first, second, check: options.Check,
            traced: log == null ? null : (g, task, step, done) => log.Action(step, g.Turn, done, g));
        log?.Result(result);
        log?.Save();
        seats.CompleteGame(result);
        seats.Finish(0, 0);   // 关掉最后一局的块再写文件尾（Close 是懒的）
        Check(result.Finished, $"{tag}: the game finished ({result.Error ?? "-"})");
        var sets = new SampleSet[2];
        for (int seat = 1; seat <= 2; seat++)
        {
            using var stream = File.OpenRead(Path.Combine(options.SamplesDir, $"{tag}-seat{seat}.ls5"));
            sets[seat - 1] = SampleSet.Read(stream);
        }
        return (sets, seats.MctsSeats);
    }

    // 走完整的座位包装链，单测裸策略发现不了日志层吞掉胜率的问题。
    private static void LoggingPreservesSearch(DeckList deck, string dir)
    {
        string[] args = { "--samples-dir", dir, "--policy", "mcts", "--model", TinyEvaluator(),
            "--mcts-simulations", "8", "--mcts-wave", "4", "--strict-pool" };
        var plain = PlayThroughSeatPolicies(args, deck, 9731017, "plain").Sets;
        var logged = PlayThroughSeatPolicies(args.Concat(new[] { "--log-dir", dir }).ToArray(), deck, 9731017, "logged").Sets;
        for (int seat = 0; seat < 2; seat++)
        {
            var a = plain[seat].Games.Single();
            var b = logged[seat].Games.Single();
            Check(a.Quality == (SampleQuality.Known | SampleQuality.SearchAudited) && b.Quality == a.Quality,
                $"seat {seat}: both samples require a clean search audit ({a.Quality}, {b.Quality})");
            Check(a.Winner == b.Winner && a.Decisions.Count == b.Decisions.Count,
                $"seat {seat}: logging changed the result or trajectory length");
            int searched = 0;
            foreach (var (x, y) in a.Decisions.Zip(b.Decisions))
            {
                Check(x.Turn == y.Turn && x.Label == y.Label && x.Card.SequenceEqual(y.Card)
                    && x.Card2.SequenceEqual(y.Card2) && x.Deck.SequenceEqual(y.Deck) && x.Num.SequenceEqual(y.Num)
                    && x.ActionCard.SequenceEqual(y.ActionCard) && x.ActionCard2.SequenceEqual(y.ActionCard2)
                    && x.ActionNum.SequenceEqual(y.ActionNum) && (x.Visits ?? []).SequenceEqual(y.Visits ?? []),
                    $"seat {seat} step {x.Step}: logging changed observations or actions");
                Check(x.Value.Equals(y.Value), $"seat {seat} step {x.Step}: logging changed value {x.Value} to {y.Value}");
                if (x.Label != -2 || x.Actions <= 1) continue;
                Check(y.Value is >= 0 and <= 1 && y.Visits.Any(n => n > 0), $"invalid search at {y.Step}");
                searched++;
            }
            Check(searched > 0, $"seat {seat}: no comparable search decisions");
        }
    }

    // ②：mcts 对 mcts、没配老师。普通决定 -2 加访问数（和动作行同长、没有负数），换牌是留位，整份文件没有 -1；
    // 逐座位的访问数之和 = SumRootVisits（策略只累计搜过的决定）+ 唯一合法动作的决定数（没搜索，访问数是 { 1 }）。
    // recordQ（门开）跑第二遍：头说明带 record-q=1，每个 -2 决定的均值段在（一个动作一个值），换牌没有；
    // 门关的字节照旧（头说明没有这个标记、Means 全是 null）。
    private static void SearchedAnswersThroughSeatPolicies(DeckList deck, string dir, bool recordQ = false)
    {
        string[] search = { "--policy", "mcts", "--opponent-policy", "mcts", "--model", TinyEvaluator(),
            "--mcts-simulations", SearchSimulations, "--mcts-wave", SearchWave };
        bool was = SeatPolicies.RecordQ;
        SeatPolicies.RecordQ = recordQ;
        SampleSet[] sets;
        IReadOnlyList<MctsPolicy> seats;
        try
        {
            (sets, seats) = PlayThroughSeatPolicies(
                search.Concat(new[] { "--samples-dir", dir, "--check" }).ToArray(), deck, 5, recordQ ? "search-q" : "search");
        }
        finally { SeatPolicies.RecordQ = was; }
        Check(seats.Count == 2, $"two mcts seats were built ({seats.Count})");
        int plain = 0, mulligans = 0, finiteMeans = 0;
        for (int seat = 0; seat < 2; seat++)
        {
            SampleSet set = sets[seat];
            Check(set.Games.Count == 1 && set.Games[0].Finished == 1 && set.Games[0].Decisions.Count > 0,
                $"seat {seat + 1}: one finished game block with decisions ({set.Games.Count} block, {set.Games.Sum(game => game.Decisions.Count)} decisions)");
            if (recordQ)
                Check(set.Tag.Contains("; record-q=1", StringComparison.Ordinal),
                    $"seat {seat + 1}: the gate-on header names the mean values ({set.Tag})");
            else
                Check(!set.Tag.Contains("record-q", StringComparison.Ordinal),
                    $"seat {seat + 1}: the gate-off header carries no mean marker ({set.Tag})");
            long written = 0, attempts = 0, completed = 0, refused = 0, dead = 0, voided = 0, fault = 0;
            int singles = 0, searched = 0, fallbackFlags = 0;
            MctsPolicy policy = seats[seat];
            foreach (SampleDecision decision in set.Games[0].Decisions)
            {
                // 质量块（格式 5）：搜索座位每个决定一份。词表旗标跟着词表外行数走，这个在每个决定上都成立。
                Check(((decision.Flags & DecisionQualityFlags.VocabMissing) != 0) == (decision.Unindexed > 0),
                    $"seat {seat + 1}, step {decision.Step}: the vocab-missing flag follows the unindexed rows (flags {decision.Flags},"
                    + $" unindexed {decision.Unindexed})");
                if (decision.Mulligan)
                {
                    mulligans++;
                    // 换牌不走搜索：尝试和出口计数全 0，只剩词表外行数和它的旗标
                    // （fixture 模型不报没见过的卡，没有 keep_all / unseen_root 旗标）。
                    Check(decision.Attempts == 0 && decision.Completed == 0 && decision.Refused == 0 && decision.Dead == 0
                            && decision.Voided == 0 && decision.Fault == 0
                            && (decision.Flags & ~(DecisionQualityFlags.VocabMissing | DecisionQualityFlags.UnseenRoot
                                | DecisionQualityFlags.KeepAll)) == 0,
                        $"seat {seat + 1}, step {decision.Step}: the mulligan carries a zero-count quality block (flags {decision.Flags},"
                        + $" attempts {decision.Attempts}, unindexed {decision.Unindexed})");
                    Check(decision.Label == (1 << decision.Hand) - 1 && decision.Actions == 0 && decision.Visits == null && decision.Phase == 0
                            && decision.Means == null,
                        $"seat {seat + 1}, step {decision.Step}: the mulligan answer is the keep mask of the whole hand"
                        + $" ({decision.Label} over {decision.Hand} rows), no action rows, no visit counts, no means");
                    continue;
                }
                plain++;
                // 普通决定的质量块按守恒读回：尝试 == 完成+拒答+死路+作废（写侧会拦不平的块，这里钉落盘往返）。
                Check(decision.Attempts == decision.Completed + decision.Refused + decision.Dead + decision.Voided,
                    $"seat {seat + 1}, step {decision.Step}: the search quality block splits its attempts exactly"
                    + $" ({decision.Attempts} = {decision.Completed} + {decision.Refused} + {decision.Dead} + {decision.Voided})");
                Check(decision.Label == -2 && decision.Visits != null,
                    $"seat {seat + 1}, step {decision.Step}: a search self-play decision answers -2 with visit counts (label {decision.Label})");
                Check(decision.Visits.Length == decision.Actions && decision.Actions >= 1 && decision.Visits.All(visit => visit >= 0),
                    $"seat {seat + 1}, step {decision.Step}: {decision.Visits.Length} visit counts, one per action row ({decision.Actions}), none negative");
                if (recordQ)
                {
                    Check(decision.Means != null && decision.Means.Length == decision.Actions,
                        $"seat {seat + 1}, step {decision.Step}: the mean tail carries one value per action"
                        + $" ({decision.Means?.Length ?? -1} of {decision.Actions})");
                    bool sane = true;
                    foreach (float mean in decision.Means) sane &= float.IsNaN(mean) || !float.IsInfinity(mean);
                    Check(sane, $"seat {seat + 1}, step {decision.Step}: every mean is NaN (never visited) or a finite value");
                    if (decision.Means.Any(mean => !float.IsNaN(mean))) finiteMeans++;
                }
                else
                    Check(decision.Means == null,
                        $"seat {seat + 1}, step {decision.Step}: the gate-off file carries no per-action means");
                // 质量块的出口分账：每个决定守恒（读侧也核，这里钉真实接线的数）；唯一合法动作的决定不搜索，也全 0；
                // 搜过的决定尝试数 = 模拟数、回传 ≥ 1（没有退回时），拒答/死路/截断/作废各带自己的旗标，fallback 位只在退回的决定上。
                Check(decision.Attempts == decision.Completed + decision.Refused + decision.Dead + decision.Voided
                        && decision.Attempts >= 0 && decision.Completed >= 0 && decision.Refused >= 0 && decision.Dead >= 0
                        && decision.Voided >= 0 && decision.Fault >= 0 && decision.Unindexed >= 0,
                    $"seat {seat + 1}, step {decision.Step}: the quality block conserves"
                        + $" ({decision.Attempts} = {decision.Completed} + {decision.Refused} + {decision.Dead} + {decision.Voided})");
                bool fallback = (decision.Flags & DecisionQualityFlags.Fallback) != 0;
                if (decision.Actions == 1)
                {
                    singles++;
                    Check(decision.Attempts == 0 && decision.Completed == 0 && !fallback,
                        $"seat {seat + 1}, step {decision.Step}: a single-action decision does not search (attempts {decision.Attempts})");
                }
                else
                {
                    searched++;
                    attempts += decision.Attempts;
                    completed += decision.Completed;
                    refused += decision.Refused;
                    dead += decision.Dead;
                    voided += decision.Voided;
                    fault += decision.Fault;
                    Check(decision.Attempts >= int.Parse(SearchSimulations) && decision.Attempts <= 4 * int.Parse(SearchSimulations)
                            && (decision.Completed == int.Parse(SearchSimulations) || decision.Attempts == 4 * int.Parse(SearchSimulations)),
                        $"seat {seat + 1}, step {decision.Step}: a searched decision accounts for every simulation"
                        + $" ({decision.Attempts} attempts, {decision.Completed} completed, {decision.Refused} refused, {decision.Dead} dead, {decision.Voided} voided)");
                    if (fallback) fallbackFlags++;
                    Check(fallback == (decision.Completed == 0),
                        $"seat {seat + 1}, step {decision.Step}: the fallback flag sits exactly on the decisions without output"
                        + $" (fallback {fallback}, completed {decision.Completed})");
                    Check(((decision.Flags & DecisionQualityFlags.RefusedLeaf) != 0) == (decision.Refused > 0)
                            && ((decision.Flags & DecisionQualityFlags.DeadEnd) != 0) == (decision.Dead > 0)
                            && ((decision.Flags & DecisionQualityFlags.VocabMissing) != 0) == (decision.Unindexed > 0)
                            && ((decision.Flags & DecisionQualityFlags.Illegal) == 0 || decision.Voided > 0)
                            && ((decision.Flags & DecisionQualityFlags.UniformPrior) == 0 || policy.UniformPriors > 0),
                        $"seat {seat + 1}, step {decision.Step}: the refusal and padding flags follow their counts (flags {decision.Flags})");
                }
                // Gumbel 根目标（缺省开）：答案已换成改进策略的量化计数（每动作 ≥ 1、和 ≥ 合法数）；
                // 回退的决定仍写全 0（有退回时这条让位，按上面的 ≥ 0 钉）；叶子被拒的候选没有真值，改进计数留 0，
                // 拒答过的决定也不在这条之内。
                if (Search.Gumbel && seats[seat].Fallbacks == 0 && decision.Refused == 0)
                    Check(decision.Visits.All(visit => visit >= 1) && decision.Visits.Sum() >= decision.Actions,
                        $"seat {seat + 1}, step {decision.Step}: the improved-policy counts keep mass on every action"
                        + $" (min {decision.Visits.Min()}, sum {decision.Visits.Sum()} over {decision.Actions} rows)");
                Check(decision.Phase == 0, $"seat {seat + 1}, step {decision.Step}: a search answer carries no phase ({decision.Phase})");
                written += decision.Visits.Sum();
            }
            // 按座位汇总：质量块的和等于策略自己的累计读数（SeatPolicies 的接线逐决定取 LastQuality）；
            // 回传之和等于根访问数（唯一合法动作的决定没有搜索、不进 SumRootVisits，和上面 singles 的算法一致）。
            Check(searched > 0 && attempts == policy.SumAttempts,
                $"seat {seat + 1}: the quality blocks' attempts add up to the policy's ({attempts} against {policy.SumAttempts} over {searched} decisions)");
            Check(completed == policy.SumRootVisits,
                $"seat {seat + 1}: the quality blocks' completed add up to the policy's root visits ({completed} against {policy.SumRootVisits})");
            Check(refused == policy.RefusedLeaves && dead == policy.DeadEnds + policy.Truncated && voided == policy.VoidSimulations
                    && fault == policy.InternalFaults,
                $"seat {seat + 1}: refused {refused}/{policy.RefusedLeaves}, dead {dead}/{policy.DeadEnds + policy.Truncated},"
                + $" voided {voided}/{policy.VoidSimulations}, fault {fault}/{policy.InternalFaults} match the policy's counters");
            Check(fallbackFlags == policy.Fallbacks,
                $"seat {seat + 1}: {fallbackFlags} decisions carry the fallback flag, the policy counted {policy.Fallbacks} fallbacks");
            Check(policy.VocabMissingDecisions == set.Games[0].Decisions.Count(d => !d.Mulligan && (d.Flags & DecisionQualityFlags.VocabMissing) != 0),
                $"seat {seat + 1}: the vocabulary flag sits on {policy.VocabMissingDecisions} searched decisions");
            // 「和 = 根访问数」是原始访问数的合同（回退路径）；Gumbel 下答案是量化改进策略计数，和不再等于它。
            if (!Search.Gumbel)
                Check(written == seats[seat].SumRootVisits + singles,
                    $"seat {seat + 1}: the visit counts add up to the root visits of every search ({written} written against"
                    + $" {seats[seat].SumRootVisits} searched + {singles} single-action decisions)");
        }
        Check(plain > 20 && mulligans == 2, $"the mirror wrote {plain} plain decisions and {mulligans} mulligans");
        if (recordQ)
            Check(finiteMeans > 0, $"the gate-on run carried real per-action means in {finiteMeans} decision(s)");
    }

    // ④：mcts 对 mcts 配了 --labeler：答案来源是老师，普通决定是老师的下标、换牌是老师的留位，阶段是老师的，没有 -2。
    private static void TeacherAnswersWithALabeler(DeckList deck, string dir)
    {
        string[] search = { "--policy", "mcts", "--opponent-policy", "mcts", "--model", TinyEvaluator(),
            "--mcts-simulations", SearchSimulations, "--mcts-wave", SearchWave, "--labeler", "line-boarlock" };
        (SampleSet[] sets, _) = PlayThroughSeatPolicies(search.Concat(new[] { "--samples-dir", dir, "--check" }).ToArray(), deck, 6, "labelled");
        int answers = 0;
        for (int seat = 0; seat < 2; seat++)
        {
            Check(sets[seat].Tag.Contains("answers labelled by line-boarlock", StringComparison.Ordinal),
                $"seat {seat + 1}: the file header names the labeler ({sets[seat].Tag})");
            foreach (SampleDecision decision in sets[seat].Games.SelectMany(game => game.Decisions))
            {
                answers++;
                Check(decision.Label >= 0 && decision.Visits == null && decision.Phase > 0,
                    $"seat {seat + 1}, step {decision.Step}: a labelled seat answers with the teacher's index or keep mask"
                    + $" (label {decision.Label}, phase {decision.Phase}), never visit counts");
                Check(decision.Mulligan
                        ? decision.Actions == 0 && (decision.Label >> decision.Hand) == 0
                        : decision.Label < decision.Actions,
                    $"seat {seat + 1}, step {decision.Step}: the teacher's answer sits inside the {(decision.Mulligan ? "hand" : "action")} rows");
            }
        }
        Check(answers > 20, $"the labelled mirror wrote {answers} answered decisions");
    }

    // ⑤：线策略对线策略带 --log-dir： LoggedPolicy 包在线策略外面，答案（下标、留位、阶段）照旧一条不丢。
    private static void LineAnswersSurviveTheLog(DeckList deck, string dir)
    {
        string logDir = Path.Combine(dir, "logs");
        (SampleSet[] sets, _) = PlayThroughSeatPolicies(new[]
        {
            "--policy", "line-boarlock", "--opponent-policy", "line-boarlock", "--samples-dir", Path.Combine(dir, "samples"), "--log-dir", logDir, "--check",
        }, deck, 7, "logged");
        string[] logs = Directory.Exists(logDir) ? Directory.GetFiles(logDir) : Array.Empty<string>();
        Check(logs.Length == 1, $"one game log was written beside the samples ({logs.Length})");
        for (int seat = 0; seat < 2; seat++)
        {
            int answers = 0;
            foreach (SampleDecision decision in sets[seat].Games.SelectMany(game => game.Decisions))
            {
                answers++;
                Check(decision.Label >= 0 && decision.Phase > 0 && decision.Visits == null,
                    $"seat {seat + 1}, step {decision.Step}: the line policy's answer survives the log wrapper (label {decision.Label}, phase {decision.Phase})");
                Check(decision.Mulligan ? (decision.Label >> decision.Hand) == 0 : decision.Label < decision.Actions,
                    $"seat {seat + 1}, step {decision.Step}: the answer sits inside the {(decision.Mulligan ? "hand" : "action")} rows");
            }
            Check(answers > 20, $"seat {seat + 1}: the logged line mirror wrote {answers} answered decisions");
        }
    }

    // ⑥：贪心对贪心不配老师：没有答案，-1、没有访问数、阶段 0，换牌也一样。
    private static void GreedyHasNoAnswer(DeckList deck, string dir)
    {
        (SampleSet[] sets, _) = PlayThroughSeatPolicies(new[] { "--policy", "greedy", "--opponent-policy", "greedy", "--samples-dir", dir, "--check" }, deck, 8, "greedy");
        int decisions = 0;
        for (int seat = 0; seat < 2; seat++)
            foreach (SampleDecision decision in sets[seat].Games.SelectMany(game => game.Decisions))
            {
                decisions++;
                Check(decision.Label == -1 && decision.Visits == null && decision.Phase == 0,
                    $"seat {seat + 1}, step {decision.Step}: an unlabelled seat has no answer (label {decision.Label}, phase {decision.Phase})");
            }
        Check(decisions > 20, $"the greedy mirror wrote {decisions} decisions");
    }

    // ③：录音策略包一个搜索探针，逐决定对搜索自己的读数。探针在搜索之后、录音策略问答案之前记下这次决定的读数。
    private static void SearchedAnswersAgainstTheSearchReadouts(DeckList deck)
    {
        var search = new MctsPolicy(new OnnxEvaluator(TinyEvaluator()), 7 * 7919 + 1, int.Parse(SearchSimulations)) { WaveSize = int.Parse(SearchWave) };
        var probe = new SearchProbe(search);
        var stream = new MemoryStream();
        var recorder = new RecordingPolicy(1, probe, new SampleWriter(stream, "proof-search"),
            // 照 SeatPolicies.Label 的搜索分支：换牌的答案是它留下的那一个 ChooseTask，普通决定不在这里答。
            (game, player, legal) => player.Choice?.ChoiceType == ChoiceType.MULLIGAN ? (legal[search.LastChosen], 0) : (null, 0),
            null, null, null, null,
            visits: (game, player, legal) => search.LastVisitCounts,
            means: (game, player, legal) => search.LastMeanValues);
        GameResult result = Runner.Play(new GameSpec(deck, deck, 9, 1), recorder, new GreedyPolicy(2), check: true);
        recorder.Dispose();
        Check(result.Finished && recorder.Skipped == 0, $"the probed game finished ({result.Error ?? "-"}) with nothing skipped ({recorder.Skipped})");
        SampleSet set;
        using (var read = new MemoryStream(stream.ToArray())) set = SampleSet.Read(read);
        Check(set.Games.Count == 1 && set.Games[0].Decisions.Count == probe.Readouts.Count,
            $"one decision written per search readout ({set.Games.Sum(game => game.Decisions.Count)} against {probe.Readouts.Count})");
        int plain = 0;
        for (int d = 0; d < set.Games[0].Decisions.Count; d++)
        {
            SampleDecision decision = set.Games[0].Decisions[d];
            (bool mulligan, int[] visits, float[] priors, float[] means, int root, int chosen, int legal, int kept, float value) = probe.Readouts[d];
            Check(decision.Value.Equals(value), $"step {d}: the decision carries the search's root value ({decision.Value} against {value})");
            if (mulligan)
            {
                Check(kept == decision.Hand && decision.Label == (1 << decision.Hand) - 1 && decision.Visits == null && visits.All(visit => visit == 0)
                        && decision.Means == null,
                    $"step {d}: the mulligan kept {kept} of {decision.Hand}, answered by the keep mask {decision.Label};"
                    + " the search visited nothing and carries no means");
                continue;
            }
            plain++;
            Check(decision.Label == -2 && decision.Visits.SequenceEqual(visits) && decision.Visits.Length == legal && decision.Actions == legal,
                $"step {d}: the answer is the search's visit counts in the legal order ({decision.Visits.Length} of {legal} legal actions)");
            Check(decision.Means != null && SameMeans(decision.Means, means),
                $"step {d}: the per-action means read back equal to the search's LastMeanValues bit for bit ({decision.Means?.Length ?? -1} of {legal})");
            Check(visits.Sum() == root, $"step {d}: the visit counts add up to the root's visits ({visits.Sum()} against {root})");
            if (Search.Gumbel)
            {
                // Gumbel 根目标：终选是候选集上 argmax σ(logit+g+c_visit·completedQ)，logit/g 不在日志读数里，
                // 复算不了——这里只钉它指在合法清单上；「访问最多者、并列按先验」的复算合同属于回退路径（下面那段）。
                // SOLOSTONE_PICK_TEMP 开（缺省 0＝argmax）时终选换成访问分布的采样，复算合同同样只钉缺省关的路径。
                Check(chosen < legal, $"step {d}: the gumbel pick names a legal action ({chosen} of {legal})");
                continue;
            }
            // 并列裁决的合同（SOLOSTONE_GUMBEL=0 回退路径的 Search.ChosenIndex）：访问最多者中先验高者优先，再同取清单靠前的——
            // 动作多过模拟数时所有访问并列在 1，旧「取第一个最大」的断言会错怪先验裁决。
            int best = -1, bestVisits = 0;
            float bestPrior = -1f;
            for (int i = 0; i < visits.Length; i++)
            {
                if (visits[i] <= 0) continue;
                if (visits[i] > bestVisits || (visits[i] == bestVisits && priors[i] > bestPrior))
                {
                    bestVisits = visits[i];
                    bestPrior = priors[i];
                    best = i;
                }
            }
            Check(chosen < 0 || best == chosen,
                $"step {d}: the chosen index is the most-visited candidate, ties by prior ({best} against {chosen})");
        }
        // fixture 的先验是动作的种类码，搜索座位没几步就挑种类码最高的（认输），这一局短；逐决定的断言才是要钉的。
        Check(plain >= 5, $"the probed seat wrote {plain} plain decisions");
    }

    // 搜索探针：包着 MctsPolicy，每次它做完决定记下读数（是否换牌、访问数、先验、逐动作均值、根访问数、选中的下标、合法动作数、换牌留下的张数、根价值）。
    private sealed class SearchProbe : IValuePolicy
    {
        private readonly MctsPolicy _search;
        public readonly List<(bool Mulligan, int[] Visits, float[] Priors, float[] Means, int Root, int Chosen, int Legal, int Kept, float Value)> Readouts = new();
        public SearchProbe(MctsPolicy search) { _search = search; }
        public string Name => "probe " + _search.Name;
        public float LastValue => _search.LastValue;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            PlayerTask task = _search.Choose(game, player, legal);
            Readouts.Add((player.Choice?.ChoiceType == ChoiceType.MULLIGAN, _search.LastVisitCounts.ToArray(), _search.LastPriors.ToArray(),
                _search.LastMeanValues.ToArray(), _search.LastRootVisits, _search.LastChosen, legal.Count,
                task is ChooseTask pick ? pick.Choices.Count : 0, _search.LastValue));
            return task;
        }
    }

    // float 的逐位相等（NaN == NaN 那一路）：均值段读回来的数要和搜索自己的读数逐位一致。
    private static bool SameMeans(float[] a, float[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
            if (BitConverter.SingleToInt32Bits(a[i]) != BitConverter.SingleToInt32Bits(b[i])) return false;
        return true;
    }

    // 样本文件尾（Samples.cs 的 Finish）：最后一局之后 int -1，然后 7 个 int（没打完、抛了、局数、决定数、
    // 往后模拟、其中崩了、其中没打完）加两个 long（打局毫秒、往后模拟毫秒）；哨兵之后正好 44 个字节。
    private static (int Unfinished, int Crashed, int Games, int Decisions, int Rollouts, int RolloutCrashed,
        int RolloutUnfinished, long GameMs, long LabelMs) SampleTrailer(byte[] bytes)
    {
        int at = bytes.Length - 44;
        int ReadInt()
        {
            int value = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at, 4));
            at += 4;
            return value;
        }
        int unfinished = ReadInt(), crashed = ReadInt(), games = ReadInt(), decisions = ReadInt();
        int rollouts = ReadInt(), rolloutCrashed = ReadInt(), rolloutUnfinished = ReadInt();
        long gameMs = BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(at, 8));
        at += 8;
        long labelMs = BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(at, 8));
        return (unfinished, crashed, games, decisions, rollouts, rolloutCrashed, rolloutUnfinished, gameMs, labelMs);
    }

    // 记下每次决定拿到的合法清单有多长（给动作行数 = min(合法动作数, 512) 那条对账用），其余照转内层策略。
    private sealed class Probe : IValuePolicy
    {
        private readonly IPolicy _inner;
        private readonly List<int> _legalCounts;
        public Probe(IPolicy inner, List<int> legalCounts) { _inner = inner; _legalCounts = legalCounts; }
        public string Name => _inner.Name;
        public float LastValue => _inner is IValuePolicy valued ? valued.LastValue : float.NaN;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            _legalCounts.Add(legal.Count);
            return _inner.Choose(game, player, legal);
        }
    }

    // 数一个策略做决定的次数，按局分开；每开一局先在 perGame 末尾放一个 0。
    // 顺手把每个决定当时编出的观察存住：样本读回的状态行、动作块和我的画像都要和它逐格对上。
    private sealed class Counting : IPolicy
    {
        private readonly IPolicy _inner;
        private readonly List<int> _perGame;
        public readonly List<Observation> Observations = new();
        public Counting(IPolicy inner, List<int> perGame) { _inner = inner; _perGame = perGame; }
        public string Name => "counting " + _inner.Name;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            Observations.Add(Observation.Build(game, player, legal));
            _perGame[_perGame.Count - 1]++;
            return _inner.Choose(game, player, legal);
        }
    }

    // 搜索自博弈的答案写法：访问次数（答案 -2 + 决定尾巴上的一串数）写出来读回来一样，状态行、动作张量和这局的
    // 我的画像三样跟着走；一局的原型对（我的、对方的）也在这里顺带钉上不对称的一对。visits 为 null 的重载直接拒绝。
    private static void VisitsAnswerRoundtrip()
    {
        Game game = LeagueCardsProof.NewGame(true, "GVG_076");
        Observation observation = Observation.Build(game, game.Player1, Runner.Legal(game));
        var stream = new MemoryStream();
        using (var writer = new SampleWriter(stream, "visits"))
        {
            writer.Decision(0, 1, game.Turn, observation, new[] { 3 }, PlainPhase, 0.5f);
            writer.End(true, 1, game.Turn, 1, new int[SampleWriter.Stats], Archetypes.IndexOf("Boarlock"), Archetypes.IndexOf("XL Seedlock"));
        }
        stream.Position = 0;
        SampleSet set = SampleSet.Read(stream);
        Check(set.Games.Count == 1 && set.Games[0].MineArch == Archetypes.IndexOf("Boarlock")
            && set.Games[0].TheirArch == Archetypes.IndexOf("XL Seedlock"), "the visit-count file carries the game's archetype pair");
        Check(set.Games[0].MineProfile.SequenceEqual(observation.MineProfile),
            "the visit-count file's game block carries the observation's deck profile");
        SampleDecision decision = set.Games[0].Decisions.Single();
        Check(decision.Label == -2 && decision.Visits.SequenceEqual(new[] { 3 }) && decision.Phase == PlainPhase && Math.Abs(decision.Value - 0.5f) < 1e-6,
            "the visit-count answer reads back as -2 plus the counts, in order, with phase and value");
        Check(decision.Card.SequenceEqual(observation.Card) && decision.Card2.SequenceEqual(observation.Card2)
            && decision.Deck.SequenceEqual(observation.Deck) && decision.Num.SequenceEqual(observation.Num),
            "the observation's state rows read back unchanged through the visit-count path");
        Check(decision.Actions == observation.ActionCount && decision.ActionCard.SequenceEqual(observation.ActionCard)
            && decision.ActionCard2.SequenceEqual(observation.ActionCard2) && decision.ActionNum.SequenceEqual(observation.ActionNum),
            "the observation's action tensor reads back unchanged through the visit-count path");
        using (var writer = new SampleWriter(new MemoryStream(), "visits"))
            Check(Throws<ArgumentNullException>(() => writer.Decision(0, 1, 1, observation, (int[])null, 0, 0f)),
                "a visit-count answer is never null");

        // 逐动作均值（写侧 SOLOSTONE_RECORD_Q 的可选尾巴）：访问段扩成 访问数、哨兵 -1、每个动作一个均值（个数
        // 2×动作数 + 1），读回来访问数裁回原长、均值逐位（含 NaN）一致；没给均值的同一决定逐字节照旧——门关的既有字节不变。
        var plain = new MemoryStream();
        var withMeans = new MemoryStream();
        float[] means = { float.NaN };
        using (var writer = new SampleWriter(plain, "visits"))
        {
            writer.Decision(0, 1, game.Turn, observation, new[] { 3 }, PlainPhase, 0.5f);
            writer.End(true, 1, game.Turn, 1, new int[SampleWriter.Stats], Archetypes.IndexOf("Boarlock"), Archetypes.IndexOf("XL Seedlock"));
        }
        using (var writer = new SampleWriter(withMeans, "visits"))
        {
            writer.Decision(0, 1, game.Turn, observation, new[] { 3 }, PlainPhase, 0.5f, null, means);
            writer.End(true, 1, game.Turn, 1, new int[SampleWriter.Stats], Archetypes.IndexOf("Boarlock"), Archetypes.IndexOf("XL Seedlock"));
        }
        byte[] plainBytes = plain.ToArray(), meanBytes = withMeans.ToArray();
        Check(plainBytes.SequenceEqual(stream.ToArray()), "the same decision without means writes the old bytes exactly");
        Check(meanBytes.Length == plainBytes.Length + 4 * (1 + 1),
            "the mean tail adds exactly the sentinel and one float per action (4 x (1 + 1) bytes)");
        using (var read = new MemoryStream(meanBytes)) set = SampleSet.Read(read);
        SampleDecision meanDecision = set.Games[0].Decisions.Single();
        Check(meanDecision.Label == -2 && meanDecision.Visits.SequenceEqual(new[] { 3 })
                && meanDecision.Means != null && meanDecision.Means.Length == 1,
            "the mean tail reads back with the visit counts cut back to the action count and the means split out");
        bool bitEqual = meanDecision.Means.Length == means.Length;
        for (int i = 0; bitEqual && i < means.Length; i++)
            bitEqual = BitConverter.SingleToInt32Bits(meanDecision.Means[i]) == BitConverter.SingleToInt32Bits(means[i]);
        Check(bitEqual, "the per-action means read back bit for bit, NaN included");
        // 认段靠个数与哨兵，不是信任：哨兵槽不是 -1 的段读侧拒绝。
        meanBytes[^(48 + 4 * 1 + 4)] = 0;   // 哨兵槽：文件尾是哨兵 -1 加 44 字节，均值 1 个、哨兵 1 个在它之前
        Check(Throws<InvalidDataException>(() => { using var broken = new MemoryStream(meanBytes); SampleSet.Read(broken); }),
            "a mean tail whose sentinel is not -1 is refused");

        // 质量块（格式 5）：带旗标和出口分账的决定写出来读回来逐项一样，文件大小不动（块在固定的 84 字节头里）；
        // 守恒在写侧核：分账不齐的块是接线错了，写不出去。
        var quality = new DecisionQuality(DecisionQualityFlags.RefusedLeaf | DecisionQualityFlags.UniformPrior,
            16, 12, 4, 0, 0, 0, 0, 1, true, 3);
        var withQuality = new MemoryStream();
        using (var writer = new SampleWriter(withQuality, "visits"))
        {
            writer.Decision(0, 1, game.Turn, observation, new[] { 3 }, PlainPhase, 0.5f, null, null, quality);
            writer.End(true, 1, game.Turn, 1, new int[SampleWriter.Stats], Archetypes.IndexOf("Boarlock"), Archetypes.IndexOf("XL Seedlock"));
        }
        using (var read = new MemoryStream(withQuality.ToArray())) set = SampleSet.Read(read);
        SampleDecision qualityDecision = set.Games[0].Decisions.Single();
        Check(qualityDecision.Flags == quality.Flags && qualityDecision.Attempts == 16 && qualityDecision.Completed == 12
                && qualityDecision.Refused == 4 && qualityDecision.Voided == 0 && qualityDecision.Fault == 0 && qualityDecision.Dead == 0
                && qualityDecision.Unindexed == 3 && qualityDecision.Visits.SequenceEqual(new[] { 3 }),
            $"the quality block reads back flag for flag and count for count (flags {qualityDecision.Flags},"
            + $" {qualityDecision.Attempts}/{qualityDecision.Completed}/{qualityDecision.Refused}/{qualityDecision.Unindexed})");
        Check(withQuality.Length == plainBytes.Length && SampleWriter.HeadBytes == 84,
            $"the quality block rides inside the fixed head: the file size does not move ({withQuality.Length} against {plainBytes.Length})");
        using (var writer = new SampleWriter(new MemoryStream(), "visits"))
            Check(Throws<InvalidOperationException>(() => writer.Decision(0, 1, game.Turn, observation, new[] { 3 }, PlainPhase, 0.5f,
                    null, null, quality with { Completed = 13 })),
                "a quality block that does not add up is refused by the writer");
    }

    // 旧格式不再读：LSAMPLE1、LSAMPLE2、LSAMPLE3 开头的流在词表之前就被拒；LSAMPLE4（没有质量块的上一版）单独报重新采样。
    private static void OldMagicIsRefused()
    {
        foreach (string old in new[] { "LSAMPLE1", "LSAMPLE2", "LSAMPLE3" })
        {
            var stream = new MemoryStream();
            stream.Write(System.Text.Encoding.ASCII.GetBytes(old));
            stream.Write(new byte[16], 0, 16);
            stream.Position = 0;
            Check(Throws<InvalidDataException>(() => SampleSet.Read(stream)),
                $"an old-format file ({old}) is refused before anything is read from it");
        }
        var four = new MemoryStream();
        four.Write(System.Text.Encoding.ASCII.GetBytes("LSAMPLE4"));
        four.Write(new byte[16], 0, 16);
        four.Position = 0;
        bool refused = false;
        try { SampleSet.Read(four); }
        catch (InvalidDataException error)
        {
            refused = true;
            Check(error.Message.Contains("resample", StringComparison.Ordinal) && error.Message.Contains("LSAMPLE4", StringComparison.Ordinal),
                $"the format-4 refusal names the format and the resample remedy ({error.Message})");
        }
        Check(refused, "a format-4 file is refused");
    }

    private static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); return false; }
        catch (T) { return true; }
        catch (Exception error) { throw new InvalidOperationException("the wrong exception came out: " + error.GetType().Name); }
    }

    // 并行采样（Program 的 --parallel N）：--parallel 3 打同样的 6 局，产出与串行逐字节一致——对局日志一局一个文件
    // 逐字节相同（两轮的复跑命令相同），样本文件合并成串行的布局（头、局块次序和下标逐字节相同；文件尾最后 16 个
    // 字节是打局/往后模拟两个墙钟毫秒，跑一次变一样，串行重跑也不一样，跳过；其余计数逐个对上），分片文件
    // （-p<worker>-）合并后删掉，样本文件数照旧两个；每局读回来种子、先手、赢家照串行。
    private static void ParallelRunMatchesSerial()
    {
        string root = Path.Combine(Path.GetTempPath(), "league-samples-parallel-" + Guid.NewGuid().ToString("N"));
        string samples = Path.Combine(root, "samples"), logs = Path.Combine(root, "logs");
        try
        {
            // 两轮共用同一对 --samples-dir/--log-dir：日志头和样本头带着这两轮共用的目录路径，逐字节比就要同一份路径。
            // 串行轮打完把产出挪进 serial/，同名位置让给并行轮。
            string[] arguments =
            {
                "--deck", "953d43b55ac7", "--opponent", "067cbecd0b99", "--games", "6", "--seed", "70001",
                "--policy", "mcts", "--opponent-policy", "mcts", "--model", TinyEvaluator(), "--model2", TinyEvaluator(),
                "--mcts-simulations", SearchSimulations, "--mcts-wave", SearchWave,
                "--samples-dir", samples, "--log-dir", logs,
            };
            RunSimulator(arguments, 1);
            string serial = Path.Combine(root, "serial");
            Directory.CreateDirectory(serial);
            Directory.Move(samples, Path.Combine(serial, "samples"));
            Directory.Move(logs, Path.Combine(serial, "logs"));
            RunSimulator(arguments, 3);
            for (int seat = 1; seat <= 2; seat++)
            {
                byte[] first = File.ReadAllBytes(Path.Combine(serial, "samples", $"games-70001-seat{seat}.ls5"));
                byte[] second = File.ReadAllBytes(Path.Combine(samples, $"games-70001-seat{seat}.ls5"));
                Check(first.Length == second.Length,
                    $"seat {seat}: the merged parallel sample file is as long as the serial one ({first.Length} bytes)");
                Check(first.AsSpan(0, first.Length - 16).SequenceEqual(second.AsSpan(0, second.Length - 16)),
                    $"seat {seat}: the merged parallel sample file equals the serial one byte for byte (the trailer's two"
                    + " wall-clock fields aside — they differ between two serial runs too)");
                (var a, var b) = (SampleTrailer(first), SampleTrailer(second));
                Check(a.Unfinished == b.Unfinished && a.Crashed == b.Crashed && a.Games == b.Games && a.Decisions == b.Decisions
                        && a.Rollouts == b.Rollouts && a.RolloutCrashed == b.RolloutCrashed && a.RolloutUnfinished == b.RolloutUnfinished,
                    $"seat {seat}: the trailer's counts are equal (games {a.Games}, decisions {a.Decisions},"
                    + $" unfinished {a.Unfinished}, crashed {a.Crashed})");
                Check(a.Games == 6 && a.Decisions > 0 && a.Crashed == 0,
                    $"seat {seat}: the merged file holds the run's 6 games ({a.Games}) with decisions ({a.Decisions}) and no crash");
                Check(!Directory.EnumerateFiles(samples, "*-p*-seat*.ls5").Any(),
                    $"seat {seat}: no worker part file survived the merge");
            }
            Check(Directory.GetFiles(samples, "*.ls5").Length == 2, "the merged run leaves exactly the two sample files");
            string[] serialLogs = Directory.GetFiles(Path.Combine(serial, "logs")).Select(Path.GetFileName)
                .OrderBy(name => name, StringComparer.Ordinal).ToArray();
            string[] parallelLogs = Directory.GetFiles(logs).Select(Path.GetFileName)
                .OrderBy(name => name, StringComparer.Ordinal).ToArray();
            Check(serialLogs.SequenceEqual(parallelLogs) && serialLogs.Length == 6,
                $"six game logs in both runs ({parallelLogs.Length} in the parallel one)");
            foreach (string name in serialLogs)
                Check(File.ReadAllLines(Path.Combine(serial, "logs", name)).SequenceEqual(File.ReadAllLines(Path.Combine(logs, name))),
                    "the game log " + name + " is byte-identical across the serial and the parallel run");
            for (int seat = 1; seat <= 2; seat++)
            {
                SampleSet serialSet, parallelSet;
                using (var stream = File.OpenRead(Path.Combine(serial, "samples", $"games-70001-seat{seat}.ls5"))) serialSet = SampleSet.Read(stream);
                using (var stream = File.OpenRead(Path.Combine(samples, $"games-70001-seat{seat}.ls5"))) parallelSet = SampleSet.Read(stream);
                Check(parallelSet.Games.Count == 6, $"seat {seat}: six game blocks were merged ({parallelSet.Games.Count})");
                for (int g = 0; g < 6; g++)
                {
                    SampleGame mine = parallelSet.Games[g], theirs = serialSet.Games[g];
                    Check(mine.Index == g && mine.Seed == 70001 + g && mine.First == theirs.First && mine.Winner == theirs.Winner
                            && mine.Finished == theirs.Finished && mine.Decisions.Count == theirs.Decisions.Count,
                        $"seat {seat}, game {g}: the merged block is the serial game (seed {mine.Seed}, first {mine.First},"
                        + $" winner {mine.Winner}, {mine.Decisions.Count} decisions)");
                }
            }
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    // 起一个模拟器进程打这一轮（parallel 为 1 走串行路，3 走 --parallel 3）；退出码不是 0 就带着输出报。
    private static void RunSimulator(string[] arguments, int parallel)
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add("run");
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add("Release");
        start.ArgumentList.Add("--no-build");
        start.ArgumentList.Add("--project");
        start.ArgumentList.Add(Path.Combine(root, "sim", "league", "LeagueSim.csproj"));
        start.ArgumentList.Add("--");
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        if (parallel > 1)
        {
            start.ArgumentList.Add("--parallel");
            start.ArgumentList.Add(parallel.ToString());
        }
        using Process process = Process.Start(start);
        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Check(process.ExitCode == 0, $"the simulator run (--parallel {parallel}) finished its games (exit {process.ExitCode})\n" + output);
    }
}
