using System.Diagnostics;
using System.Text;
using System.Text.Json;
using LeagueSim;
using SabberStoneCore.Model;

// 命令行：用一副或两副牌表自动打若干局，打印统计。只是本地工具，不起任何服务。
//   dotnet run -c Release --project sim/league/LeagueSim.csproj -- [--games N] [--seed S] [--deck ID] [--opponent ID]
//       [--policy greedy|random] [--opponent-policy ...] [--check] [--verbose] [--log-dir DIR] [--list] [--describe]
//       [--record-dir DIR] [--replay FILE ...] [--replay-dir DIR]
// --record-dir 一边打一边把每局写成回放记录（不洗牌开局，随机数才跟重演的一局同流）；
// --replay / --replay-dir 把记录在引擎里重演一遍，每步之前比可见状态，全部对上退出码才是 0。
var options = CommandLine.Parse(args);
string meta = DeckList.FindFile("data/league/wild-meta-2026-12.json");

if (options.List)
{
    foreach (var deck in DeckList.AllFromMetaFile(meta))
        Console.WriteLine($"{deck.Id}  {deck.Archetype} / {deck.Name}");
    return 0;
}

if (options.RecordDir == null && (options.Replays.Count != 0 || options.ReplayDir != null))
    return Replay(options);

var deck1 = DeckList.FromMetaFile(meta, options.Deck);
var deck2 = options.Opponent == options.Deck ? deck1 : DeckList.FromMetaFile(meta, options.Opponent);
if (options.Describe)
{
    Console.WriteLine(Describe(deck1));
    if (!ReferenceEquals(deck1, deck2)) Console.WriteLine(Describe(deck2));
    return 0;
}

var policy1 = Policies.Create(options.Policy, options.Seed * 7919 + 1);
var policy2 = Policies.Create(options.OpponentPolicy ?? options.Policy, options.Seed * 7919 + 2);

var results = new List<GameResult>();
var clock = Stopwatch.StartNew();
for (int game = 1; game <= options.Games; game++)
{
    int seed = options.Seed + game - 1;
    // 先手轮流来，内战才公平。
    var spec = new GameSpec(deck1, deck2, seed, game % 2 == 1 ? 1 : 2);
    if (options.RecordDir != null) spec = spec with { Shuffled = false };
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
Console.WriteLine($"policies: {policy1.Name} vs {policy2.Name}; games {results.Count}, seeds {options.Seed}..{options.Seed + results.Count - 1}, first player alternates");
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
foreach (var stalled in results.Where(r => !r.Finished).Take(5))
    Console.WriteLine("NOT FINISHED: " + stalled.Error);
return finished.Count == results.Count ? 0 : 1;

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
// 退出码：全部记录全部步骤都对上才是 0。合法动作清单（E5）的出入单独报告，不算对不上。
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
            continue;
        }
        ReplayReport report;
        try
        {
            report = ReplayPlayer.Replay(record, options.Verbose);
        }
        catch (Exception error)
        {
            Console.WriteLine($"{Path.GetFileName(file)}: replay threw {error.GetType().Name}: {error.Message}");
            failures++;
            continue;
        }
        foreach (string note in report.Notes) Console.WriteLine("  note: " + note);
        foreach (string finding in report.LegalFindings) Console.WriteLine(finding);
        foreach (string retry in report.Retries) Console.WriteLine(retry);
        if (report.FullyMatched)
        {
            Console.WriteLine($"{Path.GetFileName(file)}: {report}");
        }
        else
        {
            foreach (string detail in report.Details) Console.WriteLine("  " + detail);
            Console.WriteLine($"{Path.GetFileName(file)}: {report}");
            failures++;
        }
    }
    return failures == 0 ? 0 : 1;
}
