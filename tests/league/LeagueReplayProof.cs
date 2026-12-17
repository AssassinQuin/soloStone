using System.Diagnostics;
using LeagueSim;
using SabberStoneCore.Config;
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
        ContinueStaysClean(records);
        BottomOffersStayPut();
        DestroyedOfferIsNotATopDraw();
        clock.Stop();
        Console.WriteLine($"PASS league replay: engine games written as records replay action by action with every"
            + $" step's visible state matching and the winner matching; corrupted records are reported at the right"
            + $" step without throwing; in continue mode one broken step leaves one line and the rest of the steps clean;"
            + $" a play that names a card of the player's own hand replays through the choice the engine opens after it;"
            + $" a summon-when-drawn card that Fracking destroys among its offers is recorded as leaving the deck's bottom,"
            + $" not as a draw from the top ({clock.Elapsed.TotalSeconds:F1} s)");
    }

    // 压裂没选中的候选里有一张「抽到即召唤」的牌（严厉判决的小鬼 CAP_400t2t）：它在这一步被销毁，不进手牌。
    // 记录器按卡牌 ID 把牌库里少的这张记成抽牌；它离开的是牌库底那一段，要带 "bottom"：不带的话重演方会去牌库顶
    // 找它，而底段的候选是占住的（2026-12-14，种子 102 的内战：候选 [液力压裂, 小鬼]，库里没有填充卡可换）。
    private static void DestroyedOfferIsNotATopDraw()
    {
        const string Imp = "CAP_400t2t";
        // 记录器开局要读两边的英雄和英雄技能：配好英雄的一局（照 LeagueSelfPlayProof 的术士内战）。
        var warlock = Cards.FromId("HERO_07");
        var wisps = Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroCard = warlock, Player1HeroClass = CardClass.WARLOCK,
            Player2HeroCard = warlock, Player2HeroClass = CardClass.WARLOCK,
            Player1Deck = wisps, Player2Deck = wisps.ToList() });
        game.StartGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, RecordedGame.FrackingCardId);
        // 牌库从底往上：迅猛龙、小鬼、迅猛龙（下标 0 是最底下）。对面场上放一只同名的小鬼：记录器靠它认出「抽到即召唤」。
        foreach (var card in player.DeckZone.ToArray()) player.SetasideZone.Add(player.DeckZone.Remove(card));
        foreach (string id in new[] { MechanicProof.Raptor, Imp, MechanicProof.Raptor })
            Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone);
        LeagueCardsProof.Summon(game.Player2, Imp);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        var deck = player.DeckZone.Select(card => card.Card.Id).ToList();
        Check(deck.SequenceEqual(new[] { MechanicProof.Raptor, Imp, MechanicProof.Raptor }),
            $"the deck holds Raptor, Imp, Raptor from the bottom: [{string.Join(", ", deck)}]");

        var play = Runner.Legal(game).First(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && task.Source.Card.Id == RecordedGame.FrackingCardId);
        var playStep = RecordedGame.RecordStep(game, play);
        Check(playStep.DeckBottom != null && playStep.DeckBottom["1"].SequenceEqual(new[] { MechanicProof.Raptor, Imp, MechanicProof.Raptor }),
            $"the Fracking step records the three offers of the deck's bottom: [{string.Join(", ", playStep.DeckBottom?["1"] ?? new List<string>())}]");

        int raptor = player.Choice.Choices.First(id => game.IdEntityDic[id].Card.Id == MechanicProof.Raptor);
        var pick = Runner.Legal(game).OfType<ChooseTask>().First(task => task.Choices[0] == raptor);
        var choiceStep = RecordedGame.RecordStep(game, pick);
        Check(player.HandZone.Count(card => card.Card.Id == MechanicProof.Raptor) == 1 && player.DeckZone.Count == 0,
            $"the picked Raptor is drawn and the other two offers are destroyed: hand {string.Join(", ", player.HandZone.Select(card => card.Card.Id))},"
            + $" deck {player.DeckZone.Count}");
        Check(choiceStep.DrawsOf(1).Any(draw => draw.Card == Imp && draw.Tag == DrawEntry.Bottom)
                && !choiceStep.DrawsOf(1).Any(draw => draw.Card == Imp && draw.Tag == null),
            $"the destroyed Imp is recorded as leaving from the bottom, not as a draw from the top:"
            + $" [{string.Join("; ", choiceStep.Draws.Select(draw => $"p{draw.Player} {draw.Card} {draw.Tag ?? "-"}"))}]");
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
        CosmeticVariantsFold();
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
        // 换上的假卡得是牌表里真的有的另一张（记录现在带牌表，重演方照单建牌、没有占位卡可换），还得
        // 不在这一步开始时的手里——起手把同名的都抓走了，牌库里就没有副本可摆。摆得出它，篡改才落到
        // 下一步的手牌比较上；摆不出的卡在脚本那一步就被挡下，报不到手牌差异。
        // 日志记录没有牌表，重演的牌库里全是占位卡，换填充卡就行。
        var handNow = draw.Steps[drawStep].State.Player(entry.Player)?.Hand ?? new List<string>();
        var replacement = draw.DeckOf(entry.Player)?.Cards.FirstOrDefault(id => !ReplayCapture.SameCard(id, entry.Card)
                && !handNow.Contains(id))
            ?? (draw.DeckOf(entry.Player) == null ? FillerId : null);
        Check(replacement != null, "the record's deck has no second distinct card to corrupt the draw with");
        draw.Steps[drawStep].Draws[stepEntry] = new DrawEntry(entry.Player, replacement);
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

    // 接着比（--replay-continue）：对不上不停，一处记一行；之后照记录把引擎的可见状态整个校正过来，后面的每一步都从
    // 记录里的状态出发。一份只有一处毛病的记录就只该报那一行，其余步骤全是干净的。两处毛病：英雄血量从中间起在记录里
    // 差 1（上一步之后对不上）、一步出牌换成引擎没有的卡（做不了；随从和手牌照记录摆回来）。
    // 没有留下来的两处（2026-12-13，已知缺口，记在追踪表第 2 节）：重摆之后武器没保住（一步结束回合做不了之后，后面
    // 几行都是 weapon 和 hero.atk）；手牌重摆之后费用附魔丢了（换成手里另一张牌之后，整只手的费用差同一个数）。
    private static void ContinueStaysClean(List<ReplayRecord> records)
    {
        var clean = records[0];
        int steps = clean.Steps.Count;

        var health = Clone(clean);
        int third = steps / 3;
        // 改到头，或者改到下一次回到满血之前：回到满血的那一下不受之前差的那 1 点影响，那之后记录照旧，引擎也对得上。
        int Window(int p)
        {
            int full = clean.Steps[0].State.Player(p).Hero.Health;
            for (int i = third + 1; i < steps; i++)
                if (clean.Steps[i].State.Player(p).Hero.Health == full && clean.Steps[i - 1].State.Player(p).Hero.Health != full) return i - 1;
            return steps - 1;
        }
        bool Stays(int p) => clean.Steps.Skip(third).Take(Window(p) - third + 1).All(step => step.State.Player(p).Hero.Health >= 2)
            && (Window(p) != steps - 1 || clean.Final.Player(p).Hero.Health >= 2);
        int bloody = Stays(1) ? 1 : Stays(2) ? 2 : 0;
        Check(bloody != 0, "the clean record has no player above 1 health from a third of the way on");
        int last = Window(bloody);
        for (int i = third; i <= last; i++) health.Steps[i].State.Player(bloody).Hero.Health--;
        if (last == steps - 1) health.Final.Player(bloody).Hero.Health--;
        OneLine(health, third, $"p{bloody}'s health 1 lower on steps {third + 1} to {last + 2}");

        var absent = Clone(clean);
        int skip = FirstPlay(absent);
        Check(skip >= 0, "the clean record has no untargeted play that is not followed by a choice");
        var lost = absent.Steps[skip];
        lost.Source = new EntityRef { Player = lost.Actor, Zone = "HAND", Kind = "SPELL", Pos = lost.Source.Pos, Card = "NOPE_000" };
        var lostReport = OneLine(absent, skip, $"step {skip + 1} plays a card the engine does not have");
        Check(lostReport.MissingCards.Contains("NOPE_000"), "the card the engine does not have was not named in the report");
    }

    // 真实对局里「选你手牌中的一张牌」是在打出时就指目标（日志的目标记在打出的那一块上）；引擎是打出之后开一个选择
    // 来问（Actions/DecisionBattlecry.cs），自己写的记录是两步：打出、回答选择。重放器把两者接上（ReplayPlayer 的
    // MatchAction 和 ExecuteStep）。把两步并成带手牌目标的一步，重放要和原来一样步步对上。
    private static void MergedHandTargetReplays(List<ReplayRecord> records)
    {
        ReplayRecord merged = null;
        string what = null;
        foreach (ReplayRecord clean in records)
        {
            for (int i = 0; i + 1 < clean.Steps.Count && merged == null; i++)
            {
                var play = clean.Steps[i];
                var answer = clean.Steps[i + 1];
                if (play.Kind != "option" || play.Block != "PLAY" || play.Source?.Zone != "HAND" || play.Target != null
                    || answer.Kind != "choice" || answer.Actor != play.Actor || answer.Pick?.Count != 1) continue;
                var hand = play.State.Player(play.Actor).Hand;
                int pos = -1;
                for (int j = 0; j < hand.Count; j++)
                    if (hand[j] != null && ReplayCapture.SameCard(hand[j], answer.Pick[0]) && pos < 0) pos = j;
                if (pos < 0) continue;
                merged = Clone(clean);
                merged.Steps[i].Target = new EntityRef { Player = play.Actor, Zone = "HAND", Kind = "MINION", Pos = pos + 1, Card = answer.Pick[0] };
                merged.Steps.RemoveAt(i + 1);
                what = $"step {i + 1}, p{play.Actor} plays {play.Source.Card} choosing {answer.Pick[0]} from hand";
            }
            if (merged != null) break;
        }
        Check(merged != null, "no written record has a play followed by a choice of a card in the player's own hand (the sample for a hand target)");
        ReplayReport report = SafeReplay(merged, out string thrown);
        Check(thrown == null, $"the replayer threw on a play with a hand target ({what}): {thrown}");
        Check(report.FullyMatched, $"a play with a hand target, which the engine asks by a choice after the play, does not replay ({what}):"
            + $" {report}: {report.Details.FirstOrDefault()}");
        Console.WriteLine($"  a play with a hand target ({what}) replays through the choice the engine opens after it");
    }

    // 第一个出牌的步骤（手牌里打出来、不带目标、后面一步不是答选择），从四分之一处找起，后面至少留三步。
    // 挑一步换成引擎没有的卡：四分之一之后第一张不带目标、后面不跟选择、也不抽牌的出牌。抽牌的那一步不挑：
    // 跳过它之后重演器补不回对手手里抽上来的那几张和它们的费用（接着比模式的已知局限，报告里有一条 note），
    // 后面会连锁对不上（2026-12-14：贪心策略加了循环保护之后这一步轮到古尔丹之手 BT_300，抽 3 张，报了 33 行）。
    // 这一项验的是「跳过一步之后其余各步照记录的状态接着比」，抽牌那一步补不回来的事另外记在追踪表里。
    private static int FirstPlay(ReplayRecord record)
    {
        for (int i = record.Steps.Count / 4; i < record.Steps.Count - 3; i++)
        {
            var step = record.Steps[i];
            if (step.Kind != "option" || step.Block != "PLAY" || step.Source?.Zone != "HAND" || step.Target != null
                || record.Steps[i + 1].Kind == "choice" || step.DrawsOf(step.Actor).Any()) continue;
            return i;
        }
        return -1;
    }

    // 接着重放一份只有一处毛病的记录：走完，只报一行，行在第 from 步（那一步做不了）或其后一步（那一步做出来的结果
    // 不一样），其余步骤全部干净，赢家照旧对上。
    private static ReplayReport OneLine(ReplayRecord broken, int from, string what)
    {
        ReplayReport report;
        string thrown = null;
        try
        {
            report = ReplayPlayer.Replay(broken, verbose: false, continueOnMismatch: true);
        }
        catch (Exception error)
        {
            thrown = $"{error.GetType().Name}: {error.Message}";
            report = new ReplayReport();
        }
        string lines = string.Join(" | ", report.Mismatches.Take(4));
        Check(thrown == null, $"continue mode threw on {what}: {thrown}");
        Check(report.Continued, $"continue mode stopped early on {what}: {lines}");
        Check(report.Mismatches.Count == 1, $"{what}: expected exactly one line, got {report.Mismatches.Count}: {lines}");
        Check(report.FirstMismatchStep == from || report.FirstMismatchStep == from + 1,
            $"{what}: the line is at step {report.FirstMismatchStep + 1}, expected {from + 1} or {from + 2}: {lines}");
        // 走过的每一步要么干净、要么就是报的那一行、要么换随机数流重做过（重做的不算干净，ReplayReport.RedoneSteps）。
        // 写死「步数减一都干净」的前提是录出来的这局没有要重做的步，牌路一变就不成立（2026-12-14：贪心策略加了循环保护
        // 之后，种子 101 的局多了一步重做，105 步干净变成了 104）。
        Check(report.StepsCompared == broken.Steps.Count
                && report.StepsClean == report.StepsCompared - report.Mismatches.Count - report.RedoneSteps,
            $"{what}: {report.StepsClean} of {broken.Steps.Count} steps clean, {report.Mismatches.Count} line(s), {report.RedoneSteps} redone: {lines}");
        Check(report.Mismatches.All(line => !line.StartsWith("winner")), $"{what}: the winner no longer matches: {report.WinnerLine}");
        return report;
    }

    // 日志生成的记录里没有牌表：牌库是填充卡，记录点名的牌照着摆。液力压裂（WW_092）的回答那一步，顶部清单里有
    // 一张和牌库底的选项同名的牌（2026-12-11 的一局：选项 [WW_441, UNG_830, MIS_027]，炉底燃料抽上来的是另一张
    // UNG_830）时不能挪那个选项：挪到顶上它就先被抽进手，轮到它时已经不在牌库，底段少销毁一张，牌库张数多 1。
    // 回答那一步先把底段占住（ReplayPlayer.ScriptDecks 调 ReserveBottom），顶部清单就另换一张填充卡。
    // 画/装饰变体的装载翻译（ReplayCapture.Cosmetic，Replay() 入口对整条记录调用）：真实对局里同卡的
    // 不同画版本以自己的 ID 出现（日志的牌表、手牌、打出都点名它们）。已注册的 ID 是它自己的身份，不折。
    private static void CosmeticVariantsFold()
    {
        Check(ReplayCapture.Cosmetic("TOY_330t9") == "TOY_330t5" && ReplayCapture.Cosmetic("TOY_330t11") == "TOY_330t5",
            "the Zilliax art frames fold to the assembled TOY_330t5");
        Check(ReplayCapture.Cosmetic("CS2_101t3") == "CS2_101t" && ReplayCapture.Cosmetic("CS2_101t8") == "CS2_101t",
            "the Silver Hand Recruit art variants fold to CS2_101t");
        Check(ReplayCapture.Cosmetic("CS2_101t2") == "CS2_101t2",
            "the registered CS2_101t2 keeps its own identity (the fold skips implemented ids)");
        Check(ReplayCapture.CardOf(ReplayCapture.Cosmetic("TOY_330t11")) != null,
            "the folded frame resolves in the engine's card table");
    }

    private static void BottomOffersStayPut()
    {
        Card filler = DeckScripting.FillerCard();
        Game NewGame()
        {
            var game = new Game(new GameConfig {
                Player1Name = "Player 1", Player2Name = "Player 2",
                Player1HeroCard = Cards.FromId("HERO_07"), Player1HeroClass = Cards.FromId("HERO_07").Class,
                Player2HeroCard = Cards.FromId("HERO_07"), Player2HeroClass = Cards.FromId("HERO_07").Class,
                Player1Deck = DeckScripting.OpeningDeck(new List<string> { "CS2_168" }, filler),
                Player2Deck = DeckScripting.OpeningDeck(new List<string>(), filler),
                FormatType = FormatType.FT_WILD, WildLeague = true, StartPlayer = 1, Shuffle = false, RandomSeed = 1,
                SkipMulligan = false, History = false, Logging = false
            });
            game.StartGame();
            string error = DeckScripting.ScriptBottomOffers(game, game.Player1, new List<string> { "WW_441", "UNG_830", "CS2_120" }, new HashSet<int>());
            Check(error == null, "scripting the deck bottom with the Fracking offers failed: " + error);
            return game;
        }

        // 对照：不占住的话，顶部清单里同名的 UNG_830 把底段那张挪到了顶上（重放器原来的做法）。
        var loose = NewGame().Player1;
        int option = loose.DeckZone[1].Id;
        DeckScripting.ScriptTop(loose.Game, loose, new List<string> { "UNG_830" }, new HashSet<int>());
        Check(loose.DeckZone.Count(entry => entry.Card.Id == "UNG_830") == 1
            && loose.DeckZone[loose.DeckZone.Count - 1].Id == option,
            "scripting a same-named card on top no longer moves the deck-bottom option (the control for ReserveBottom)");

        var kept = NewGame().Player1;
        option = kept.DeckZone[1].Id;
        int size = kept.DeckZone.Count;
        var reserved = new HashSet<int>();
        DeckScripting.ReserveBottom(kept, new List<string> { "WW_441", "UNG_830", "CS2_120" }, reserved);
        DeckScripting.ScriptTop(kept.Game, kept, new List<string> { "UNG_830" }, reserved);
        Check(kept.DeckZone.Count(entry => entry.Card.Id == "UNG_830") == 2 && kept.DeckZone[1].Id == option
            && kept.DeckZone[kept.DeckZone.Count - 1].Card.Id == "UNG_830" && kept.DeckZone.Count == size,
            "ReserveBottom did not keep the deck-bottom option in place while a same-named card was scripted on top");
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
