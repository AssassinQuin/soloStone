using System.Diagnostics;
using System.Text.Json;
using LeagueSim;
using SabberStoneCore.Actions;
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
        RepeatableSpellIsCapped();
        GhostMinionIsReported();
        DyingMinionMidEffectIsNotReported();
        RepeatedActionIsReported();
        RegeneratingStandoffEndsTheAttacks();
        DeckBuildingCardCarriesItsSideboard();
        BlankPlaysAreReported();
        Console.WriteLine("PASS league selfplay: the Boarlock deck enters a league game whole, with a behaviour for all 30 cards;"
            + " mirror games finish with the invariants holding and every card played; a seed replays to the same game;"
            + " the greedy policy stops replaying a spell that changes nothing, and plays a card that comes back to the hand"
            + " three times a turn at most; a minion at zero health that the engine does not treat as dead"
            + " is reported while it is still on the board, and one that waits for the rest of an effect is not;"
            + " the same action thirty times in a row is reported as a stall; in a standoff where both minions keep"
            + " coming back the greedy policy stops after one turn of the cycle and the game finishes;"
            + " a deck list with a deck-building card carries the sideboard the meta file records;"
            + " a card the engine has but has no behaviour for is played without breaking the game and named in the result");
    }

    // 构筑类卡的备牌：JAIL_397 构筑时选一张 2 费随从，十张复制进牌库。备牌记在环境统计文件里，模拟器要把它交给引擎；
    // 不交，带这张牌的牌表开局就被引擎拒掉（2026-12-12 跨卡组扫描，clone-mech-paladin：Missing sideboard selections）。
    private static void DeckBuildingCardCarriesItsSideboard()
    {
        string meta = DeckList.FindFile(MetaFile);
        var deck = DeckList.AllFromMetaFile(meta).FirstOrDefault(d => d.Cards.Any(card => card.Id == "JAIL_397"));
        Check(deck != null, "the meta file has a deck list with JAIL_397");
        using var document = JsonDocument.Parse(File.ReadAllText(meta));
        var recorded = document.RootElement.GetProperty("archetypes").EnumerateArray()
            .SelectMany(archetype => archetype.GetProperty("versions").EnumerateArray())
            .Single(version => version.GetProperty("deck_id").GetString() == deck.Id)
            .GetProperty("sideboard").GetProperty("JAIL_397").EnumerateArray()
            .Select(pick => pick.GetProperty("id").GetString()).ToList();
        Check(deck.Sideboards.TryGetValue("JAIL_397", out var picks) && picks.SequenceEqual(recorded),
            $"the deck list carries the sideboard the meta file records for JAIL_397:"
            + $" [{string.Join(", ", deck.Sideboards.GetValueOrDefault("JAIL_397") ?? Array.Empty<string>())}] against [{string.Join(", ", recorded)}]");
        var game = Runner.NewGame(new GameSpec(deck, deck, Seed: 3));
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            int copies = player.DeckZone.Select(playable => (IPlayable)playable).Concat(player.HandZone.Select(playable => (IPlayable)playable))
                .Count(playable => playable.Card.Id == picks[0]);
            Check(DeckbuildingRules.Remaining(player, "JAIL_397").Length == 1 && copies == 10,
                $"the engine bound the sideboard and the ten copies joined the deck: {DeckbuildingRules.Remaining(player, "JAIL_397").Length} bound,"
                + $" {copies} copies of {picks[0]} in deck and hand");
        }
    }

    // 白板（引擎有这张卡、没写行为）照常打出去、只记数不炸局，GameResult 要把它点名：
    // TOY_330t5 是奇利亚斯豪华版3000型的外观件（0 费 0/0，只做外观，本来就不进对局），是全 Wild 牌表里
    // 唯一没有行为的卡（2026-12-18 模拟器 --cards 对全表核对过）。对照组在 SelfPlay：全有行为的野猪术逐局断言一张白板也没有。
    private static void BlankPlaysAreReported()
    {
        const string id = "TOY_330t5";
        var game = WarlockMirror(id);
        using var stream1 = new MemoryStream();
        using var stream2 = new MemoryStream();
        using var first = new RecordingPolicy(1, new PlayThisFirst(id, new GreedyPolicy(5)), new SampleWriter(stream1), null, null, null);
        using var second = new RecordingPolicy(2, new GreedyPolicy(5), new SampleWriter(stream2), null, null, null);
        var result = Runner.Play(game, first, second);
        Check(result.BlankPlays >= 1 && result.BlankCards.Contains("TOY_330t5"),
            $"a card the engine has but has no behaviour for must be named in the result:"
            + $" {result.BlankPlays} blank plays, [{string.Join(", ", result.BlankCards)}]");
        foreach (var recorder in new[] { first, second }) recorder.CompleteGame(result);

        var visibleOnly = WarlockMirror(id);
        Check(Runner.Legal(visibleOnly).Any(task => Runner.BlankId(task) == id), "the blank is legal before the stall and crash");
        using var stalledStream = new MemoryStream();
        using var passer = new RecordingPolicy(1, new PassPolicy(), new SampleWriter(stalledStream), null, null, null);
        var stall = Runner.Play(visibleOnly, passer, second, maxActions: 1);
        passer.CompleteGame(stall);
        passer.Finish(0, 0);
        var crash = Runner.Play(WarlockMirror(id), first, second,
            afterStep: (_, _, _) => throw new InvalidOperationException("sample capture test crash"));
        first.CompleteGame(crash);

        first.Finish(1, 0);
        second.Finish(0, 0);
        stream1.Position = stream2.Position = stalledStream.Position = 0;
        SampleSet played = SampleSet.Read(stream1), opponent = SampleSet.Read(stream2);
        SampleQuality blank = SampleQuality.Known | SampleQuality.BlankPlayed;
        Check(played.Games[0].Quality == blank && opponent.Games[0].Quality == blank,
            "an actual blank play marks samples for both seats");
        Check(played.Games[1].Finished == 0 && played.Games[1].Quality == (blank | SampleQuality.Crashed),
            "a crash after a blank play keeps both reasons");
        SampleGame stalled = SampleSet.Read(stalledStream).Games.Single();
        Check(!stall.Crashed && !stall.Finished && stall.BlankPlays == 0
            && stalled.Finished == 0 && stalled.Quality == SampleQuality.Known,
            "the action cap marks an unfinished game without marking a legal but unused blank");
    }

    private sealed class PassPolicy : IPolicy
    {
        public string Name => "pass";
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) =>
            legal.First(task => task.PlayerTaskType == PlayerTaskType.END_TURN);
    }

    /// <summary>先打点名的那张卡（合法就选它），打完之后交给回退策略：让上面的检查不依赖贪心的出牌顺序。</summary>
    private sealed class PlayThisFirst : IPolicy
    {
        private readonly string _id;
        private readonly IPolicy _fallback;
        public PlayThisFirst(string id, IPolicy fallback) { _id = id; _fallback = fallback; }
        public string Name => "play-" + _id + "-first";
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) =>
            legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Id == _id)
            ?? _fallback.Choose(game, player, legal);
    }

    // 术士对术士的一局，一号玩家起手多带 hand 里的牌，双方牌库都是 1 费的鱼人。
    private static Game WarlockMirror(params string[] hand)
    {
        var warlock = Cards.FromId("HERO_07");
        var filler = Enumerable.Repeat(Cards.FromId("CS2_168"), 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroCard = warlock, Player1HeroClass = CardClass.WARLOCK,
            Player2HeroCard = warlock, Player2HeroClass = CardClass.WARLOCK,
            Player1StartingHand = hand.ToList(), Player1Deck = filler, Player2Deck = filler });
        game.StartGame();
        game.Player1.BaseMana = 10;
        return game;
    }

    // 空转保护：0 费的「可重复」法术（AV_285 配上两个 WW_091）在敌方场上没有随从时打出后什么都没变，
    // 贪心策略不再出它，回合照常结束（2026-12-12 扫描术士牌表，种子 270：它连打了三百多次，对局被判成卡住）。
    private static void IdleSpellEndsTheTurn()
    {
        var game = WarlockMirror("AV_285");
        var player = game.Player1;
        player.UsedMana = 0; player.TemporaryMana = 0;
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

    // 回手的牌：无穷香蕉打出去又回到手里，每打一次目标都变大一点，空转保护拦不住它。贪心策略一回合里最多打几次，之后留着它
    // （2026-12-13 整张矩阵，106834d67c14 对 76a94c891d51 种子 10 后手：第 25 回合同一个动作三十次，对局没打完）。
    private static void RepeatableSpellIsCapped()
    {
        var game = WarlockMirror();
        var player = game.Player1;
        player.UsedMana = 0; player.TemporaryMana = 0;
        MechanicProof.SetHand(player, "TIME_042t");      // 手里只有香蕉：打完几次之后法力和目标都还够，是策略自己不再出它
        LeagueCardsProof.Summon(player, "CS2_168");
        var policy = new GreedyPolicy(5);
        var aimed = new Dictionary<Minion, (int attack, int health, int times)>();
        int plays = 0, steps = 0;
        while (steps++ < 40)
        {
            var task = policy.Choose(game, player, Runner.Legal(game));
            if (task.PlayerTaskType == PlayerTaskType.END_TURN) break;
            if (task.Source?.Card.Id == "TIME_042t" && task.Target is Minion minion)
            {
                // 香蕉打的是哪一个就记哪一个：打之前记下它的身材。
                aimed.TryGetValue(minion, out var before);
                aimed[minion] = before.times == 0 ? (minion[GameTag.ATK], minion[GameTag.HEALTH], 1) : (before.attack, before.health, before.times + 1);
            }
            if (!Runner.Act(game, task)) break;
            if (task.Source?.Card.Id == "TIME_042t") plays++;
        }
        Check(plays == GreedyPolicy.RepeatablePlays && steps < 40 && aimed.Count > 0
                && aimed.All(pair => pair.Key[GameTag.ATK] == pair.Value.attack + pair.Value.times
                    && pair.Key[GameTag.HEALTH] == pair.Value.health + pair.Value.times)
                && player.HandZone.Any(card => card.Card.Id == "TIME_042t")
                && Runner.Legal(game).Any(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Id == "TIME_042t"),
            $"a card that comes back to the hand is played {GreedyPolicy.RepeatablePlays} times and then kept, though it could still be played:"
            + $" {plays} plays in {steps} steps, at {aimed.Count} minions, {string.Join(", ", aimed.Select(pair =>
                $"{pair.Key.Card.Id} {pair.Key[GameTag.ATK]}/{pair.Key[GameTag.HEALTH]} after {pair.Value.times}"))},"
            + $" {player.HandZone.Count(card => card.Card.Id == "TIME_042t")} in hand, {player.RemainingMana} mana, step {game.Step},"
            + $" legal [{string.Join(", ", Runner.Legal(game).Select(task => task.PlayerTaskType + (task.Source == null ? "" : " " + task.Source.Card.Id)))}]");
    }

    // 0 血还在场上的随从是不变量查出来的错：在它出现的那一步就报，并说出是哪一张。
    private static void GhostMinionIsReported()
    {
        var game = WarlockMirror();
        var minion = LeagueCardsProof.Summon(game.Player1, "CS2_168");
        Check(Invariants.Check(game).Count == 0, "a fresh minion breaks no invariant: " + string.Join("; ", Invariants.Check(game)));
        minion.Damage = minion.Health;      // 不经引擎的伤害流程，直接做出一个 0 血还在场上、引擎却没标「待销毁」的随从
        Check(Invariants.Check(game).Any(problem => problem.Contains("CS2_168") && problem.Contains("0 health")),
            "a minion at zero health that the engine does not consider dead is reported: " + string.Join("; ", Invariants.Check(game)));
    }

    // 效果中途的等待不算错：多米诺效应（MIS_027）先打 2 点、再问往哪边，这期间被打倒的随从带着「待销毁」留在场上是合法的
    // （2026-12-12 野猪术内战随机对随机种子 1 的第 40 步就是这样）。
    private static void DyingMinionMidEffectIsNotReported()
    {
        var game = WarlockMirror("MIS_027");
        var player = game.Player1;
        player.UsedMana = 0; player.TemporaryMana = 0;
        LeagueCardsProof.Summon(player, "CS2_168");
        var boar = LeagueCardsProof.Summon(player, "SW_075");
        LeagueCardsProof.Summon(player, "CS2_168");
        LeagueCardsProof.Play(game, "MIS_027", boar.Id);
        Check(game.Resolution.HasSuspendedEffect && ReferenceEquals(boar.Zone, player.BoardZone) && boar.Health <= 0 && boar.ToBeDestroyed,
            $"the first hit kills the Boar and the spell waits for the direction: suspended {game.Resolution.HasSuspendedEffect},"
            + $" boar health {boar.Health}, to be destroyed {boar.ToBeDestroyed}, zone {boar.Zone}");
        Check(Invariants.Check(game).Count == 0, "a minion that waits for the rest of an effect breaks no invariant: " + string.Join("; ", Invariants.Check(game)));
    }

    // 永远出 AV_285 的策略：用来试模拟器认不认得出空转。
    private sealed class Again : IPolicy
    {
        public string Name => "again";
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) =>
            legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Id == "AV_285")
            ?? legal.First(task => task.PlayerTaskType == PlayerTaskType.END_TURN);
    }

    // 空转在它出现的地方就报出来，并说出是哪一个动作：同一个玩家连着做三十次一模一样的动作，模拟器就停
    // （2026-12-12 两条泳道的冒烟局各卡了三百多个动作才报，还得二分牌表才知道是哪个动作）。
    private static void RepeatedActionIsReported()
    {
        var game = WarlockMirror("AV_285");
        var player = game.Player1;
        player.UsedMana = 0; player.TemporaryMana = 0;
        LeagueCardsProof.Summon(player, "WW_091");
        LeagueCardsProof.Summon(player, "WW_091");
        var result = Runner.Play(game, new Again(), new GreedyPolicy(11), check: true);
        Check(!result.Finished && result.Actions == Runner.MaxRepeats
                && result.Error.Contains($"{Runner.MaxRepeats} times in a row") && result.Error.Contains("AV_285"),
            $"a repeated action is reported as soon as it repeats: {result.Actions} actions, {result.Error}");
    }

    // 循环保护（2026-12-14 第一代对 N'Zoth Rogue 两副牌表，种子 14 和 17：第 19 回合同一个攻击三十次，对局没打完）。
    // 盗贼的假面狂欢者（REV_015）带突袭，亡语召唤牌库里一个随从的 2/2 复制；牌库里剩下的随从只有假面狂欢者时，
    // 复制出来的还是它。对面的恐龙统领（UNG_830）5 攻，亡语召回这局弃掉的随机一个随从；弃掉的随从只有它时，每次都回到场上。
    // 贪心策略让狂欢者撞统领：两边都死、各自又生出一张新的，统领还是满血，三步一循环，什么都没推进。
    // 卡页的补丁记录（26.4.0.175913，2026-12-14 下载原页读过）：亡语排除的只是死去的那一个实体
    // （"check for 'not Masked Reveler' instead of 'not this minion'"），牌库里另一张假面狂欢者是合法的对象，
    // 所以这是对局真实的样子，该停手的是策略：一回合里到过的局面又回来了，上一次做的动作这一回合不再做。
    private static void RegeneratingStandoffEndsTheAttacks()
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 2, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroCard = Cards.FromId("HERO_07"), Player1HeroClass = CardClass.WARLOCK,
            Player2HeroCard = Cards.FromId("HERO_03"), Player2HeroClass = CardClass.ROGUE,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_168"), 10).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("REV_015"), 10).ToList() });
        game.StartGame();
        var rogue = game.Player2;
        var dino = LeagueCardsProof.Summon(game.Player1, "UNG_830");
        game.Player1.DiscardedEntities.Add(dino.Id);      // 这局弃掉的随从只有它：亡语每次都只能召回它
        var reveler = LeagueCardsProof.Summon(rogue, "REV_015");
        // 卡表现在这张是 6 费 4/4；实战里循环的是亡语复制出来的 2/2，这里照它的身材摆（同一张复制附魔 REV_015t）。
        Generic.AddEnchantmentBlock(game, Cards.FromId("REV_015t"), reveler, reveler);
        var legal = Runner.Legal(game);
        Check(ReferenceEquals(game.CurrentPlayer, rogue) && reveler.AttackDamage == 2 && reveler.Health == 2 && reveler.AttackableByRush
                && legal.Any(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && task.Target == dino)
                && !legal.Any(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && task.Target == game.Player1.Hero),
            $"on its entry turn the 2/2 Reveler, with Rush, may attack the Dinotamer and not the hero:"
            + $" {reveler.AttackDamage}/{reveler.Health}, rush {reveler.AttackableByRush}");

        // 盗贼第一回合：狂欢者撞统领三次是一个循环（5/5 → 3/5 → 1/5 → 死了回到 5/5），之后不再撞，回合结束，整局打得完。
        int hits = 0, turn = game.Turn;
        var result = Runner.Play(game, new GreedyPolicy(1), new GreedyPolicy(2), (g, task, step) =>
        {
            if (g.Turn == turn && task.PlayerTaskType == PlayerTaskType.MINION_ATTACK
                && task.Source?.Card.Id == "REV_015" && task.Target is Minion defender && defender.Card.Id == "UNG_830") hits++;
        }, check: true);
        Check(hits == 3 && result.Finished,
            $"the Reveler hits the Dinotamer {hits} times on the Rogue's first turn (one turn of the cycle),"
            + $" then the game finishes: {(result.Finished ? "finished" : "NOT FINISHED: " + result.Error)}, {result.Turns} turns");
    }

    // 牌表从环境统计文件进一局联赛对局：两边各 30 张，每张都有行为，费用和文件里的一样（卡表是唯一数据源，只有一个版本）。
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
                // 对照组：野猪术全 30 张都有行为（DeckLoads 已查），一局白板都不该有。
                Check(result.BlankPlays == 0,
                    $"{first} vs {second}, seed {seed} played a card without behaviour: {string.Join(", ", result.BlankCards)}");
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
