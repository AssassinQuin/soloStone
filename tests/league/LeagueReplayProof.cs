using System.Diagnostics;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 回放一侧的 proof（记录格式 solostone-replay/1）。模拟器把引擎对局写成记录，回放器在引擎里把记录
// 重演一遍，每步之前比可见状态：全部对上，赢家一致；再对弄坏的记录检查：在正确的那一步报告、不抛异常。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueReplayProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string FillerId = "CS2_200";   // Boulderfist Ogre：回放方的 Vanilla 填充卡

    [GroupProof("league-replay")]
    internal static void Run()
    {
        var clock = Stopwatch.StartNew();
        string dir = Path.Combine(Path.GetTempPath(), "solostone-league-replay");
        Directory.CreateDirectory(dir);
        var deck = DeckList.FromMetaFile(DeckList.FindFile(MetaFile), CommandLine.Boarlock);
        Check(DeckScripting.FillerCard().Id == FillerId, "the replay filler card is " + FillerId);

        var records = WriteAndReplay(dir, deck);
        Corrupt(records);
        clock.Stop();
        Console.WriteLine($"PASS league replay: engine games written as records replay action by action with every"
            + $" step's visible state matching and the winner matching; corrupted records are reported at the right"
            + $" step without throwing ({clock.Elapsed.TotalSeconds:F1} s)");
    }

    // 写记录的几局：野猪术内战贪心、贪心对随机，先手各占一半；有一局主动换掉一张起手牌，
    // 让换牌替换、换牌洗回和先手回合 1 的抽牌都真的被走到。每局写进文件再读回来重演，
    // 文件格式和重演用的是同一条路。
    private static List<ReplayRecord> WriteAndReplay(string dir, DeckList deck)
    {
        var records = new List<ReplayRecord>();
        var games = new (string Name, IPolicy First, IPolicy Second, int Seed, int FirstPlayer)[]
        {
            ("greedy mirror", new GreedyPolicy(11), new GreedyPolicy(12), 101, 1),
            ("greedy mirror", new GreedyPolicy(21), new GreedyPolicy(22), 102, 2),
            ("greedy vs random", new GreedyPolicy(31), new RandomPolicy(32), 103, 1),
            ("random vs greedy", new RandomPolicy(41), new GreedyPolicy(42), 104, 2),
            ("mulligan returns one", new ReturnOnePolicy(51, 7), new GreedyPolicy(52), 105, 1)
        };
        for (int i = 0; i < games.Length; i++)
        {
            var (name, first, second, seed, firstPlayer) = games[i];
            var spec = new GameSpec(deck, deck, seed, firstPlayer) { Shuffled = false };
            var result = RecordedGame.Play(spec, first, second, out var record);
            Check(result.Finished, $"{name}, seed {seed} did not finish: {result.Error}");
            Check(record.Steps.Count >= 12, $"{name}, seed {seed} finished in only {record.Steps.Count} steps");
            Check(record.Result.Winner == result.Winner, $"{name}, seed {seed}: the record's winner disagrees with the game");
            string path = Path.Combine(dir, $"game-{i + 1:0000}.json");
            File.WriteAllText(path, ReplayJson.Write(record));
            var read = ReplayJson.Read(File.ReadAllText(path));
            Check(read.Steps.Count == record.Steps.Count, $"{name}, seed {seed}: the record does not survive a file round-trip");
            ReplayReport report = SafeReplay(read, out string thrown);
            Check(thrown == null, $"{name}, seed {seed}: the replayer threw {thrown}");
            Check(report.FullyMatched, $"{name}, seed {seed}: replay mismatch: {report}: {string.Join("; ", report.Details.Take(5))}");
            Check(report.LegalFindings.Count == 0,
                $"{name}, seed {seed}: the record's legal actions disagree with the engine: {report.LegalFindings.FirstOrDefault()}");
            records.Add(read);
            Console.WriteLine($"  {name}, seed {seed}, first player {firstPlayer}: {record.Steps.Count} steps, winner {result.Winner},"
                + $" replayed {report.StepsMatched}/{report.StepsCompared} steps matched"
                + (report.Retries.Count == 0 ? "" : $" ({report.Retries.Count} retries)"));
        }
        // 换牌那局：keep 真的少了牌，先手的 draws 以回合 1 的抽牌收尾。
        var returning = records[^1];
        var mulligan = returning.MulliganOf(returning.FirstPlayer);
        Check(mulligan.Keep.Count < mulligan.Opening.Count(id => id != null),
            "the returning mulligan kept everything");
        Check(mulligan.Draws.Count >= 1 && mulligan.Draws[^1].Card != null,
            "the first player's record has no turn-1 draw after the mulligan");
        return records;
    }

    // 弄坏的记录都要在正确的那一步报告（或报 cannot replay），报告带上差异，并且不抛异常。
    private static void Corrupt(List<ReplayRecord> records)
    {
        var clean = records[0];

        // 英雄血量改一个数：坏的那一步立刻对不上，差异点名 p1.hero.health。
        var health = Clone(clean);
        int healthStep = health.Steps.FindIndex(step => step.State.P1.Hero.Health != 1);
        Check(healthStep >= 0, "the clean record has no step with player 1 above 1 health");
        int before = health.Steps[healthStep].State.P1.Hero.Health;
        health.Steps[healthStep].State.P1.Hero.Health = 1;
        var report = ReplayExpect(health, healthStep, "hero health");
        Check(report.Details.Any(line => line.Contains("p1.hero.health")),
            $"the hero-health corruption was not reported as p1.hero.health: {report.Details.FirstOrDefault()}");

        // 改一张抽牌的卡牌 ID：手牌在下一步对不上。
        var draw = Clone(clean);
        int drawStep = draw.Steps.FindIndex(step => step.Draws != null && step.Draws.Any(entry => entry.Card != null && entry.Tag == null));
        Check(drawStep >= 0 && drawStep + 1 < draw.Steps.Count, "the clean record has no mid-game draw with a following step");
        var entry = draw.Steps[drawStep].Draws.First(entry => entry.Card != null && entry.Tag == null);
        var stepEntry = draw.Steps[drawStep].Draws.IndexOf(entry);
        draw.Steps[drawStep].Draws[stepEntry] = new DrawEntry(entry.Player, FillerId);
        ReplayExpect(draw, drawStep + 1, "a changed draw");

        // 少一步：被删那步的动作没发生，下一步开始前状态对不上。
        var dropped = Clone(clean);
        int dropStep = dropped.Steps.FindIndex(step => step.Kind == "option" && step.Source?.Zone == "HAND"
            && !ReplayCapture.SameCard(step.Source.Card, ReplayCapture.EngineCoinId));
        Check(dropStep >= 1, "the clean record has no early play to drop");
        dropped.Steps.RemoveAt(dropStep);
        ReplayExpect(dropped, dropStep, "a dropped step");

        // 一步打出当时手里没有的牌：cannot replay，legal were 列出引擎给的动作。
        var illegal = Clone(clean);
        int illegalStep = illegal.Steps.FindIndex(step => step.Kind == "option" && step.Source?.Zone == "HAND");
        var hand = illegal.Steps[illegalStep].State.P1.Hand
            .Concat(illegal.Steps[illegalStep].State.P2.Hand).Where(id => id != null).ToHashSet();
        string absent = DeckCards.FirstOrDefault(id => !hand.Contains(id));
        Check(absent != null, "the deck has no card outside the hand at the chosen step");
        illegal.Steps[illegalStep].Source = new EntityRef {
            Player = illegal.Steps[illegalStep].Actor, Zone = "HAND", Kind = "SPELL", Pos = 1, Card = absent
        };
        var illegalReport = ReplayExpect(illegal, illegalStep, "an illegal card name");
        Check(illegalReport.Details.Any(line => line.Contains("legal were")),
            $"the illegal-card corruption did not list the engine's legal actions: {illegalReport.Details.FirstOrDefault()}");
    }

    private static readonly IReadOnlyList<string> DeckCards = new[]
    {
        "BE_017", "BT_300", "CAP_404", "CATA_490", "END_016", "GVG_076", "ICC_041", "LOOT_017",
        "MIS_027", "SW_075", "Story_09_RitualofDoom", "TLC_451", "TSC_908", "TTN_463", "UNG_830",
        "WON_103", "WW_092", "WW_441"
    };

    private static ReplayRecord Clone(ReplayRecord record) =>
        ReplayJson.Read(ReplayJson.Write(record));

    private static ReplayReport SafeReplay(ReplayRecord record, out string thrown)
    {
        try
        {
            thrown = null;
            return ReplayPlayer.Replay(record, verbose: false);
        }
        catch (Exception error)
        {
            thrown = $"{error.GetType().Name}: {error.Message}";
            return new ReplayReport();
        }
    }

    private static ReplayReport ReplayExpect(ReplayRecord record, int expectedStep, string what)
    {
        ReplayReport report = SafeReplay(record, out string thrown);
        Check(thrown == null, $"the replayer threw on {what}: {thrown}");
        Check(!report.FullyMatched, $"the replayer accepted a record with {what}");
        Check(report.FirstMismatchStep == expectedStep,
            $"{what} was reported at step {report.FirstMismatchStep + 1}, expected {expectedStep + 1}: {report.Details.FirstOrDefault()}");
        Check(report.Details.Count != 0, $"{what} was reported without details");
        return report;
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
}

// 主动换掉费用最低的一张非幸运币起手牌，其余决定照贪心打。
internal sealed class ReturnOnePolicy : IPolicy
{
    private readonly IPolicy _fallback;

    public ReturnOnePolicy(int seed, int fallbackSeed) => _fallback = new GreedyPolicy(fallbackSeed);

    public string Name => "return-one";

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN)
        {
            var offers = legal.OfType<ChooseTask>().ToList();
            var hand = player.Choice.Choices.Where(id => game.IdEntityDic[id].Card.Id != "GAME_005").ToList();
            var keep = new HashSet<int>(hand.OrderBy(id => game.IdEntityDic[id].Cost).Skip(1));
            return offers.First(t => t.Choices.Count == keep.Count && t.Choices.All(keep.Contains));
        }
        return _fallback.Choose(game, player, legal);
    }
}
