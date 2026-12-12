using System.Diagnostics;
using System.Text.Json;
using LeagueSim;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 野猪术内战的自对弈（负责人的任务 3）。模拟器在 sim/league；这里钉住它的底线：牌表完整进了一局联赛对局
// （30 张、每张都有行为、费用和环境统计文件里的一样），内战打得完、每一步之后不变量都成立，同一份种子重放出来是同一局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueSelfPlayProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Seeds = 30;   // 每种对阵打的局数：种子 1..Seeds，先手轮流

    [GroupProof("league-selfplay")]
    internal static void Run()
    {
        var deck = DeckLoads();
        SelfPlay(deck);
        Replay(deck);
        IdleSpellEndsTheTurn();
        Console.WriteLine("PASS league selfplay: the Boarlock deck enters a league game whole, with a behaviour for all 30 cards;"
            + " mirror games finish with the invariants holding and every card played; a seed replays to the same game;"
            + " the greedy policy stops replaying a spell that changes nothing");
    }

    // 空转保护：0 费的「可重复」法术（AV_285 配上两个 WW_091）在敌方场上没有随从时打出后什么都没变，
    // 贪心策略不再出它，回合照常结束（2026-12-12 扫描术士牌表，种子 270：它连打了三百多次，对局被判成卡住）。
    private static void IdleSpellEndsTheTurn()
    {
        var warlock = Cards.FromId("HERO_07");
        var filler = Enumerable.Repeat(Cards.FromId("CS2_168"), 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroCard = warlock, Player1HeroClass = CardClass.WARLOCK,
            Player2HeroCard = warlock, Player2HeroClass = CardClass.WARLOCK,
            Player1StartingHand = new List<string> { "AV_285" }, Player1Deck = filler, Player2Deck = filler });
        game.StartGame();
        var player = game.Player1;
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        LeagueCardsProof.Summon(player, "WW_091");
        LeagueCardsProof.Summon(player, "WW_091");      // 两个帕克加：费勒法术少 4 费，AV_285 是 0 费
        var policy = new GreedyPolicy(5);
        int plays = 0, steps = 0;
        while (steps++ < 40)
        {
            var task = policy.Choose(game, player, Runner.Legal(game));
            if (task.PlayerTaskType == PlayerTaskType.END_TURN) break;
            if (!Runner.Act(game, task)) break;
            if (task.Source?.Card.Id == "AV_285") plays++;
        }
        Check(plays == 1 && steps < 40,
            $"a spell that changes nothing is played once and then the turn goes on: {plays} plays in {steps} steps");
    }

    // 牌表从环境统计文件进一局联赛对局：两边各 30 张，每张都有行为，费用和文件里的一样（校正卡看的是联赛对局里那一版）。
    private static DeckList DeckLoads()
    {
        string meta = DeckList.FindFile(MetaFile);
        var deck = DeckList.FromMetaFile(meta, CommandLine.Boarlock);
        Check(deck.Cards.Count == 30, $"the deck list holds {deck.Cards.Count} cards");
        var expected = MetaCards(meta);
        Check(deck.Cards.Select(card => card.Id).Distinct().OrderBy(id => id).SequenceEqual(expected.Keys.OrderBy(id => id)),
            "the deck string and the meta file list the same cards");

        // 开局发过起手牌：手牌和牌库加起来是整副牌。对战里用到的卡是引擎按对局规则给出的那一张。
        var game = Runner.NewGame(new GameSpec(deck, deck, Seed: 1));
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            string who = player == game.Player1 ? "player 1" : "player 2";
            var groups = player.HandZone.Select(playable => (IPlayable)playable)
                .Concat(player.DeckZone.Select(playable => (IPlayable)playable))
                .Where(playable => playable.Card.Id != "GAME_005")   // 后手的幸运币不算牌表里的
                .GroupBy(playable => playable.Card.Id).ToDictionary(group => group.Key, group => group.Select(playable => playable.Card).ToList());
            Check(groups.Values.Sum(group => group.Count) == 30, $"{who} holds {groups.Values.Sum(group => group.Count)} cards of the deck list");
            foreach (var pair in expected)
            {
                string id = pair.Key;
                groups.TryGetValue(id, out var held);
                int count = held?.Count ?? 0;
                Check(count == pair.Value.Count, $"{who} holds {count} {id}, the meta file lists {pair.Value.Count}");
                Check(held.All(card => card.Implemented), $"{who}'s {id} has no behaviour in a league game");
                Check(held.All(card => card.Cost == pair.Value.Cost),
                    $"{who}'s {id} costs {string.Join("/", held.Select(card => card.Cost))}, the meta file lists {pair.Value.Cost}");
            }
        }
        return deck;
    }

    // 环境统计文件里这副牌的每一张：卡牌 ID → 张数、费用。
    private static Dictionary<string, (int Count, int Cost)> MetaCards(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var entry = document.RootElement.GetProperty("archetypes").EnumerateArray()
            .SelectMany(archetype => archetype.GetProperty("versions").EnumerateArray())
            .Single(version => version.TryGetProperty("deck_id", out _)
                && version.GetProperty("deck_id").GetString() == CommandLine.Boarlock);
        return entry.GetProperty("cards").EnumerateArray().ToDictionary(card => card.GetProperty("id").GetString(),
            card => (card.GetProperty("count").GetInt32(), card.GetProperty("cost").GetInt32()));
    }

    // 内战：同一副牌两边各一份，先手轮流。贪心对贪心、随机对随机、贪心对随机各打 Seeds 局，
    // 每一步之后查不变量；每局都要打完、没有异常、有一边赢（或者平局），牌表里的每种牌至少被打出过一次
    // （不然“打得完”说的只是牌表的一部分）。
    private static void SelfPlay(DeckList deck)
    {
        var played = new Dictionary<string, int>();
        var clock = Stopwatch.StartNew();
        int games = 0;
        foreach (var (first, second) in new[] { ("greedy", "greedy"), ("random", "random"), ("greedy", "random") })
        {
            int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
                var result = Runner.Play(spec, Policies.Create(first, seed * 2), Policies.Create(second, seed * 2 + 1),
                    (game, task, step) =>
                    {
                        if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD) played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                    },
                    check: true);
                games++;
                Check(result.Finished, $"{first} vs {second}, seed {seed} did not finish: {result.Error}");
                Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                    $"{first} vs {second}, seed {seed} finished without a result: {result.Error}");
                outcome[result.Winner]++;
            }
            Console.WriteLine($"  {first} vs {second}, {Seeds} games: player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}");
        }
        clock.Stop();
        Console.WriteLine($"  {games} games in {clock.Elapsed.TotalSeconds:F1} s ({clock.Elapsed.TotalMilliseconds / games:F0} ms per game)");
        var never = deck.Cards.Select(card => card.Id).Where(id => !played.ContainsKey(id)).Distinct().ToList();
        Check(never.Count == 0, $"never played in {games} mirror games: {string.Join(", ", never)}");
        int fewest = deck.Cards.Select(card => card.Id).Distinct().Min(id => played[id]);
        Console.WriteLine($"  every card of the deck was played; the least played one was played {fewest} times");
    }

    // 同一份牌表、种子和策略再打一遍：回合数、动作数、赢家、双方血量都一样。
    private static void Replay(DeckList deck)
    {
        var spec = new GameSpec(deck, deck, Seed: 4242, FirstPlayer: 2);
        var first = Runner.Play(spec, new GreedyPolicy(7), new RandomPolicy(8));
        var second = Runner.Play(spec, new GreedyPolicy(7), new RandomPolicy(8));
        Check(first.Finished && second.Finished, $"the replayed game did not finish: {first.Error} / {second.Error}");
        Check(first.Turns == second.Turns && first.Actions == second.Actions && first.Winner == second.Winner
                && first.Hero1Health == second.Hero1Health && first.Hero2Health == second.Hero2Health,
            $"the same seed replays to a different game: {first.Turns} turns {first.Actions} actions winner {first.Winner}"
            + $" health {first.Hero1Health}/{first.Hero2Health}, then {second.Turns} turns {second.Actions} actions winner {second.Winner}"
            + $" health {second.Hero1Health}/{second.Hero2Health}");
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
}
