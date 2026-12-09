using System.Diagnostics;
using System.Text;
using LeagueSim;
using SabberStoneCore.Model;

// 命令行：用一副或两副牌表自动打若干局，打印统计。只是本地工具，不起任何服务。
//   dotnet run -c Release --project sim/league/LeagueSim.csproj -- [--games N] [--seed S] [--deck ID] [--opponent ID]
//       [--policy greedy|random] [--opponent-policy ...] [--check] [--verbose] [--log-dir DIR] [--list] [--describe]
var options = CommandLine.Parse(args);
string meta = DeckList.FindFile("data/league/wild-meta-2026-12.json");

if (options.List)
{
    foreach (var deck in DeckList.AllFromMetaFile(meta))
        Console.WriteLine($"{deck.Id}  {deck.Archetype} / {deck.Name}");
    return 0;
}

var deck1 = DeckList.FromMetaFile(meta, options.Deck);
var deck2 = options.Opponent == options.Deck ? deck1 : DeckList.FromMetaFile(meta, options.Opponent);
if (options.Describe)
{
    Console.WriteLine(Describe(deck1));
    if (!ReferenceEquals(deck1, deck2)) Console.WriteLine(Describe(deck2));
    return 0;
}

IPolicy Policy(string kind, int salt) => kind switch
{
    "random" => new RandomPolicy(options.Seed * 7919 + salt),
    "greedy" => new GreedyPolicy(options.Seed * 7919 + salt),
    _ => throw new ArgumentException("unknown policy '" + kind + "'; use greedy or random")
};
var policy1 = Policy(options.Policy, 1);
var policy2 = Policy(options.OpponentPolicy ?? options.Policy, 2);

var results = new List<GameResult>();
var clock = Stopwatch.StartNew();
for (int game = 1; game <= options.Games; game++)
{
    int seed = options.Seed + game - 1;
    // 先手轮流来，内战才公平。
    var spec = new GameSpec(deck1, deck2, seed, game % 2 == 1 ? 1 : 2);
    var result = Runner.Play(spec, policy1, policy2, check: options.Check);
    results.Add(result);
    if (options.Verbose)
        Console.WriteLine($"game {game} seed {seed} first {spec.FirstPlayer}: {(result.Finished ? "finished" : "STALLED")}"
            + $" turns {result.Turns} actions {result.Actions} winner {result.Winner} health {result.Hero1Health}/{result.Hero2Health}"
            + (result.Error == null ? "" : "  (" + result.Error + ")"));
    if (options.LogDir != null) WriteLog(options.LogDir, game, spec, result);
}
clock.Stop();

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
