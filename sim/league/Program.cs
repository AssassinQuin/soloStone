using System.Diagnostics;
using System.Text;
using System.Text.Json;
using LeagueSim;
using SabberStoneCore.Model;

// 命令行：用一副或两副牌表自动打若干局，打印统计。只是本地工具，不起任何服务。
//   dotnet run -c Release --project sim/league/LeagueSim.csproj -- [--games N] [--seed S] [--deck ID] [--opponent ID]
//       [--policy greedy|random] [--opponent-policy ...] [--check] [--verbose] [--log-dir DIR] [--list] [--describe]
//       [--record-dir DIR] [--replay FILE ...] [--replay-dir DIR] [--replay-report FILE] [--replay-continue] [--cards FILE]
//       [--first 1|2] [--matrix ID,ID,... --vs ID --shard I/N --out FILE --trace-dir DIR --trace-games N]
//       [--as-deck ID --as-policy NAME] [--labeler NAME] [--samples-dir DIR [--sample-seats 1|2|deck|both]] [--model FILE] [--temperature T]
// 策略的名字：greedy、random、line-boarlock（野猪术的线策略，当老师）、neural（要 --model）、mcts（可选 --mcts-simulations）。
// --as-deck 配 --as-policy：拿着这副牌表的座位用这种策略，另一个座位照 --policy / --opponent-policy（矩阵里一副牌表两个座位都会坐到）。
// --samples-dir：把要记的座位（--sample-seats，默认两个都记）的每个决定写成样本文件，格式见 sim/league/Samples.cs；
// --labeler：网络自己打的时候请一个策略在旁边标答案（老师只判、不出手）；配 mcts 且不记样本时，量老师判票的一致率。
// --first 第一局谁先手（之后逐局轮流）；单独重打某一局时用。--matrix 见下面 Matrix 上的说明。
// --record-dir 一边打一边把每局写成回放记录（不洗牌开局，随机数才跟重演的一局同流）；
// --replay / --replay-dir 把记录在引擎里重演一遍，每步之前比可见状态，全部对上退出码才是 0；
// --replay-continue 对不上不停：一处记一行，照记录把引擎的可见状态校正过来接着比，一份记录报得出每一步自己的差异（见下面 Replay 上的说明）；
// --replay-report 把这次重演的结果写成 JSON（一局一条），给本机的记录库用（tools/league/replay_store.py index）；
// --cards 读一份卡牌 ID 的清单（空白分开，# 开头的不算），在引擎自己的进程里逐张回答：每行
//     卡牌 ID、制表符、implemented / no-behaviour / missing、职业、费用、类型。
var options = CommandLine.Parse(args);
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

if (options.DumpModel != null)
    return DumpModel(options, meta);

if (options.Matrix.Count != 0)
    return Matrix(options, meta);

if (options.RecordDir == null && (options.Replays.Count != 0 || options.ReplayDir != null))
    return Replay(options);

if (options.SamplesFromReplay != null)
    return SamplesFromReplay(options);

var deck1 = DeckList.FromMetaFile(meta, options.Deck);
var deck2 = options.Opponent == options.Deck ? deck1 : DeckList.FromMetaFile(meta, options.Opponent);
if (options.Describe)
{
    Console.WriteLine(Describe(deck1));
    if (!ReferenceEquals(deck1, deck2)) Console.WriteLine(Describe(deck2));
    return 0;
}

using SeatPolicies seats = SeatPolicies.Open(options, "games-" + options.Seed);

var results = new List<GameResult>();
var clock = Stopwatch.StartNew();
for (int game = 1; game <= options.Games; game++)
{
    int seed = options.Seed + game - 1;
    // 先手轮流来，内战才公平。
    var spec = new GameSpec(deck1, deck2, seed, game % 2 == 1 ? options.First : 3 - options.First);
    if (options.RecordDir != null) spec = spec with { Shuffled = false };
    IPolicy policy1 = seats.Seat(1, deck1, seed), policy2 = seats.Seat(2, deck2, seed);
    GameResult result;
    if (options.RecordDir != null)
    {
        result = RecordedGame.Play(spec, policy1, policy2, out var record, check: options.Check);
        Directory.CreateDirectory(options.RecordDir);
        string path = Path.Combine(options.RecordDir, $"game-{game:0000}.json");
        File.WriteAllText(path, ReplayJson.Write(record));
        Console.WriteLine($"game {game} seed {seed} first {spec.FirstPlayer}: winner {result.Winner}, {record.Steps.Count} steps -> {path}"
            + (result.Finished ? "" : "  (NOT FINISHED: " + result.Error + ")"));
    }
    else
    {
        result = Runner.Play(spec, policy1, policy2, check: options.Check);
        if (options.Verbose)
            Console.WriteLine($"game {game} seed {seed} first {spec.FirstPlayer}: {(result.Finished ? "finished" : "STALLED")}"
                + $" turns {result.Turns} actions {result.Actions} winner {result.Winner} health {result.Hero1Health}/{result.Hero2Health}"
                + (result.Error == null ? "" : "  (" + result.Error + ")"));
    }
    results.Add(result);
    if (options.RecordDir == null && options.LogDir != null) WriteLog(options.LogDir, game, spec, result);
}
clock.Stop();

if (options.RecordDir != null)
{
    Console.WriteLine($"records: {results.Count} games written to {options.RecordDir}; finished {results.Count(r => r.Finished)},"
        + $" seeds {options.Seed}..{options.Seed + results.Count - 1}, first player alternates, decks unshuffled"
        + $" (time {clock.Elapsed.TotalSeconds:F1} s)");
    return results.All(r => r.Finished) ? 0 : 1;
}

var finished = results.Where(r => r.Finished).ToList();
Console.WriteLine($"decks: {deck1.Name} ({deck1.Id}) vs {deck2.Name} ({deck2.Id})");
Console.WriteLine($"policies: {seats.Description}; games {results.Count}, seeds {options.Seed}..{options.Seed + results.Count - 1}, first player alternates");
Console.WriteLine($"finished {finished.Count} of {results.Count}; player 1 won {finished.Count(r => r.Winner == 1)}, player 2 won {finished.Count(r => r.Winner == 2)},"
    + $" tied {finished.Count(r => r.Tied)}");
if (finished.Count != 0)
{
    int[] turns = finished.Select(r => r.Turns).OrderBy(t => t).ToArray();
    Console.WriteLine($"turns: average {turns.Average():F1}, median {turns[turns.Length / 2]}, least {turns[0]}, most {turns[^1]};"
        + $" actions per game on average {finished.Average(r => r.Actions):F0}");
}
Console.WriteLine($"time {clock.Elapsed.TotalSeconds:F1} s, {(results.Count == 0 ? 0 : clock.Elapsed.TotalMilliseconds / results.Count):F0} ms per game"
    + (options.Check ? ", invariants checked after every action" : ""));
if (seats.MctsSeats.Count != 0)
{
    long dec = seats.MctsSeats.Sum(m => m.Decisions), fb = seats.MctsSeats.Sum(m => m.Fallbacks),
         built = seats.MctsSeats.Sum(m => m.SearchBuilt), visits = seats.MctsSeats.Sum(m => m.SumRootVisits),
         ms = seats.MctsSeats.Sum(m => m.TotalMs);
    double Rate(long part) => dec == 0 ? 0 : 100.0 * part / dec;
    Console.WriteLine($"mcts: {dec} searchable decisions, {fb} fell back to the rollout ({Rate(fb):F1}%),"
        + $" the tree picked in {built} ({Rate(built):F1}%), root visits {visits} overall"
        + $" ({(dec == 0 ? 0 : (double)visits / dec):F1} of {seats.MctsSeats[0].Simulations} per decision),"
        + $" {ms} ms total ({(dec == 0 ? 0 : (double)ms / dec):F1} ms per decision)");
}
if (seats.Agreement.Judged != 0)
    Console.WriteLine($"teacher agreement: {options.Labeler} picked the same action in {seats.Agreement.Agree} of {seats.Agreement.Judged}"
        + $" searchable decisions ({100.0 * seats.Agreement.Agree / seats.Agreement.Judged:F1}%)");
foreach (var stalled in results.Where(r => !r.Finished).Take(5))
    Console.WriteLine("NOT FINISHED: " + stalled.Error);
return finished.Count == results.Count ? 0 : 1;

// --dump-model：网络策略（--model）打 --games 局，把一号位前 --dump-decisions 个决定的输入（编好的行）和模型的输出
// （动作行的分数、胜率、换牌的分）一行一个 JSON 写进这个文件，给 tools/league/train/train.py parity 对拍：
// 同一批局面，C# 这边的 ONNX Runtime 算的要和 torch 算的一样。
static int DumpModel(CommandLine options, string meta)
{
    var deck1 = DeckList.FromMetaFile(meta, options.Deck);
    var deck2 = options.Opponent == options.Deck ? deck1 : DeckList.FromMetaFile(meta, options.Opponent);
    var neural = new NeuralPolicy(options.Model, options.Seed * 7919 + 1);
    var lines = new List<string>();
    int taken = 0;
    neural.OnOutput = (observation, scores, value, keep) =>
    {
        if (taken++ >= options.DumpDecisions || observation.Overflow) return;
        lines.Add(JsonSerializer.Serialize(new {
            observation.Card, observation.Card2, observation.Deck, observation.Num, observation.Hand, observation.Mine, observation.Theirs,
            observation.Counts, observation.Actions,
            logits = scores[observation.ActionStart..(observation.ActionStart + observation.Actions)], value, keep,
        }));
    };
    for (int game = 1; game <= options.Games; game++)
    {
        int seed = options.Seed + game - 1;
        Runner.Play(new GameSpec(deck1, deck2, seed, game % 2 == 1 ? options.First : 3 - options.First), neural,
            Policies.Create(options.OpponentPolicy ?? options.Policy, seed * 7919 + 2, options.Settings), check: options.Check);
    }
    File.WriteAllLines(options.DumpModel, lines);
    Console.WriteLine($"dumped {lines.Count} decisions of {neural.Decisions} ({neural.Fallbacks} fell back to greedy) to {options.DumpModel}");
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
    if (options.TraceDir != null) Directory.CreateDirectory(options.TraceDir);
    var perPair = new Dictionary<string, int[]>();
    var unfinished = new Dictionary<string, int>();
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
            var lines = new List<string>();
            GameResult result = Runner.Play(new GameSpec(a, b, seed, first),
                seats.Seat(1, a, seed), seats.Seat(2, b, seed), check: options.Check,
                traced: options.TraceDir == null ? null : (g, task, step, done) => lines.Add($"{step}\t{g.Turn}\t{done}\t{Seen(g)}"));
            string trace = "";
            if (options.TraceDir != null && (game <= options.TraceGames || !result.Finished))
            {
                trace = $"{a.Key}-{b.Key}-{seed}-{first}.log";
                File.WriteAllLines(Path.Combine(options.TraceDir, trace), new[] {
                    $"# key1 {a.Key} {a.Id} {a.Archetype} / {a.Name}",
                    $"# key2 {b.Key} {b.Id} {b.Archetype} / {b.Name}",
                    $"# seed {seed}, first player {first}, {seats.Description}{(options.Check ? ", invariants checked" : "")}",
                    "# step, turn, action (player, kind, source card, target card, and for a choice the cards chosen), then each side as seen after it:"
                        + " health/armor/attack, mana left/crystals, hand, deck, secrets, weapon, board (card attack/health; t taunt, f frozen, z exhausted)",
                }.Concat(lines).Concat(new[] {
                    $"# result: {(result.Finished ? "finished" : "NOT FINISHED")}, winner {result.Winner}, tied {result.Tied}, turns {result.Turns},"
                        + $" actions {result.Actions}{(result.Error == null ? "" : "; " + result.Error)}",
                }));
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
    return played != 0 && finishedGames == played ? 0 : 1;
}

/// <summary>对局日志里一行写完的双方可见状态：血量/护甲/攻击、剩的法力/水晶、手牌和牌库的张数、奥秘数、武器，然后是战场。</summary>
static string Seen(Game game)
{
    var text = new StringBuilder();
    foreach (var side in new[] { game.Player1, game.Player2 })
    {
        text.Append('P').Append(side.PlayerId).Append(' ').Append(side.Hero.Health).Append('/').Append(side.Hero.Armor).Append('/').Append(side.Hero.AttackDamage)
            .Append(" m").Append(side.RemainingMana).Append('/').Append(side.BaseMana)
            .Append(" h").Append(side.HandZone.Count).Append(" d").Append(side.DeckZone.Count)
            .Append(" s").Append(side.SecretZone.Count).Append(" w").Append(side.Hero.Weapon?.Card.Id ?? "-").Append(" [");
        foreach (var minion in side.BoardZone)
            text.Append(minion.Card.Id).Append(' ').Append(minion.AttackDamage).Append('/').Append(minion.Health)
                .Append(minion.HasTaunt ? "t" : "").Append(minion.IsFrozen ? "f" : "").Append(minion.IsExhausted ? "z" : "").Append("; ");
        text.Append("]  ");
    }
    return text.ToString();
}

// 没打完的原因归成一类：取第一行、去掉括号里的回合和动作，数字换成 #，同一类的问题数在一起。
static string Kind(string error)
{
    string first = (error ?? "").Split('\n')[0];
    int at = first.IndexOf(" (turn", StringComparison.Ordinal);
    if (at > 0) first = first[..at];
    return System.Text.RegularExpressions.Regex.Replace(first, @"\d+", "#");
}

static string Describe(DeckList deck)
{
    var builder = new StringBuilder();
    builder.AppendLine($"{deck.Name} ({deck.Id}): hero {deck.Hero.Id} {deck.Hero.Class}, {deck.Cards.Count} cards");
    foreach (var group in deck.Cards.GroupBy(card => card.Id).OrderByDescending(group => group.First().Cost).ThenBy(group => group.Key))
        builder.AppendLine($"  {group.Count()} x {group.Key}  cost {group.First().Cost}{(group.First().Implemented ? "" : "  (NO BEHAVIOUR)")}");
    return builder.ToString();
}

static void WriteLog(string directory, int number, GameSpec spec, GameResult result)
{
    Directory.CreateDirectory(directory);
    File.WriteAllText(Path.Combine(directory, $"game-{number}.txt"),
        $"seed {spec.Seed}, first {spec.FirstPlayer}, {spec.Deck1.Id} vs {spec.Deck2.Id}{Environment.NewLine}"
        + $"finished {result.Finished}, turns {result.Turns}, actions {result.Actions}, winner {result.Winner}, error {result.Error}{Environment.NewLine}");
}

// 重演：一份份记录进引擎，每步之前比状态；一步对不上就停那份记录（后面的步没有意义了）。
// --replay-continue：对不上不停。一处记一行（报告里写着之前那一步是什么动作、差在哪），然后照记录把引擎的可见
// 状态整个校正过来，下一步从记录里的状态出发：后面再对不上就是那一步自己的事，所以一份记录报得出每一步自己的差异，
// 按卡归并就是引擎做错的卡的清单。已知缺口（2026-12-13）：校正之后武器没保住、重排的手牌丢了费用附魔，这两类行是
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
