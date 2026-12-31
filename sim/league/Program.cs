using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using LeagueSim;
using SabberStoneCore.Model;

// 命令行：用一副或两副牌表自动打若干局，打印统计。只是本地工具，不起任何服务。
//   dotnet run -c Release --project sim/league/LeagueSim.csproj -- [--games N] [--format standard|wild] [--seed S] [--deck ID] [--opponent ID]
//       [--policy greedy|random] [--opponent-policy ...] [--check] [--verbose] [--log-dir DIR] [--list] [--describe]
//       [--record-dir DIR] [--replay FILE ...] [--replay-dir DIR] [--replay-report FILE] [--replay-continue] [--cards FILE]
//       [--first 1|2] [--matrix ID,ID,... --vs ID --shard I/N --out FILE --trace-dir DIR --trace-games N]
//       [--as-deck ID --as-policy NAME] [--labeler NAME] [--samples-dir DIR [--sample-seats 1|2|deck|both]] [--model FILE] [--temperature T]
//       [--parallel N]
//       [--deck @原型名] [--opponent @原型名] [--rollouts K --rollout-policy NAME [--rollout-every N] [--rollout-steps CAP]]
//       [--advise-record FILE [--seat 1|2] --model FILE [--out FILE]]
//       [--model2 FILE] [--dump-model FILE --dump-decisions N] [--dump-vocab FILE]
//       [--samples-from-replay DIR --samples-out DIR]
// --deck / --opponent 点了 "@原型名"（如 @Boarlock）：每局每个座位从这个原型的版本牌表里按局数占比各抽一副，种子定。
// --rollouts：每个抽中的决定往后模拟 K 局（克隆当前局面，两边用 --rollout-policy 打到结束或 --rollout-steps），记终结 / 威胁 /
//     都不是 / 崩了 / 没打完五格进样本（sim/league/RolloutLabels.cs）；只标轮到这个座位出牌的普通决定，每 --rollout-every 个抽 1 个。
//     往后模拟的策略只能是线策略（贪心、随机、网络都不参与）；汇总行报标注耗时和打局耗时的比，并给出守住「不超过打局耗时」的 --rollout-every。
// 策略的名字：greedy、random、line-boarlock（野猪术的线策略，当老师）、neural（要 --model）、mcts（要 --model，可选 --mcts-simulations、--mcts-wave N）。
// --mcts-wave：mcts 一波攒多少个叶子交一次评估（默认 32；1 = 逐叶）。--profile-search：汇总行多打一行三处 CPU 热路径剖面读数
// （keys / steps / legal+encode 毫秒），默认关。--world-audit：mcts 每个抽世界的尝试多一行账（三个区按来源分的槽数、公开扣减、
// 候选淘汰原因、逐槽的卡牌 ID），有 --log-dir 写进决定块、没有就打控制台；汇总行多一行 world sampling 的槽账和无解计数。默认关。
// GPU 要两个环境变量：SOLOSTONE_GPU=1（容器拿得到显卡）、
// SOLOSTONE_ORT_DEVICE=cuda（评估器挂 CUDA）；汇总行分段 clone / world / tree / encode / eval / memory 和「ms per decision」就是计时对照的读数。
// --as-deck 配 --as-policy：拿着这副牌表的座位用这种策略，另一个座位照 --policy / --opponent-policy（矩阵里一副牌表两个座位都会坐到）。
// --advise-record：军师模式（tracker M5 的批量版）。重演一份回放记录（负责人打过的那局），在 --seat 座位的每个决定上
//     问 --model：换牌按换牌头（手牌每行的「留」分）、普通决定按策略头给前三个候选（置信度是合法动作上的 softmax），
//     价值头的胜率估计随块给出。建议写进 --out（不给就打到标准输出）：原始形态是卡牌 ID 和分数，中文名由
//     tools/league/advise.py 渲染。重演只走记录走过的那局，建议从不执行；模型拒答和编不了的决定各有一行，不静默。
// --parallel N（默认 1 = 串行，行为不变）：N 个 worker 并行打这轮的局。每局的一切由局种子定（引擎的随机数、策略的
//     种子、@ 原型抽的牌表、先手），worker 只是认领局号，所以并行不改任何一局的字节：同一份 --seed 重打，样本和对局
//     日志与串行逐字节一致（只有样本文件尾的打局/往后模拟两个墙钟毫秒是这次运行自己的，串行重跑它们也不一样）。
//     样本文件每个 worker 先各写一份（games-<种子>-p<worker>-seat<N>.ls5，头里的 tag 照串行写），全部打完照串行的布局
//     合并成 games-<种子>-seat<N>.ls5（SampleWriter.Merge）再删分片；对局日志和回放记录一局一个文件，worker 之间天然
//     不冲突。GPU 评估会话进程级共享（OnnxEvaluator.Session），worker 并发进同一个会话、模型只装载一次；mcts 的树和
//     编码是各 worker 自己的 CPU 活，worker 数就是并行度。汇总行合并各 worker 的计数照串行打；进度行在整轮墙上计，
//     逐局行（--verbose）照完成次序打。只管普通对局（--matrix 自己有 --shard，--parallel 配它会报错）。
// --samples-dir：把要记的座位（--sample-seats，默认两个都记）的每个决定写成样本文件，格式见 sim/league/Samples.cs；
// --combo-budget N 配 --log-dir：每次普通选牌最多额外试 N 个动作，记录单个抽样世界里的获胜候选。
// --log-dir / --trace-dir：一局一个全日志（头带牌表、种子、先手、策略和复跑命令；mcts 座位每个决定一块——各候选的
// 访问数、平均价值、树选的下标、根价值、耗时；一行一个动作和做完后的可见状态；结果尾行），见 sim/league/GameLog.cs。
// --log-dir 是普通对局每局都写（game-<种子>-first<先手>.log）；--trace-dir 是矩阵的（键1-键2-种子-先手.log，
// 前几局和没打完的照 --trace-games 的门）。同一份种子重打，日志逐字节相同（proof game-log）。
// --labeler：网络自己打的时候请一个策略在旁边标答案（老师只判、不出手）；配 mcts 且不记样本时，量老师判票的一致率。
// --first 第一局谁先手（之后逐局轮流）；单独重打某一局时用。--matrix 见下面 Matrix 上的说明。
// --record-dir 一边打一边把每局写成回放记录（不洗牌开局，随机数才跟重演的一局同流）；
// --replay / --replay-dir 把记录在引擎里重演一遍，每步之前比可见状态，全部对上退出码才是 0；
// --replay-continue 对不上不停：一处记一行，照记录把引擎的可见状态校正过来接着比，一份记录报得出每一步自己的差异（见下面 Replay 上的说明）；
// --replay-report 把这次重演的结果写成 JSON（一局一条），给本机的记录库用（tools/league/replay_store.py index）；
// --cards 读一份卡牌 ID 的清单（空白分开，# 开头的不算），在引擎自己的进程里逐张回答：每行
//     卡牌 ID、制表符、implemented / no-behaviour / missing、职业、费用、类型。
// 军师模式（--advise-record）先岔出去：它的旗子 CommandLine 不认识（Advise 自己解析，需要的表自己装载）。
if (Advise.Requested(args)) return Advise.Run(args);
// 战术题库（--bank）同一条岔口：运行器自己解析旗子（Bank.Run）。
if (Bank.Requested(args)) return Bank.Run(args);
var options = CommandLine.Parse(args);
if (options.ProfileSearch)
{
    Search.Profile = true;
    Search.ResetProfile();
}
Search.WorldAudit = options.WorldAudit;
LeagueInvariants.Check = options.Check;
string meta = DeckList.FindFile("data/league/wild-meta-2026-12.json");
// 原型表：候选卡组行（Observation）和样本文件的原型词表都要用。一个职业的原型多于 3 个在这里就报错，不进对局。
Archetypes.Load(meta);

if (options.Cards != null)
{
    foreach (string id in ReadCardIds(options.Cards))
    {
        Card card = ReplayCapture.CardOf(id);
        Console.WriteLine(card == null ? $"{id}\tmissing"
            : $"{id}\t{(card.Implemented ? "implemented" : "no-behaviour")}\t{card.Class}\t{card.Cost}\t{card.Type}");
    }
    return 0;
}

if (options.List)
{
    foreach (var deck in DeckList.AllFromMetaFile(meta))
        Console.WriteLine($"{deck.Id}\t{deck.Key}\t{deck.Archetype} / {deck.Name}");
    return 0;
}

// --dump-vocab <前缀>：把模型的词表导成两个每行一个的文件（卡牌 ID 按字符序、原型名按统计文件次序），
// 给 tools/league/train/fixture.py 的 --card-vocab/--arch-vocab 生成 tiny-evaluator.onnx 用——
// 词表必须和引擎 CardIndex.Ids / Archetypes.Table 逐字一致，从引擎导是唯一不会错位的来源。
// （tiny-policy.onnx 是没有 outputs/route_classes 元数据的旧 fixture，树里留着给 game-log proof 钉旧装载路径，不再重生成。）
if (options.DumpVocab != null)
{
    Archetypes.Load(meta);
    string vocabDir = Path.GetDirectoryName(Path.GetFullPath(options.DumpVocab));
    Directory.CreateDirectory(vocabDir!);
    File.WriteAllLines(options.DumpVocab + "-cards.txt", CardIndex.Ids);
    File.WriteAllLines(options.DumpVocab + "-archs.txt", Archetypes.Table.Select(entry => entry.Name));
    Console.WriteLine($"vocab: {CardIndex.Count} cards, {Archetypes.Table.Count} archetypes -> {options.DumpVocab}-cards.txt, {options.DumpVocab}-archs.txt");
    return 0;
}

if (options.DumpModel != null)
    return DumpModel(options, meta);

if (options.Matrix.Count != 0)
    return Matrix(options, meta);

if (options.RecordDir == null && (options.Replays.Count != 0 || options.ReplayDir != null))
    return Replay(options);

if (options.SamplesFromReplay != null)
    return SamplesFromReplay(options);

// 「@原型名」：每局每个座位从这个原型的版本牌表里按局数占比各抽一副（种子定，两个座位各抽各的）；--describe 用整轮的种子解一次。
bool versions = options.Deck.StartsWith('@') || options.Opponent.StartsWith('@');
var deck1 = versions ? DeckList.Resolve(meta, options.Deck, options.Seed, 1) : DeckList.FromMetaFile(meta, options.Deck);
var deck2 = versions
    ? DeckList.Resolve(meta, options.Opponent, options.Seed, 2)
    : options.Opponent == options.Deck ? deck1 : DeckList.FromMetaFile(meta, options.Opponent);
if (options.Describe)
{
    Console.WriteLine(Describe(deck1));
    if (!ReferenceEquals(deck1, deck2)) Console.WriteLine(Describe(deck2));
    return 0;
}

// --parallel N（N > 1）：worker 认领局号并行打这轮的局；默认 1 走下面这条串行路，行为一字节不变。
if (options.Parallel > 1) return ParallelRun(options, meta, deck1, deck2);

using SeatPolicies seats = SeatPolicies.Open(options, "games-" + options.Seed);

var results = new List<GameResult>();
var clock = Stopwatch.StartNew();
for (int game = 1; game <= options.Games; game++)
{
    int seed = options.Seed + game - 1;
    results.Add(PlayOne(options, seats, meta, game, seed, deck1, deck2));
    // 进度行：每 10 局一条（长跑的时候不用等汇总就知道快慢、作废和故障；逐局的明细在 --verbose）。
    if (game % 10 == 0 && game < options.Games)
        Console.WriteLine($"progress: game {game}/{options.Games}, {clock.Elapsed.TotalMilliseconds / game:F0} ms per game so far,"
            + $" finished {results.Count(r => r.Finished)}, mcts seats {seats.MctsSeats.Count}"
            + (seats.MctsSeats.Count == 0 ? "" :
                $", mcts void {seats.MctsSeats.Sum(m => m.VoidSimulations)} (install {seats.MctsSeats.Sum(m => m.InstallFailures)}"
                + $" / clone {seats.MctsSeats.Sum(m => m.CloneFailures)} / eval {seats.MctsSeats.Sum(m => m.EvalFailures)}"
                + $" / act {seats.MctsSeats.Sum(m => m.ActRejects)} / root {seats.MctsSeats.Sum(m => m.RootEvalFailedSlots)})"
                + $", internal faults {seats.MctsSeats.Sum(m => m.InternalFaults)}, residual kept {seats.MctsSeats.Sum(m => m.ResidualKept)}"
                + $", keep short {seats.MctsSeats.Sum(m => m.KeepShort)}, unsolvable worlds {seats.MctsSeats.Sum(m => m.WorldUnsolvable)}")
            + (options.Rollouts > 0 ? $", labelled {seats.Labelled}" : ""));
}
clock.Stop();

if (options.RecordDir != null)
{
    Console.WriteLine($"records: {results.Count} games written to {options.RecordDir}; finished {results.Count(r => r.Finished)},"
        + $" seeds {options.Seed}..{options.Seed + results.Count - 1}, first player alternates, decks unshuffled"
        + $" (time {clock.Elapsed.TotalSeconds:F1} s)");
    Console.WriteLine(BlankSummary(results.Sum(r => r.BlankPlays), results.SelectMany(r => r.BlankCards)));
    seats.Finish(results.Count(r => r.Crashed), clock.ElapsedMilliseconds);
    return results.All(r => r.Finished) ? 0 : 1;
}

int finishedCount = PrintRunSummary(options, results, seats.Description, seats.MctsSeats, seats.Agreement,
    seats.LabelMs, seats.Labelled, seats.LabelsVoid, seats.Summary(), clock.ElapsedMilliseconds, deck1, deck2);
// 文件尾（终局痕迹、往后模拟的读数）：汇总打完再落，任何一条 return 之前都过这里；Dispose 没见人调过就按 0 补一次。
seats.Finish(results.Count(r => r.Crashed), clock.ElapsedMilliseconds);
return finishedCount == results.Count ? 0 : 1;

// 一局的完整流程（串行循环和并行 worker 共用）：按局抽牌表（@原型，种子定）、先手逐局轮流、开对局日志、建两个座位的
// 策略、打完；记录模式把记录写成一局一个 json。逐局行（--verbose）和对局日志的落盘都在这里；控制台行经 RunOutput
// 整行进出（串行单线程无竞争，并行不穿插）。
static GameResult PlayOne(CommandLine options, SeatPolicies seats, string meta, int game, int seed, DeckList deck1, DeckList deck2)
{
    bool versions = options.Deck.StartsWith('@') || options.Opponent.StartsWith('@');
    if (versions)
    {
        // 按原型抽：这一局两个座位各抽各的版本牌表（同一种子抽到同一副）。
        deck1 = DeckList.Resolve(meta, options.Deck, seed, 1);
        deck2 = DeckList.Resolve(meta, options.Opponent, seed, 2);
    }
    // 先手轮流来，内战才公平。
    var spec = new GameSpec(deck1, deck2, seed, game % 2 == 1 ? options.First : LeagueInvariants.Other(options.First)) { Format = options.Format };
    if (options.RecordDir != null) spec = spec with { Shuffled = false };
    // 对局日志：建策略之前把这一局的日志指给座位（Seat 把每个决定包进去），打完落盘（记录模式的记录就是机器日志，不重复写）。
    GameLog log = options.RecordDir == null && options.LogDir != null
        ? GameLog.Open(options.LogDir, $"game-{seed}-first{spec.FirstPlayer}.log", spec, seats.Description, options.Check,
            Rerun(options, deck1, deck2, seed, spec.FirstPlayer))
        : null;
    seats.Log = log;
    // 对手的真实主牌表按座位递进去：mcts 座位每次模拟抽一个对手的世界装进副本（换牌不抽，第 3 步的确定行为不变）。
    IPolicy policy1 = seats.Seat(1, deck1, deck2, seed), policy2 = seats.Seat(2, deck2, deck1, seed);
    GameResult result;
    if (options.RecordDir != null)
    {
        result = RecordedGame.Play(spec, policy1, policy2, out var record, check: options.Check);
        seats.CompleteGame(result);
        Directory.CreateDirectory(options.RecordDir);
        string path = Path.Combine(options.RecordDir, $"game-{game:0000}.json");
        File.WriteAllText(path, ReplayJson.Write(record));
        RunOutput.Line($"game {game} seed {seed} first {spec.FirstPlayer}: winner {result.Winner}, {record.Steps.Count} steps -> {path}"
            + (result.Finished ? "" : "  (NOT FINISHED: " + result.Error + ")"));
    }
    else
    {
        result = Runner.Play(spec, policy1, policy2, check: options.Check,
            traced: log == null ? null : (g, task, step, done) => log.Action(step, g.Turn, done, g));
        seats.CompleteGame(result);
        if (options.Verbose)
            RunOutput.Line($"game {game} seed {seed} first {spec.FirstPlayer}: {(result.Finished ? "finished" : "STALLED")}"
                + $" turns {result.Turns} actions {result.Actions} winner {result.Winner} health {result.Hero1Health}/{result.Hero2Health}"
                + (result.Error == null ? "" : "  (" + result.Error + ")"));
        if (log != null)
        {
            log.Result(result);
            log.Save();
        }
    }
    return result;
}

// --parallel N（N > 1）的整轮：N 个 worker（各自一份 SeatPolicies、各写自己的样本分片）从队列认领局号，全部打完合并
// 结果和分片，汇总照串行打。局的一切由局种子定，并行不改任何一局的字节。
static int ParallelRun(CommandLine options, string meta, DeckList deck1, DeckList deck2)
{
    var state = new ParallelRunState(options.Games);
    var workers = new Task<WorkerRun>[options.Parallel];
    var clock = Stopwatch.StartNew();
    for (int worker = 0; worker < workers.Length; worker++)
    {
        int number = worker;
        // LongRunning：worker 是整轮的 CPU 主力，不占线程池的调度（池的注入节奏会叫它们空等）。
        workers[worker] = Task.Factory.StartNew(() => PlayWorkerGames(options, meta, deck1, deck2, number, state),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }
    try
    {
        Task.WaitAll(workers);
    }
    catch (AggregateException error)
    {
        // 串行在第一局抛的那里就炸；并行让在跑的打完，把第一个异常照原样炸出去（退出码、栈都一样）。
        throw error.InnerExceptions[0];
    }
    clock.Stop();
    var results = workers.SelectMany(task => task.Result.Results).OrderBy(pair => pair.Game)
        .Select(pair => pair.Result).ToList();
    if (results.Count != options.Games)
        throw new InvalidOperationException($"the parallel workers played {results.Count} of {options.Games} games");

    if (options.RecordDir != null)
    {
        RunOutput.Line($"records: {results.Count} games written to {options.RecordDir}; finished {results.Count(r => r.Finished)},"
            + $" seeds {options.Seed}..{options.Seed + results.Count - 1}, first player alternates, decks unshuffled"
            + $" (time {clock.Elapsed.TotalSeconds:F1} s)");
        Console.WriteLine(BlankSummary(results.Sum(r => r.BlankPlays), results.SelectMany(r => r.BlankCards)));
        if (options.SamplesDir != null) MergeSamples(options, workers, results, clock.ElapsedMilliseconds);
        return results.All(r => r.Finished) ? 0 : 1;
    }

    // 汇总的 seats 一侧读数全是各 worker 的合并值（mcts 座位、判票、往后模拟的标签）。
    long judged = 0, agree = 0;
    foreach (var task in workers)
    {
        judged += task.Result.Seats.Agreement.Judged;
        agree += task.Result.Seats.Agreement.Agree;
    }
    long rollouts = 0, crashed = 0, unfinished = 0;
    string firstCrash = null;
    foreach (var task in workers)
    {
        (long labelRollouts, long labelCrashed, long labelUnfinished, string labelCrash) = task.Result.Seats.Summary();
        rollouts += labelRollouts;
        crashed += labelCrashed;
        unfinished += labelUnfinished;
        firstCrash ??= labelCrash;
    }
    int finished = PrintRunSummary(options, results, workers[0].Result.Seats.Description,
        workers.SelectMany(task => task.Result.Seats.MctsSeats).ToList(), (judged, agree),
        workers.Sum(task => task.Result.Seats.LabelMs),
        workers.Sum(task => task.Result.Seats.Labelled), workers.Sum(task => task.Result.Seats.LabelsVoid),
        (rollouts, crashed, unfinished, firstCrash), clock.ElapsedMilliseconds, deck1, deck2);
    if (options.SamplesDir != null) MergeSamples(options, workers, results, clock.ElapsedMilliseconds);
    return finished == results.Count ? 0 : 1;
}

// 并行 worker 的循环：认领局号、打完、记进度；自己的 SeatPolicies 自己收尾（分片文件的文件尾在这里落）。
// 一个 worker 抛了异常：置上旗子（不再派新局），把异常往外抛，join 的地方照串行炸出去。
static WorkerRun PlayWorkerGames(CommandLine options, string meta, DeckList deck1, DeckList deck2,
    int worker, ParallelRunState state)
{
    string tag = "games-" + options.Seed;
    using SeatPolicies seats = SeatPolicies.Open(options, tag, tag + "-p" + worker);
    var results = new List<(int Game, GameResult Result)>();
    var clock = Stopwatch.StartNew();
    try
    {
        while (Volatile.Read(ref state.Failure) == null && state.Queue.TryDequeue(out int game))
        {
            int seed = options.Seed + game - 1;
            GameResult result = PlayOne(options, seats, meta, game, seed, deck1, deck2);
            results.Add((game, result));
            if (result.Finished) Interlocked.Increment(ref state.Finished);
            int done = Interlocked.Increment(ref state.Completed);
            // 进度行：每 10 局一条，整轮墙上的读数。各 worker 的 mcts 计数在跑动中，跨线程求和会撕裂，汇总行里合并后照打。
            if (done % 10 == 0 && done < options.Games)
                RunOutput.Line($"progress: {done}/{options.Games} games done, {clock.Elapsed.TotalMilliseconds / done:F0} ms per game so far (wall),"
                    + $" finished {Volatile.Read(ref state.Finished)}");
        }
    }
    catch (Exception error)
    {
        Interlocked.CompareExchange(ref state.Failure, error, null);
        throw;
    }
    clock.Stop();
    seats.Finish(results.Count(pair => pair.Result.Crashed), clock.ElapsedMilliseconds);
    return new WorkerRun { Seats = seats, Results = results };
}

// 样本分片的合并收尾：每个座位把各 worker 的分片合成串行布局的一份 games-<种子>-seat<N>.ls5，然后删全部分片。
static void MergeSamples(CommandLine options, Task<WorkerRun>[] workers, List<GameResult> results, long wallMs)
{
    string tag = "games-" + options.Seed;
    long labelTotal = workers.Sum(task => task.Result.Seats.LabelMs);
    for (int seat = 1; seat <= 2; seat++)
    {
        var parts = new List<(string Path, RecordingPolicy Recorder)>();
        for (int worker = 0; worker < workers.Length; worker++)
            parts.Add((Path.Combine(options.SamplesDir, $"{tag}-p{worker}-seat{seat}.ls5"), workers[worker].Result.Seats.Recorder(seat)));
        // 合并文件的头用 seatpolicies 自己拼的整条说明（轮次 tag 加配置），和串行的文件头逐字节一致。
        SampleWriter.Merge(Path.Combine(options.SamplesDir, $"{tag}-seat{seat}.ls5"), workers[0].Result.Seats.SampleTag, parts,
            options.Seed, options.Games,
            new SampleRunSummary
            {
                GamesCrashed = results.Count(r => r.Crashed),
                GameMs = Math.Max(0, wallMs - labelTotal),   // 打局的墙钟毫秒扣掉往后模拟花的（串行的文件尾同一条公式）
                LabelMs = parts.Sum(part => part.Recorder.LabelMs),
            });
    }
    for (int worker = 0; worker < workers.Length; worker++)
        for (int seat = 1; seat <= 2; seat++)
            File.Delete(Path.Combine(options.SamplesDir, $"{tag}-p{worker}-seat{seat}.ls5"));
}

// 汇总行（串行和并行共用，一条不差）：decks/policies/finished/turns/time/blank、mcts 和 1,000 局预估、往后模拟的读数、
// 崩了/停摆、判票和没打完的明细。seats 一侧的读数（描述、mcts 座位、判票、标签）由调用方给——并行是各 worker 的合并值，
// 串行是 seats 自己的。返回打完的局数（退出码：全部打完才是 0）。
static int PrintRunSummary(CommandLine options, List<GameResult> results, string description,
    IReadOnlyList<MctsPolicy> mctsSeats, (long Judged, long Agree) agreement, long labelMsTotal, int labelled, int labelsVoid,
    (long Rollouts, long Crashed, long Unfinished, string FirstCrash) labels, double totalMs, DeckList deck1, DeckList deck2)
{
    // 按原型抽的一侧报原型名和抽法；单副照旧报名字和 deck_id（按原型抽时 deck1/deck2 是最后一局抽到的那副，不报它们）。
    static string DeckLabel(DeckList deck, string name) => name.StartsWith('@')
        ? $"versions of {name[1..]} drawn by games ({name})"
        : $"{deck.Name} ({deck.Id})";
    var finished = results.Where(r => r.Finished).ToList();
    Console.WriteLine($"decks: {DeckLabel(deck1, options.Deck)} vs {DeckLabel(deck2, options.Opponent)}");
    Console.WriteLine($"policies: {description}; games {results.Count}, seeds {options.Seed}..{options.Seed + results.Count - 1}, first player alternates");
    Console.WriteLine($"finished {finished.Count} of {results.Count}; player 1 won {finished.Count(r => r.Winner == 1)}, player 2 won {finished.Count(r => r.Winner == 2)},"
        + $" tied {finished.Count(r => r.Tied)}");
    if (finished.Count != 0)
    {
        int[] turns = finished.Select(r => r.Turns).OrderBy(t => t).ToArray();
        Console.WriteLine($"turns: average {turns.Average():F1}, median {turns[turns.Length / 2]}, least {turns[0]}, most {turns[^1]};"
            + $" actions per game on average {finished.Average(r => r.Actions):F0}");
    }
    Console.WriteLine($"time {totalMs / 1000.0:F1} s, {(results.Count == 0 ? 0 : totalMs / results.Count):F0} ms per game"
        + (options.Check ? ", invariants checked after every action" : ""));
    Console.WriteLine(BlankSummary(results.Sum(r => r.BlankPlays), results.SelectMany(r => r.BlankCards)));
    if (mctsSeats.Count != 0)
    {
        MctsSummary(mctsSeats, Console.Out);
        // 每 1,000 局的墙钟预估：整轮的每局耗时 × 1,000（不是 mcts 自己的耗时）；一局没打就不预估。
        if (results.Count != 0)
            Console.WriteLine($"at this rate 1,000 games ≈ {totalMs / results.Count * 1000 / 60000:F1} min"
                + $" (based on {results.Count} games, {results.Count - finished.Count} unfinished)");
    }
    if (options.Rollouts > 0)
    {
        double labelMs = labelMsTotal;   // 标注的毫秒由调用方合计（Summary 的四元组只带往后模拟的局数和两条故障读数）
        double gameMs = Math.Max(1, totalMs - labelMs);
        long completed = labels.Rollouts - labels.Crashed - labels.Unfinished;
        Console.WriteLine($"rollout labels: {options.RolloutPolicy}, K {options.Rollouts}, one decision in {options.RolloutEvery}, step cap {options.RolloutSteps};"
            + $" {labelled} decisions labelled, {labelsVoid} void; rollouts {labels.Rollouts} (completed {completed}, crashed {labels.Crashed}, unfinished {labels.Unfinished});"
            + $" labels {labelMs / 1000.0:F1} s, games {gameMs / 1000.0:F1} s ({labelMs / gameMs:F2}x);"
            + $" at this rate --rollout-every {Math.Max(1, (int)Math.Ceiling(options.RolloutEvery * labelMs / gameMs))} keeps labels at 1.0x the games");
        if (labels.FirstCrash != null) Console.WriteLine("rollout crash (first): " + labels.FirstCrash);
    }
    Console.WriteLine($"sampling: {results.Count(r => r.Crashed)} game(s) threw, {results.Count(r => !r.Finished && !r.Crashed)} stalled");
    if (agreement.Judged != 0)
        Console.WriteLine($"teacher agreement: {options.Labeler} picked the same action in {agreement.Agree} of {agreement.Judged}"
            + $" searchable decisions ({100.0 * agreement.Agree / agreement.Judged:F1}%)");
    foreach (var stalled in results.Where(r => !r.Finished).Take(5))
        Console.WriteLine("NOT FINISHED: " + stalled.Error);
    return finished.Count;
}

// --dump-model：网络策略（--model）打 --games 局，把一号位前 --dump-decisions 个决定的输入（编好的行）和模型的输出
// （动作行的分数、胜率、win_now、lose_soon、换牌的分、belief、route——模型元数据 outputs 里有的才写，对拍按名字读、
// 缺的跳过）一行一个 JSON 写进这个文件，给 tools/league/train/train.py parity 对拍：同一批局面，C# 这边的
// ONNX Runtime 算的要和 torch 算的一样。
static int DumpModel(CommandLine options, string meta)
{
    var deck1 = DeckList.FromMetaFile(meta, options.Deck);
    var deck2 = options.Opponent == options.Deck ? deck1 : DeckList.FromMetaFile(meta, options.Opponent);
    var neural = new NeuralPolicy(options.Model, options.Seed * 7919 + 1);
    IReadOnlyList<string> outputs = neural.Evaluator.Outputs;   // 模型真正导出的输出：dump 只带这些（对拍缺的跳过）
    var lines = new List<string>();
    int taken = 0;
    neural.OnOutput = (observation, result) =>
    {
        if (taken++ >= options.DumpDecisions) return;
        // logits 与动作一一对应（评估器只给 ActionCount 个）：对拍只取动作段，不再有状态行（171）的偏移。
        int count = observation.ActionCount;
        var record = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["Card"] = observation.Card, ["Card2"] = observation.Card2, ["Deck"] = observation.Deck,
            ["Num"] = observation.Num, ["Hand"] = observation.Hand, ["Mine"] = observation.Mine, ["Theirs"] = observation.Theirs,
            ["Counts"] = observation.Counts,
            ["ActionCard"] = observation.ActionCard, ["ActionCard2"] = observation.ActionCard2, ["ActionNum"] = observation.ActionNum,
            ["DeckProfiles"] = neural.LastDeckNum, ["DeckValid"] = neural.LastDeckValid,
        };
        if (result.Logits != null)
        {
            var logits = new float[count];
            Array.Copy(result.Logits, logits, Math.Min(count, result.Logits.Length));
            record["logits"] = logits;
        }
        if (outputs.Contains(OnnxEvaluator.OutputValue)) record["value"] = result.Value;
        if (outputs.Contains(OnnxEvaluator.OutputWinNow)) record["win_now"] = result.WinNow;
        if (outputs.Contains(OnnxEvaluator.OutputLoseSoon)) record["lose_soon"] = result.LoseSoon;
        if (result.Keep != null) record["keep"] = result.Keep;
        if (result.Belief != null) record["belief"] = result.Belief;
        if (result.Horizon != null) record["horizon"] = result.Horizon;
        if (result.Route != null) record["route"] = result.Route;
        lines.Add(JsonSerializer.Serialize(record));
    };
    for (int game = 1; game <= options.Games; game++)
    {
        int seed = options.Seed + game - 1;
        Runner.Play(new GameSpec(deck1, deck2, seed, game % 2 == 1 ? options.First : LeagueInvariants.Other(options.First)) { Format = options.Format }, neural,
            Policies.Create(options.OpponentPolicy ?? options.Policy, seed * 7919 + 2, options.Settings), check: options.Check);
    }
    File.WriteAllLines(options.DumpModel, lines);
    Console.WriteLine($"dumped {lines.Count} decisions of {neural.Decisions} ({neural.Fallbacks} fell back to the first legal action) to {options.DumpModel}");
    return 0;
}

// --matrix：点名的牌表两两各打 --games 局，一局一行写进 --out（制表符分开），用来看这些牌表现在能不能好好打完。
// 同一对里两边不换座（先点名的那副永远是一号位），先手逐局轮流，种子逐局加一。策略每一局重新建，种子取自这一局的种子，
// 所以其中任何一局都能单独重打：--deck <前一副> --opponent <后一副> --seed <那一局的种子> --games 1 --first <那一局的先手>。
// --vs 只打含这副牌表的对阵；--shard i/n 只打第 i 份（从 0 数），几个进程分同一份清单。没打完的一局也是一行，原因在最后一栏。
// 点名牌表用 deck_id，或者用牌表代码的键（--list 的第二栏）：环境统计文件里有牌表没有 deck_id。
// --trace-dir 给对局留日志（一行一个动作：第几步、第几回合、谁做了什么、做完之后双方看得见的状态），用来核对模拟得对不对。
// 每对牌表的前 --trace-games 局（默认 3）和每一局没打完的都写，文件名是「两个键-种子-先手.log」，写在 tsv 的最后一栏。
static int Matrix(CommandLine options, string meta)
{
    if (options.Parallel > 1)
        throw new ArgumentException("--parallel is for the plain run of games (--games N); the matrix already shards itself with --shard i/n");
    string[] names = options.Matrix.SelectMany(list => list.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)).Distinct().ToArray();
    var all = DeckList.AllFromMetaFile(meta);
    var decks = new List<DeckList>();
    foreach (string name in names)
    {
        DeckList deck = all.FirstOrDefault(candidate => candidate.Id == name || candidate.Key == name);
        if (deck == null) { Console.Error.WriteLine("the meta file has no deck " + name); return 2; }
        decks.Add(deck);
    }
    DeckList anchor = null;
    if (options.Vs != null)
    {
        anchor = decks.FirstOrDefault(deck => deck.Id == options.Vs || deck.Key == options.Vs);
        if (anchor == null) { Console.Error.WriteLine("--vs names a deck that is not in --matrix"); return 2; }
    }
    int shardIndex = 0, shardOf = 1;
    if (options.Shard != null)
    {
        string[] parts = options.Shard.Split('/');
        if (parts.Length != 2 || !int.TryParse(parts[0], out shardIndex) || !int.TryParse(parts[1], out shardOf)
            || shardOf < 1 || shardIndex < 0 || shardIndex >= shardOf)
        {
            Console.Error.WriteLine("--shard is i/n with 0 <= i < n");
            return 2;
        }
    }
    using SeatPolicies seats = SeatPolicies.Open(options, $"shard{shardIndex}of{shardOf}-{options.Seed}");
    var pairs = new List<(DeckList A, DeckList B)>();
    for (int i = 0; i < decks.Count; i++)
        for (int j = i; j < decks.Count; j++)
            if (anchor == null || decks[i] == anchor || decks[j] == anchor) pairs.Add((decks[i], decks[j]));

    bool toStdout = options.Out == null || options.Out == "-";
    var rows = toStdout ? Console.Out : new StreamWriter(options.Out);
    TextWriter summary = toStdout ? Console.Error : Console.Out;
    rows.WriteLine("key1\tkey2\tdeck1\tdeck2\tarchetype1\tarchetype2\tseed\tfirst\twinner\ttied\tfinished\tturns\tactions\thealth1\thealth2\terror\ttrace");
    var perPair = new Dictionary<string, int[]>();
    var unfinished = new Dictionary<string, int>();
    var blankCards = new SortedSet<string>(StringComparer.Ordinal);
    int blankPlays = 0;
    int played = 0, finishedGames = 0, mine = 0;
    var clock = Stopwatch.StartNew();
    for (int p = 0; p < pairs.Count; p++)
    {
        if (p % shardOf != shardIndex) continue;
        var (a, b) = pairs[p];
        mine++;
        for (int game = 1; game <= options.Games; game++)
        {
            int seed = options.Seed + game - 1;
            int first = game % 2 == 1 ? 1 : 2;
            // 对局日志（含 mcts 座位的决定块）沿用 trace 的门：每对的前 --trace-games 局和没打完的写文件，
            // 其余的局照打、不落盘。要哪一局的日志，照头里的复跑命令单重打那一局就行。
            var spec = new GameSpec(a, b, seed, first) { Format = options.Format };
            GameLog log = options.TraceDir == null ? null
                : GameLog.Open(options.TraceDir, $"{a.Key}-{b.Key}-{seed}-{first}.log", spec, seats.Description, options.Check,
                    Rerun(options, a, b, seed, first));
            seats.Log = log;
            GameResult result = Runner.Play(spec, seats.Seat(1, a, b, seed), seats.Seat(2, b, a, seed), check: options.Check,
                traced: log == null ? null : (g, task, step, done) => log.Action(step, g.Turn, done, g));
            string trace = "";
            if (log != null && (game <= options.TraceGames || !result.Finished))
            {
                log.Result(result);
                log.Save();
                trace = Path.GetFileName(log.FilePath);
            }
            played++;
            string key = a.Key + " vs " + b.Key;
            int[] counts = perPair.TryGetValue(key, out int[] found) ? found : perPair[key] = new int[7];
            // 局数、打完、一号位赢、二号位赢、平、回合合计、动作合计
            counts[0]++;
            if (result.Finished) { finishedGames++; counts[1]++; }
            if (result.Finished && result.Winner == 1) counts[2]++;
            if (result.Finished && result.Winner == 2) counts[3]++;
            if (result.Tied) counts[4]++;
            counts[5] += result.Turns;
            counts[6] += result.Actions;
            blankCards.UnionWith(result.BlankCards);
            blankPlays += result.BlankPlays;
            if (!result.Finished)
            {
                string kind = Kind(result.Error);
                unfinished[kind] = unfinished.GetValueOrDefault(kind) + 1;
            }
            rows.WriteLine(string.Join('\t', a.Key, b.Key, a.Id, b.Id, a.Archetype, b.Archetype, seed, first, result.Winner, result.Tied ? 1 : 0,
                result.Finished ? 1 : 0, result.Turns, result.Actions, result.Hero1Health, result.Hero2Health,
                (result.Error ?? "").Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' '), trace));
        }
    }
    clock.Stop();
    rows.Flush();
    if (!toStdout) rows.Dispose();
    summary.WriteLine($"matrix: {decks.Count} decks, {pairs.Count} pairs ({mine} in this shard), {options.Games} games per pair,"
        + $" seeds {options.Seed}..{options.Seed + options.Games - 1}; {seats.Description}");
    foreach (var deck in decks)
        summary.WriteLine($"  deck {deck.Key} {deck.Id} {deck.Archetype} / {deck.Name}");
    summary.WriteLine($"games {played}, finished {finishedGames}, not finished {played - finishedGames}; time {clock.Elapsed.TotalSeconds:F1} s,"
        + $" {(played == 0 ? 0 : clock.Elapsed.TotalMilliseconds / played):F1} ms per game{(options.Check ? ", invariants checked after every action" : "")}");
    if (NeuralPolicy.Summary() != "") summary.WriteLine("  " + NeuralPolicy.Summary());
    if (seats.MctsSeats.Count != 0) MctsSummary(seats.MctsSeats, summary);
    foreach (var pair in perPair.OrderBy(pair => pair.Key, StringComparer.Ordinal))
    {
        int[] c = pair.Value;
        // 对阵多的时候只列有没打完的对阵，全列太长。
        if (perPair.Count > 100 && c[1] == c[0]) continue;
        summary.WriteLine($"  {pair.Key}: {c[0]} games, finished {c[1]}, seat 1 won {c[2]}, seat 2 won {c[3]}, tied {c[4]},"
            + $" turns avg {(c[0] == 0 ? 0 : (double)c[5] / c[0]):F1}, actions avg {(c[0] == 0 ? 0 : (double)c[6] / c[0]):F0}");
    }
    foreach (var group in unfinished.OrderByDescending(group => group.Value).Take(60))
        summary.WriteLine($"NOT FINISHED x{group.Value}: {group.Key}");
    summary.WriteLine(BlankSummary(blankPlays, blankCards));
    return played != 0 && finishedGames == played ? 0 : 1;
}

// 没打完的原因归成一类：取第一行、去掉括号里的回合和动作，数字换成 #，同一类的问题数在一起。
static string Kind(string error)
{
    string first = (error ?? "").Split('\n')[0];
    int at = first.IndexOf(" (turn", StringComparison.Ordinal);
    if (at > 0) first = first[..at];
    return System.Text.RegularExpressions.Regex.Replace(first, @"\d+", "#");
}

// run 汇总里点名白板：白板照常结算（数值进场、文字不发生），这一行让「环境里混进了没实现的卡」在对局跑完后自己浮出来。
// 一张白板都没有也要打印：零是 reassurance，说明这一轮的牌表全有行为。
static string BlankSummary(int blankPlays, IEnumerable<string> blankIds)
{
    var cards = new SortedSet<string>(blankIds, StringComparer.Ordinal);
    return $"blank plays {blankPlays} on {cards.Count} cards without behaviour"
        + (cards.Count == 0 ? "" : ": " + string.Join(" ", cards));
}

static string Describe(DeckList deck)
{
    var builder = new StringBuilder();
    builder.AppendLine($"{deck.Name} ({deck.Id}): hero {deck.Hero.Id} {deck.Hero.Class}, {deck.Cards.Count} cards");
    foreach (var group in deck.Cards.GroupBy(card => card.Id).OrderByDescending(group => group.First().Cost).ThenBy(group => group.Key))
        builder.AppendLine($"  {group.Count()} x {group.Key}  cost {group.First().Cost}{(group.First().Implemented ? "" : "  (NO BEHAVIOUR)")}");
    return builder.ToString();
}

// 复跑命令：日志头里带着它，照着跑一遍得到逐字节相同的日志（确定性由 proof game-log 钉住）。两个座位的策略写全，
// 配了 --as-deck 时再补上 as 两个旗子；模型、温度、mcts 的模拟数也带上——重跑要的是同一局，不是差不多的一局。
static string Rerun(CommandLine options, DeckList deck1, DeckList deck2, int seed, int first)
{
    bool Mine(DeckList deck) => options.AsDeck != null && (deck.Id == options.AsDeck || deck.Key == options.AsDeck);
    var bits = new List<string> {
        (options.Format.HasValue ? "--format " + (options.Format == SabberStoneCore.Enums.FormatType.FT_STANDARD ? "standard " : "wild ") : "") + "--deck " + deck1.Id, "--opponent " + deck2.Id, "--seed " + seed, "--games 1", "--first " + first,
        "--policy " + (Mine(deck1) ? options.AsPolicy : options.Policy),
        "--opponent-policy " + (Mine(deck2) ? options.AsPolicy : options.OpponentPolicy ?? options.Policy),
    };
    if (options.AsDeck != null) bits.Add($"--as-deck {options.AsDeck} --as-policy {options.AsPolicy}");
    if (options.MctsSimulations > 0) bits.Add("--mcts-simulations " + options.MctsSimulations);
    if (options.MctsWave > 0) bits.Add("--mcts-wave " + options.MctsWave);
    if (options.Model != null) bits.Add("--model " + options.Model);
    if (options.Model2 != null) bits.Add("--model2 " + options.Model2);
    if (options.Temperature != 0) bits.Add("--temperature " + options.Temperature.ToString(System.Globalization.CultureInfo.InvariantCulture));
    if (options.Check) bits.Add("--check");
    return "dotnet run -c Release --project sim/league/LeagueSim.csproj -- " + string.Join(" ", bits);
}

// 重演：一份份记录进引擎，每步之前比状态；一步对不上就停那份记录（后面的步没有意义了）。
// --replay-continue：对不上不停。一处记一行（报告里写着之前那一步是什么动作、差在哪），然后照记录把引擎的可见
// 状态整个校正过来，下一步从记录里的状态出发：后面再对不上就是那一步自己的事，所以一份记录报得出每一步自己的差异，
// 按卡归并就是引擎做错的卡的清单。已知缺口：校正之后武器没保住、重排的手牌丢了费用附魔，这两类行是
// 重放器自己的。退出码：全部记录全部步骤都对上才是 0。合法动作清单（E5）的出入单独报告，不算对不上。
// 重放记录 → 样本文件（ReplaySamples）：一份记录或一个目录。记录在 private/ 下，这条要挂载模式跑。
static int SamplesFromReplay(CommandLine options)
{
    var files = new List<string>();
    if (File.Exists(options.SamplesFromReplay)) files.Add(options.SamplesFromReplay);
    else if (Directory.Exists(options.SamplesFromReplay))
        files.AddRange(Directory.EnumerateFiles(options.SamplesFromReplay, "*.json").OrderBy(path => path, StringComparer.Ordinal));
    if (files.Count == 0)
    {
        Console.WriteLine("no record file or directory: " + options.SamplesFromReplay);
        return 1;
    }
    string outDir = options.SamplesOut ?? "private/samples-owner";
    int failures = 0;
    foreach (string file in files)
    {
        try
        {
            ReplayRecord record = ReplayJson.Read(File.ReadAllText(file));
            ReplaySamples.Result result = ReplaySamples.Convert(record, outDir);
            Console.WriteLine($"{Path.GetFileName(file)}: {result.Decisions[0]} + {result.Decisions[1]} decisions"
                + (result.Skipped != 0 ? $", {result.Skipped} not sampled" : "")
                + string.Join("", result.Notes.Select(note => "; " + note))
                + $" -> {Path.GetFileName(result.Files[0])}, {Path.GetFileName(result.Files[1])}");
        }
        catch (Exception error) when (error is InvalidDataException or JsonException or IOException or InvalidOperationException)
        {
            Console.WriteLine($"{Path.GetFileName(file)}: cannot convert ({error.Message})");
            failures++;
        }
    }
    return failures == 0 ? 0 : 1;
}

static int Replay(CommandLine options)
{
    var files = new List<string>(options.Replays);
    if (options.ReplayDir != null)
        files.AddRange(Directory.EnumerateFiles(options.ReplayDir, "*.json").OrderBy(path => path, StringComparer.Ordinal));
    if (files.Count == 0)
    {
        Console.WriteLine("no records to replay");
        return 1;
    }
    int failures = 0;
    var results = new List<(string File, ReplayReport Report, string Error)>();
    foreach (string file in files)
    {
        ReplayRecord record;
        try
        {
            record = ReplayJson.Read(File.ReadAllText(file));
        }
        catch (Exception error) when (error is InvalidDataException or JsonException or IOException)
        {
            Console.WriteLine($"{Path.GetFileName(file)}: unreadable record ({error.Message})");
            failures++;
            results.Add((Path.GetFileName(file), null, "unreadable record (" + error.Message + ")"));
            continue;
        }
        ReplayReport report;
        try
        {
            report = ReplayPlayer.Replay(record, options.Verbose, options.ReplayContinue);
        }
        catch (Exception error)
        {
            Console.WriteLine($"{Path.GetFileName(file)}: replay threw {error.GetType().Name}: {error.Message}");
            if (Environment.GetEnvironmentVariable("REPLAY_STACK") != null)
                Console.WriteLine(error.StackTrace);
            failures++;
            results.Add((Path.GetFileName(file), null, "replay threw " + error.GetType().Name + ": " + error.Message));
            continue;
        }
        results.Add((Path.GetFileName(file), report, null));
        foreach (string note in report.Notes) Console.WriteLine("  note: " + note);
        foreach (string finding in report.LegalFindings) Console.WriteLine(finding);
        foreach (string retry in report.Retries) Console.WriteLine(retry);
        if (report.FullyMatched)
        {
            Console.WriteLine($"{Path.GetFileName(file)}: {report}");
        }
        else
        {
            int shown = options.Verbose ? report.Mismatches.Count : Math.Min(3, report.Mismatches.Count);
            for (int i = 0; i < shown; i++) Console.WriteLine("  ~ " + report.Mismatches[i]);
            if (report.Mismatches.Count > shown)
                Console.WriteLine($"  ~ ... {report.Mismatches.Count - shown} more in the report file");
            foreach (string detail in report.Details) Console.WriteLine("  " + detail);
            Console.WriteLine($"{Path.GetFileName(file)}: {report}");
            failures++;
        }
    }
    if (options.ReplayReport != null) WriteReplayReport(options.ReplayReport, results);
    return failures == 0 ? 0 : 1;
}

// 重演的结果写成 JSON：一局一条，读不了的、重演时抛了的也各有一条（error 一栏）。步数从 0 数（-1 是没有对不上的）。
static void WriteReplayReport(string path, List<(string File, ReplayReport Report, string Error)> results)
{
    var records = results.Select(entry => new
    {
        file = entry.File, error = entry.Error,
        stage = entry.Report?.Stage, stepsCompared = entry.Report?.StepsCompared, stepsMatched = entry.Report?.StepsMatched,
        fullyMatched = entry.Report?.FullyMatched, firstMismatchStep = entry.Report?.FirstMismatchStep,
        firstMismatchTurn = entry.Report?.FirstMismatchTurn, winnerLine = entry.Report?.WinnerLine,
        details = entry.Report?.Details, notes = entry.Report?.Notes, legalFindings = entry.Report?.LegalFindings,
        retries = entry.Report?.Retries, missingCards = entry.Report?.MissingCards, blankCards = entry.Report?.BlankCards,
        recordedSteps = entry.Report?.RecordedSteps, firstPassActions = entry.Report?.FirstPassActions,
        retriedSteps = entry.Report?.RetriedSteps, resyncedSteps = entry.Report?.ResyncedSteps,
        inferredSideboards = entry.Report?.InferredSideboards,
        inferredRewindSteps = entry.Report?.InferredRewindSteps,
        inferredMagneticSteps = entry.Report?.InferredMagneticSteps,
        inferredPotionSteps = entry.Report?.InferredPotionSteps,
        skippedSteps = entry.Report?.SkippedSteps, deferredSteps = entry.Report?.DeferredSteps, boundTargetSteps = entry.Report?.BoundTargetSteps,
        openingFailure = entry.Report?.OpeningFailure,
        mismatches = entry.Report?.Mismatches, stepsClean = entry.Report?.StepsClean, continued = entry.Report?.Continued,
    });
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
    File.WriteAllText(path, JsonSerializer.Serialize(new
    {
        format = "solostone-replay-report/1", generated = DateTime.Now.ToString("s"), records,
    }));
}

// --cards 的清单：空白分开，# 开头的行不看，重复的只问一次（保持清单里的次序）。
static IEnumerable<string> ReadCardIds(string path) => File.ReadLines(path)
    .SelectMany(line => line.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries))
    .Where(id => id.Length != 0 && !id.StartsWith('#')).Distinct();

// mcts 的汇总（--policy mcts 的普通对局和 --matrix 共用；--parallel 的调用方把各 worker 的 mcts 座位合并成一份）：
// 决定数、回退、根访问、每决定的毫秒、互不重叠的五段耗时、世界和作废的读数、故障种类。写到 writer：普通对局是
// Console.Out，矩阵是它自己的汇总流（--out 的 tsv 不能混标准输出）。
static void MctsSummary(IReadOnlyList<MctsPolicy> mctsSeats, TextWriter writer)
{
    long dec = mctsSeats.Sum(m => m.Decisions), fb = mctsSeats.Sum(m => m.Fallbacks),
         overflow = mctsSeats.Sum(m => m.OverflowDecisions),
         built = mctsSeats.Sum(m => m.SearchBuilt), visits = mctsSeats.Sum(m => m.SumRootVisits),
         attempts = mctsSeats.Sum(m => m.SumAttempts),
         ms = mctsSeats.Sum(m => m.TotalMs),
         cloneMs = mctsSeats.Sum(m => m.CloneMs), treeMs = mctsSeats.Sum(m => m.TreeMs),
         evalMs = mctsSeats.Sum(m => m.EvalMs), worldMs = mctsSeats.Sum(m => m.WorldMs),
         encodeMs = mctsSeats.Sum(m => m.EncodeMs),
         voided = mctsSeats.Sum(m => m.VoidSimulations),
         refused = mctsSeats.Sum(m => m.RefusedLeaves),
         dead = mctsSeats.Sum(m => m.DeadEnds), truncated = mctsSeats.Sum(m => m.Truncated),
         illegal = mctsSeats.Sum(m => m.IllegalValues);
    int worlds = mctsSeats.Sum(m => m.WorldsSampled), reuse = mctsSeats.Sum(m => m.ReuseCandidates),
        redrawn = mctsSeats.Sum(m => m.ProvenanceRedrawn),
        residual = mctsSeats.Sum(m => m.ResidualKept), shortSlots = mctsSeats.Sum(m => m.KeepShort),
        installFails = mctsSeats.Sum(m => m.InstallFailures),
        cloneFails = mctsSeats.Sum(m => m.CloneFailures), evalFails = mctsSeats.Sum(m => m.EvalFailures),
        actRejects = mctsSeats.Sum(m => m.ActRejects), rootFails = mctsSeats.Sum(m => m.RootEvalFailedSlots);
    // 搜索内部故障按种类汇总（键 = 哪一步 + 异常类型 + 最顶一帧）：系统性的故障在这里一眼看出是哪一步。
    var faultKinds = new Dictionary<string, int>(StringComparer.Ordinal);
    foreach (MctsPolicy m in mctsSeats)
        foreach (KeyValuePair<string, int> fault in m.FaultKinds)
            faultKinds[fault.Key] = faultKinds.TryGetValue(fault.Key, out int seen) ? seen + fault.Value : fault.Value;
    long internalFaults = faultKinds.Values.Sum();
    double Rate(long part) => dec == 0 ? 0 : 100.0 * part / dec;
    writer.WriteLine($"mcts: {dec} searchable decisions, {fb} fell back to the first legal action ({Rate(fb):F1}%),"
        + $" the tree picked in {built} ({Rate(built):F1}%), attempts {attempts}, root visits {visits} overall"
        + $" ({(dec == 0 ? 0 : (double)visits / dec):F1} of {mctsSeats[0].Simulations} per decision),"
        + $" {ms} ms total ({(dec == 0 ? 0 : (double)ms / dec):F1} ms per decision)"
        + $"; segments clone {cloneMs} / world {worldMs} / tree {treeMs} / encode {encodeMs} / eval {evalMs} ms (disjoint)"
        + $"; tree reuse candidates {reuse} ({Rate(reuse):F1}%)"
        + $"; worlds {worlds} sampled, provenance redrawn {redrawn}, residual kept {residual},"
        + $" keep short {shortSlots}, install failures {installFails}"
        + $"; void simulations {voided} (clone {cloneFails} / eval {evalFails} / install {installFails} / act {actRejects} / root {rootFails})"
        + $"; refused leaves {refused} (dead ends {dead} / truncated {truncated} / illegal values {illegal}); wave size {mctsSeats[0].WaveSize}; overflow decisions {overflow}"
        + $"; internal faults {internalFaults} in {faultKinds.Count} kinds");
    long requested = mctsSeats.Sum(m => m.InferenceRows.Requested);
    long inferred = mctsSeats.Sum(m => m.InferenceRows.Inferred);
    writer.WriteLine($"inference rows: requested {requested}, inferred {inferred}, reused {requested - inferred}");
    writer.WriteLine($"search depth: {visits} completed, {mctsSeats.Sum(m => m.DepthSteps)} steps, max {mctsSeats.Max(m => m.MaxDepthSteps)},"
        + $" turn+1 {mctsSeats.Sum(m => m.OpponentTurnSamples)}, turn+2 {mctsSeats.Sum(m => m.NextOwnTurnSamples)},"
        + $" turn+4 {mctsSeats.Sum(m => m.SecondOwnTurnSamples)}");
    // 抽世界的账：槽按来源分的累计（每个可搜索决定记一次，同一次搜索的每次尝试分类相同）、无解的尝试和回退的决定、别种的抽世界异常。
    writer.WriteLine($"world sampling: slots known {mctsSeats.Sum(m => m.WorldKnownSlots)} / provenance {mctsSeats.Sum(m => m.WorldProvenanceSlots)}"
        + $" / residual {mctsSeats.Sum(m => m.WorldResidualSlots)} / dealt {mctsSeats.Sum(m => m.WorldDealSlots)}"
        + $"; unsolvable attempts {mctsSeats.Sum(m => m.WorldUnsolvable)} in {mctsSeats.Sum(m => m.WorldUnsolvedDecisions)} fallen-back decisions"
        + $"; other sample failures {mctsSeats.Sum(m => m.SampleFailures)}");
    foreach (KeyValuePair<string, int> fault in faultKinds.OrderByDescending(pair => pair.Value).Take(8))
        writer.WriteLine($"search fault kind: {fault.Value}x {fault.Key}");
    if (Search.Profile)
    {
        long freq = System.Diagnostics.Stopwatch.Frequency;
        writer.WriteLine($"search profile: keys {Search.ProfileKeyTicks * 1000 / freq} ms / steps {Search.ProfileStepTicks * 1000 / freq} ms"
            + $" / legal+encode {Search.ProfileLegalEncodeTicks * 1000 / freq} ms");
    }
    writer.WriteLine(MemoryReport.Read("at the end of the run"));
}

// 并行 worker 的控制台行锁：Console 自己的同步只保证单次调用不写坏，不保证两行不穿插；逐局行和进度行整行进出。
internal static class RunOutput
{
    internal static readonly object Lock = new();

    internal static void Line(string text)
    {
        lock (Lock) Console.WriteLine(text);
    }
}

// 并行采集（--parallel N）的共享状态：局号队列（每局只发一次，worker 认领取走）、完成与打完的计数（进度行）、
// 第一个抛出的异常（置上就不再派新局，join 后由 ParallelRun 照串行炸出去）。
internal sealed class ParallelRunState
{
    public readonly ConcurrentQueue<int> Queue;
    public int Completed, Finished;
    public Exception Failure;

    public ParallelRunState(int games) => Queue = new ConcurrentQueue<int>(Enumerable.Range(1, games));
}

// 一个并行 worker 的收成：它的 SeatPolicies（描述、mcts 座位、判票和标签的读数、分片 writer 上的块跨度）和它打的局。
internal sealed class WorkerRun
{
    public SeatPolicies Seats;
    public List<(int Game, GameResult Result)> Results;
}
