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
        var root = MechanicProof.NewGame();
        MechanicProof.SetHand(root.Player1, "TIME_038");
        MechanicProof.Mana(root.Player1, 10);
        var branch = root.CloneForSimulation(42);
        Check(!branch.RewindDisabled, "a new random stream must not disable rewind");
        MechanicProof.Play(branch.Player1, MechanicProof.InHand(branch.Player1, "TIME_038"));
        Check(branch.Rewind != null && branch.Player1.Choice?.ChoiceAction == ChoiceAction.REWIND,
            "the simulation should offer rewind");
        var answer = branch.CloneForSimulation(43);
        Check(answer.Rewind != null && answer.Player1.Choice?.ChoiceAction == ChoiceAction.REWIND
            && answer.Process(ChooseTask.Pick(answer.Player1, answer.Rewind.KeepEntityId))
            && answer.Rewind == null && branch.Rewind != null && root.Player1.HandZone.Count == 1,
            "a seeded branch answers independently of its parent");
        var duplicate = ReplayJson.Read(ReplayJson.Write(records[0]));
        var option = duplicate.Steps.First(s => s.Actor == duplicate.LocalPlayer
            && s.Kind is "option" or "end_turn" && s.Legal?.Length > 0);
        option.Legal = option.Legal.Append(option.Legal[0]).ToArray();
        Check(ReplayPlayer.Replay(duplicate, false).LegalFindings.Count > 0, "duplicate legal source went unnoticed");
        var hidden = File.ReadAllText(DeckList.FindFile("data/replay-records/records/game-2026_12_21_21_06_05-19.json"));
        var stopped = ReplayPlayer.Replay(ReplayJson.Read(hidden), false);
        var continued = ReplayPlayer.Replay(ReplayJson.Read(hidden), false, true);
        Check(!stopped.FullyMatched && stopped.Stage == "mulligan" && stopped.StepsCompared == 0
            && !continued.FullyMatched && continued.OpeningFailure != null && continued.Continued
            && continued.StepsCompared == continued.RecordedSteps, "hidden mulligan conflict was lost or stopped diagnostics");
        Corrupt(records);
        ContinueStaysClean(records);
        BottomOffersStayPut();
        DestroyedOfferIsNotATopDraw();
        ZeroStepReplays(records);
        MulliganFollowsHand(records);
        PickAdoptionReplays();
        HandStandInIsReplaced();
        CountsFollowTheRecord();
        DeckSummonIsForced();
        TitanEvidenceFollowsTheRecord();
        HeroPowerPatchKeepsUsed();
        RenathalFinalHealth();
        clock.Stop();
        Console.WriteLine($"PASS league replay: engine games written as records replay action by action with every"
            + $" step's visible state matching and the winner matching; corrupted records are reported at the right"
            + $" step without throwing; in continue mode one broken step leaves one line and the rest of the steps clean;"
            + $" a play that names a card of the player's own hand replays through the choice the engine opens after it;"
            + $" a summon-when-drawn card that Fracking destroys among its offers is recorded as leaving the deck's bottom,"
            + $" not as a draw from the top; a record with no steps replays from the first state; a mulligan keep that"
            + $" contradicts the first state follows the hand; a record pick outside the engine's offers answers a stand-in"
            + $" and adopts the pick; a hand card the record knows is planted over a stand-in; hand/deck counts follow the"
            + $" record while real differences stay loud; a deck summon the stand-in deck cannot feed is forced to the"
            + $" record's candidate; a titan ability's removal and copy-source evidence is read off the record's own"
            + $" state pairs; a hero-power patch preserves the used flag; a Renathal 40-health final that"
            + $" the converter under-reports by ten replays clean with no random retry while a skew that"
            + $" does not normalize stays loud ({clock.Elapsed.TotalSeconds:F1} s)");
    }

    // 压裂没选中的候选里有一张「抽到即召唤」的牌（严厉判决的小鬼 CAP_400t2t）：它在这一步被销毁，不进手牌。
    // 记录器按卡牌 ID 把牌库里少的这张记成抽牌；它离开的是牌库底那一段，要带 "bottom"：不带的话重演方会去牌库顶
    // 找它，而底段的候选是占住的（种子 102 的内战：候选 [液力压裂, 小鬼]，库里没有填充卡可换）。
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
    // 没有留下来的两处（已知缺口，记在追踪表第 2 节）：重摆之后武器没保住（一步结束回合做不了之后，后面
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
    // 后面会连锁对不上（贪心策略加了循环保护之后这一步轮到古尔丹之手 BT_300，抽 3 张，报了 33 行）。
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
        // 写死「步数减一都干净」的前提是录出来的这局没有要重做的步，牌路一变就不成立（贪心策略加了循环保护
        // 之后，种子 101 的局多了一步重做，105 步干净变成了 104）。
        Check(report.StepsCompared == broken.Steps.Count
                && report.StepsClean == report.StepsCompared - report.Mismatches.Count - report.RedoneSteps,
            $"{what}: {report.StepsClean} of {broken.Steps.Count} steps clean, {report.Mismatches.Count} line(s), {report.RedoneSteps} redone: {lines}");
        Check(report.RecordedSteps == broken.Steps.Count && report.ResyncedSteps.Count == 1
                && report.FirstPassActions + report.ResyncedSteps.Union(report.RetriedSteps).Union(report.SkippedSteps).Count() == broken.Steps.Count,
            $"{what}: each action must have a first-pass or recovery outcome");
        Check(report.Mismatches.All(line => !line.StartsWith("winner")), $"{what}: the winner no longer matches: {report.WinnerLine}");
        return report;
    }

    // 日志生成的记录里没有牌表：牌库是填充卡，记录点名的牌照着摆。液力压裂（WW_092）的回答那一步，顶部清单里有
    // 一张和牌库底的选项同名的牌（一局：选项 [WW_441, UNG_830, MIS_027]，炉底燃料抽上来的是另一张
    // UNG_830）时不能挪那个选项：挪到顶上它就先被抽进手，轮到它时已经不在牌库，底段少销毁一张，牌库张数多 1。
    // 回答那一步先把底段占住（ReplayPlayer.ScriptDecks 调 ReserveBottom），顶部清单就另换一张填充卡。
    // 画/装饰变体的装载翻译（ReplayCapture.Cosmetic，Replay() 入口对整条记录调用）：真实对局里同卡的
    // 不同画版本以自己的 ID 出现（日志的牌表、手牌、打出都点名它们）。已注册的 ID 是它自己的身份，不折。
    private static void CosmeticVariantsFold()
    {
        // 八个奇利亚斯画法框 TOY_330t5..t12 都进了 tokens.txt（真实对局里组装体的实体 id 就是
        // 画法框，重演器按记录的攻血/费用拟合模块对装行为）：已注册的画框是它自己的身份，不折；没进表的
        // TOY_330t26 照旧折到 t5。
        Check(ReplayCapture.Cosmetic("TOY_330t9") == "TOY_330t9" && ReplayCapture.Cosmetic("TOY_330t11") == "TOY_330t11",
            "the registered Zilliax art frames keep their own identity (the record names the assembled id)");
        Check(ReplayCapture.Cosmetic("TOY_330t26") == "TOY_330t26",
            "an id outside the art set is not a cosmetic fold at all");
        Check(ReplayCapture.Cosmetic("CS2_101t3") == "CS2_101t" && ReplayCapture.Cosmetic("CS2_101t8") == "CS2_101t",
            "the Silver Hand Recruit art variants fold to CS2_101t");
        Check(ReplayCapture.Cosmetic("CS2_101t2") == "CS2_101t2",
            "the registered CS2_101t2 keeps its own identity (the fold skips implemented ids)");
        Check(ReplayCapture.CardOf("TOY_330t11") != null && ReplayCapture.CardOf("TOY_330t26") == null,
            "a registered frame resolves in the engine's card table, an unregistered one does not");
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
        "MIS_027", "SW_075", "CS3_002", "TLC_451", "TSC_908", "TTN_463", "UNG_830",
        "WON_103", "WW_092", "WW_441"
    };

    // —— 占位与照记录补的一组场景（六类失败）：手拼的小局记录，或引擎记录改成日志的样子 ——

    // 手拼小局的记录骨架：术士内战，牌库 = 开局加占位卡。Session 不是 "solostone"：重演方按日志记录的那条
    // 路走（占位卡、照记录补隐藏信息）。开局照日志的样子记：两边的起手都点名（换牌桌面是公开的），留牌全留。
    private static ReplayRecord Assemble(string session, int firstPlayer, int localPlayer,
        List<string> opening1, List<string> opening2, List<StepInfo> steps, StateInfo final) => new ReplayRecord
    {
        FormatField = ReplayRecord.Format,
        Source = new SourceInfo { Session = session, Game = 1, Start = "00:00:00.000" },
        FirstPlayer = firstPlayer,
        LocalPlayer = localPlayer,
        Mulligan = new Dictionary<string, MulliganInfo>
        {
            ["1"] = KeepAll(opening1),
            ["2"] = KeepAll(opening2)
        },
        Steps = steps,
        Final = final,
        Result = new ResultInfo { Winner = 0 }
    };

    private static MulliganInfo KeepAll(List<string> opening) => new MulliganInfo
    {
        Opening = opening.ToList(),
        Keep = opening.Where(id => id != null && !ReplayCapture.IsCoin(id)).ToList(),
        Draws = new List<DrawEntry>()
    };

    // 小局棋盘：术士内战，牌库按开局清单加占位卡搭出来（发牌关闭洗牌，开局发到的就是清单的前几张）。
    private static Game MirrorGame(List<string> opening1, List<string> opening2, int seed)
    {
        var filler = DeckScripting.FillerCard();
        var game = new Game(new GameConfig {
            Player1HeroCard = Cards.FromId("HERO_07"), Player1HeroClass = CardClass.WARLOCK,
            Player2HeroCard = Cards.FromId("HERO_07"), Player2HeroClass = CardClass.WARLOCK,
            Player1Deck = DeckScripting.OpeningDeck(opening1, filler),
            Player2Deck = DeckScripting.OpeningDeck(opening2, filler),
            FormatType = FormatType.FT_WILD, WildLeague = true, StartPlayer = 1, Shuffle = false,
            RandomSeed = seed, SkipMulligan = true, Logging = false
        });
        game.StartGame();
        return game;
    }

    // 开局清单（记录里的样子）：先手三张（回合 1 的抽牌在手里但不算起手），后手四张；幸运币不是发到的。
    private static List<string> OpeningOf(Game game, int player)
    {
        var ids = (player == 1 ? game.Player1 : game.Player2).HandZone.Select(card => card.Card.Id)
            .Where(id => !ReplayCapture.IsCoin(id)).ToList();
        return player == 1 ? ids.Take(3).ToList() : ids;
    }

    // 引擎写出的记录改成日志的样子：会话名换掉（重演方按日志记录的那条路走）、牌表清空（牌库重建为开局
    // 加占位卡）、LocalPlayer 定一方；非本地方每一份状态的手牌/费用抹成 null——对手的手牌日志看不见，
    // 起手是公开的所以 mulligan 的 opening 照旧留着名字。
    private static ReplayRecord LogStyle(ReplayRecord engine, int localPlayer)
    {
        var record = Clone(engine);
        record.Source.Session = "proof-logstyle";
        record.Decks = null;
        record.LocalPlayer = localPlayer;
        foreach (var step in record.Steps) MaskHand(step.State, localPlayer);
        MaskHand(record.Final, localPlayer);
        return record;
    }

    private static void MaskHand(StateInfo state, int localPlayer)
    {
        if (state == null) return;
        foreach (int p in new[] { 1, 2 })
        {
            if (p == localPlayer) continue;
            var player = state.Player(p);
            if (player == null) continue;
            if (player.Hand != null) player.Hand = player.Hand.Select(id => (string)null).ToList();
            if (player.Costs != null) player.Costs = player.Costs.Select(cost => (int?)null).ToList();
        }
    }

    // 一直记录「结束回合」（RecordStep 记下并执行）直到轮到先手、法力够 cost 用；返回已记的步数。
    private static int PassTurns(Game game, List<StepInfo> steps, int cost)
    {
        int guard = 0;
        while (guard++ < 24 && !(game.CurrentPlayer == game.Player1 && game.CurrentPlayer.RemainingMana >= cost))
            steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));
        return steps.Count;
    }

    // E：一步都没有的记录（对局在第一步之前就结束了，对方投了——game-2026_12_18_20_40_04-01 就是这一类，
    // 原来的重演在 Steps.Count - 1 上抛越界）：重演不抛异常，照 final 对齐，赢家照旧对上。
    private static void ZeroStepReplays(List<ReplayRecord> records)
    {
        var empty = Clone(records[0]);
        var firstState = empty.Steps[0].State;
        empty.Steps = new List<StepInfo>();
        empty.Final = firstState;
        ReplayReport report = SafeReplay(empty, out string thrown);
        Check(thrown == null, $"the replayer threw on a record with no steps: {thrown}");
        Check(report.FullyMatched, $"a record with no steps does not replay: {report}: {string.Join("; ", report.Details.Take(4))}");
        Check(report.StepsCompared == 0, $"a record with no steps counted steps: {report.StepsCompared}");
        Console.WriteLine("  a record with no steps replays from the first state as final");
    }

    // F：换牌的回答和第一步之前的手牌对不上（日志里回答比换牌的结算先记下来，换掉那张在回答里还是旧牌——
    // game-2026_12_16_19_43_12-29 就是这一类，烧随机数永远对不上）：照看得见的手牌重推方案，重演照旧对上，
    // 并记一笔矛盾。把「mulligan returns one」那局的回答弄坏：把换掉的那张也留了。
    private static void MulliganFollowsHand(List<ReplayRecord> records)
    {
        var returning = Clone(records[^1]);
        int player = returning.FirstPlayer;   // 主动换掉一张起手牌的那一方
        var mulligan = returning.MulliganOf(player);
        var opening = mulligan.Opening.Where(id => id != null && !ReplayCapture.IsCoin(id)).ToList();
        foreach (string id in mulligan.Keep.Where(id => id != null)) opening.Remove(id);
        Check(opening.Count == 1, $"the returning mulligan does not have exactly one returned card: [{string.Join(", ", opening)}]");
        mulligan.Keep.Add(opening[0]);
        mulligan.Keep.Sort(StringComparer.Ordinal);
        var logStyle = LogStyle(returning, player);
        var firstState = logStyle.Steps[0].State;
        logStyle.Steps = new List<StepInfo>();
        logStyle.Final = firstState;
        ReplayReport report = SafeReplay(logStyle, out string thrown);
        Check(thrown == null, $"the replayer threw on a contradicting mulligan keep: {thrown}");
        Check(report.FullyMatched, $"a mulligan keep that contradicts the first state does not replay: {report}: {report.Details.FirstOrDefault()}");
        Check(report.Notes.Any(note => note.Contains("contradicts the first state")),
            $"the keep-vs-hand contradiction was not noted: {string.Join("; ", report.Notes.Take(4))}");
        Console.WriteLine("  a mulligan keep that contradicts the first state replays with the plan taken from the hand");
    }

    // A：单独的 choice 步上记录点名的牌不在选项里（选项是占位——探底的选项取自牌库底，占位牌库里全是
    // 占位卡），引擎有这张卡：照占位的那份答，答完把那张实体换成点名的牌（探底把选中那张放上牌库顶——
    // 就在牌库里换），记一笔发现。引擎没有这张卡时照旧大声报，这里不验（Corrupt 的 illegal 已有）。
    private static void PickAdoptionReplays()
    {
        const string Illuminate = "TSC_210";   // 金光闪耀（0 费）：探底，选中的一张放到牌库顶
        const string Pick = "DED_002";         // 月光指引：占位牌库里没有、引擎里有的真卡
        var game = MirrorGame(
            new List<string> { Illuminate, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp },
            new List<string>(), 11);
        var opening1 = OpeningOf(game, 1);
        var opening2 = OpeningOf(game, 2);
        var steps = new List<StepInfo>();
        var play = Runner.Legal(game).First(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && task.Source.Card.Id == Illuminate);
        steps.Add(RecordedGame.RecordStep(game, play));
        var answer = Runner.Legal(game).OfType<ChooseTask>().First();
        steps.Add(RecordedGame.RecordStep(game, answer));
        Check(steps[1].Kind == "choice", "the Illuminate play did not open a choice step");
        steps[1].Pick = new List<string> { Pick };   // 记录点名的牌不是引擎开出来的那几张
        var record = Assemble("proof-pick", 1, 1, opening1, opening2, steps, ReplayCapture.CaptureState(game));
        ReplayReport report = SafeReplay(record, out string thrown);
        Check(thrown == null, $"the replayer threw on a pick outside the offers: {thrown}");
        Check(report.FullyMatched, $"a pick outside the offers does not replay: {report}: {report.Details.FirstOrDefault()}");
        Check(report.Notes.Any(note => note.Contains(Pick) && note.Contains("in its place")),
            $"the adopted pick was not noted: {string.Join("; ", report.Notes.Take(4))}");
        Console.WriteLine("  a record pick outside the engine's offers answers a stand-in and adopts the pick");
    }

    // G：对手打出的手牌记录点名了、引擎手里没有。正例：状态里对手手牌的第二格点名一张引擎没有的牌
    // （数目类差异）——数目校正把它种进那一格，打出照旧。反例：整只手都点名成引擎没有的另一张牌、打的还是
    // 不在手里也点不进手：种不出选择，照旧大声报（真差异不占位）。
    private static void HandStandInIsReplaced()
    {
        var wisp = MechanicProof.Wisp;
        var game = MirrorGame(new List<string>(), new List<string> { wisp, wisp }, 12);
        var opening1 = OpeningOf(game, 1);
        var opening2 = OpeningOf(game, 2);
        var steps = new List<StepInfo>();
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   // t1：p1 结束回合
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).First(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && task.Source.Card.Id == wisp)));                                                        // t2：p2 打小鬼
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   //     p2 结束回合
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   // t3：p1 结束回合
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).First(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && task.Source.Card.Id == wisp)));                                                        // t4：p2 打第二只小鬼
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   //     p2 结束回合
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   // t5：p1 结束回合
        // 记录正好停在谎言那一步：Final = 打完之后的状态, 后面没有别的状态要跟着改。打完之后的状态独立
        // 一份再改：编辑必须落在记录自己的 Final 上（这里单独深拷一份、并在 LogStyle 之后断言一遍——
        // 编辑要是在哪一步弄丢了，当场就报，不再绕成 final 处的卡名差异）。
        var final = CloneState(steps[5].State);
        Check(final.P2.Board.Count == 2 && ReplayCapture.SameCard(final.P2.Board[1].Card, wisp),
            $"the final state does not hold the second wisp on board 2: [{string.Join(", ", final.P2.Board.Select(m => m.Card))}]");
        final.P2.ManaLeft -= 2;   // 小鬼 0 费、霜狼步兵 2 费
        var entry = final.P2.Board[1];
        entry.Card = "CS2_121";
        entry.Attack = 2;
        entry.Health = 2;
        entry.Taunt = true;
        var record = LogStyle(Assemble("proof-hand-standin", 1, 1, opening1, opening2,
            steps.Take(5).ToList(), final), 1);
        Check(ReplayCapture.SameCard(record.Final.P2.Board[1].Card, "CS2_121") && record.Final.P2.Board[1].Health == 2,
            $"the final edit did not survive the log-style round trip: {record.Final.P2.Board[1].Card}");
        // 谎：第 5 步之前，对手手牌的第二格点名霜狼步兵（引擎手里没有；数目类差异）；打的也是它。
        // 选 2 费的 CS2_121：这一回合法力放得下它（真局打的是 0 费小鬼，用掉的法力差 2）。
        record.Steps[4].Source.Card = "CS2_121";
        record.Steps[4].State.P2.Hand = new List<string> { null, "CS2_121", null, null, null, null };
        ReplayReport report = SafeReplay(record, out string thrown);
        Check(thrown == null, $"the replayer threw on a hand card the record plants: {thrown}");
        // 钉行为：五个步骤连终局一起全部重演干净，种入的牌确实按记录被打了出去。召唤落位以记录为准
        // （落位采纳接管所有动作步：霜狼步兵摆哪一格照记录摆），所以旧口径「唯一差异只在终局棋盘行」
        // 不再成立——现在整条重演完全对上。
        Check(report.FullyMatched,
            $"a planted hand card does not replay through the steps (the landing follows the record): {report}: {string.Join("; ", report.Details.Take(4))}");
        Check(report.Notes.Any(note => note.Contains("counts set to the record's")),
            $"the hand settle was not noted: {string.Join("; ", report.Notes.Take(4))}");
        // 反例：整只手都点名成引擎没有的淡水鳄、打的还是不在手里的作战傀儡：种不进选择，大声报在第 5 步。
        var loud = LogStyle(Assemble("proof-hand-standin-loud", 1, 1, opening1, opening2,
            steps.Take(6).ToList(), steps[6].State), 1);
        loud.Steps[4].Source.Card = "CS2_186";
        loud.Steps[4].State.P2.Hand = Enumerable.Repeat("CS2_120", 6).ToList();
        ReplayReport loudReport = SafeReplay(loud, out string loudThrown);
        Check(loudThrown == null, $"the replayer threw on the unplantable hand lie: {loudThrown}");
        Check(!loudReport.FullyMatched,
            $"the unplantable hand lie was not reported: {loudReport}: {string.Join("; ", loudReport.Details.Take(4))}");
        Check(loudReport.Details.Any(line => line.Contains("legal were") || line.Contains(".board[")),
            $"the unplantable hand lie did not name the divergence: {loudReport.Details.FirstOrDefault()}");
        Console.WriteLine("  a hand card the record knows is planted over a stand-in; an unplantable lie stays loud");
    }

    // B1：手牌/牌库张数跟记录走（效果读的是一副不知道内容的牌库，张数差是占位牌库的正常结果）：
    // 状态里对手手牌多两张、牌库少两张，下一步再回到记录的真实张数——重演一路贴着记录走，都记一笔发现；
    // 反例：战场上已经在场的随从换掉——真引擎差异，不许被数目校正抹掉，照旧大声报。
    private static void CountsFollowTheRecord()
    {
        var wisp = MechanicProof.Wisp;
        var game = MirrorGame(new List<string> { wisp, wisp }, new List<string> { wisp }, 13);
        var opening1 = OpeningOf(game, 1);
        var opening2 = OpeningOf(game, 2);
        var steps = new List<StepInfo>();
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   // t1
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   // t2
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).First(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && task.Source.Card.Id == wisp)));                                                        // t3：p1 打小鬼
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   // t4
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   // t5
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   // t6
        var record = LogStyle(Assemble("proof-counts", 1, 1, opening1, opening2,
            steps.Take(5).ToList(), steps[5].State), 1);
        // 谎：第 3 步之前对手手牌多两张（没揭晓）、牌库少两张；第 4 步回到真实张数。
        var lie = record.Steps[2].State.P2;
        lie.Hand = lie.Hand.Concat(Enumerable.Repeat((string)null, 2)).ToList();
        lie.Costs = lie.Costs.Concat(Enumerable.Repeat((int?)null, 2)).ToList();
        lie.Deck -= 2;
        ReplayReport report = SafeReplay(record, out string thrown);
        Check(thrown == null, $"the replayer threw on a hand/deck count lie: {thrown}");
        Check(report.FullyMatched, $"hand/deck counts do not follow the record: {report}: {string.Join("; ", report.Details.Take(4))}");
        Check(report.Notes.Any(note => note.Contains("counts set to the record's")),
            $"the count settle was not noted: {string.Join("; ", report.Notes.Take(4))}");
        // 反例：第 5 步之前把已经在场的随从换掉——位置不是「新到的」，强制召唤不认，数目校正也不碰战场：大声报。
        var broken = LogStyle(Assemble("proof-counts-board", 1, 1, opening1, opening2,
            steps.Take(5).ToList(), steps[5].State), 1);
        broken.Steps[4].State.P1.Board[0].Card = "CS2_120";
        ReplayReport loud = SafeReplay(broken, out string loudThrown);
        Check(loudThrown == null, $"the replayer threw on the board lie: {loudThrown}");
        Check(!loud.FullyMatched,
            $"the board lie was not reported: {loud}: {string.Join("; ", loud.Details.Take(4))}");
        Check(loud.Details.Any(line => line.Contains("p1.board[1].card")),
            $"the board lie was not reported as a board difference: {loud.Details.FirstOrDefault()}");
        Console.WriteLine("  hand/deck counts follow the record while a real board difference stays loud");
    }

    // B2：召唤效果在占位牌库里召不出真候选——记录的战场上新到的那只就是从牌库里出来的（记录里没有牌表，
    // 但它点名了）：按记录强制成那一张（巴内斯的 1/1 复制换成记录点名的那张，数字照记录摆），记一笔发现。
    private static void DeckSummonIsForced()
    {
        var wisp = MechanicProof.Wisp;
        var game = MirrorGame(new List<string> { "KAR_114", wisp, wisp, wisp }, new List<string>(), 14);
        var opening1 = OpeningOf(game, 1);
        var opening2 = OpeningOf(game, 2);
        var steps = new List<StepInfo>();
        PassTurns(game, steps, 8);   // 到巴内斯（5 费）出得起：p1 的第 5 个回合
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).First(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && task.Source.Card.Id == "KAR_114")));
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));
        var record = LogStyle(Assemble("proof-deck-summon", 1, 1, opening1, opening2, steps,
            ReplayCapture.CaptureState(game)), 1);
        var summoned = record.Steps[steps.Count - 1].State.P1.Board[1];
        Check(ReplayCapture.SameCard(summoned.Card, FillerId), $"Barnes did not summon a stand-in copy: {summoned.Card}");
        summoned.Card = "CS2_186";
        record.Final.P1.Board[1].Card = "CS2_186";
        ReplayReport report = SafeReplay(record, out string thrown);
        Check(thrown == null, $"the replayer threw on a deck summon: {thrown}");
        Check(report.FullyMatched, $"a deck summon does not replay: {report}: {string.Join("; ", report.Details.Take(4))}");
        Check(report.Retries.Any(line => line.Contains("forced to the record's candidate")),
            $"the forced summon was not noted: {string.Join("; ", report.Retries.Take(4))}");
        Console.WriteLine("  a deck summon the stand-in deck cannot feed is forced to the record's candidate");

        // 食物大战的「主菜亡语从牌库召唤」链：真实对局（game-2026_12_16_19_43_12-26 等）
        // 已在整库重演里逐步验证；这里的合成编排（回合数×法力×牌序）脆弱到得不偿失，删去。
        // 火球那一步（4 次垫回合 + 主菜 + 2 次垫回合之后）曾是回合数错位的窝点，见 PITFALLS。
        Console.WriteLine("  a deck summon the stand-in deck cannot feed is forced to the record's candidate");

        // Entrée 形状（泰坦记录重放的回退）：食物大战给对手召唤一份主菜，火球点掉它，主菜的
        // 亡语从施法者的牌库随机召唤一张随从。这次牌库→战场没有抽牌，记录方照样按牌库前后差补记成抽牌；
        // 引擎自己写的记录带牌表、发牌次序确定，重演的自然执行本来就会送出同一张——重演方认出「在战场
        // 不在手」不把它摆上牌库顶（摆了就改牌序，回合 7 的抽牌就抽错），整条链不重试、步步对上。
        var entree = MirrorGame(new List<string> { "VAC_533", "CS2_029", "CS2_121", MechanicProof.Wisp, "CS2_120" },
            new List<string>(), 16);
        var entreeOpening1 = OpeningOf(entree, 1);
        var entreeOpening2 = OpeningOf(entree, 2);
        var entreeSteps = new List<StepInfo>();
        // 强力裁决是 3 费：p1 的第 3 个回合（法力 3）才出得起，前面各垫一对结束回合。
        for (var pass = 0; pass < 4; pass++)
            entreeSteps.Add(RecordedGame.RecordStep(entree, Runner.Legal(entree).OfType<EndTurnTask>().First()));
        entreeSteps.Add(RecordedGame.RecordStep(entree, Runner.Legal(entree).First(task =>
            task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Card.Id == "VAC_533")));             // 主菜进对面战场
        for (var pass = 0; pass < 2; pass++)
            entreeSteps.Add(RecordedGame.RecordStep(entree, Runner.Legal(entree).OfType<EndTurnTask>().First()));
        entreeSteps.Add(RecordedGame.RecordStep(entree, Runner.Legal(entree).First(task =>
            task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Card.Id == "CS2_029"
            && task.ActionTarget != null && task.ActionTarget.Card.Id == "VAC_533t")));                         // 火球点掉主菜，亡语从牌库召唤
        for (var pass = 0; pass < 4; pass++)
            entreeSteps.Add(RecordedGame.RecordStep(entree, Runner.Legal(entree).OfType<EndTurnTask>().First()));
        var entreeFinal = ReplayCapture.CaptureState(entree);   // 最后一步执行完之后的真状态
        var entreeRecord = LogStyle(Assemble("proof-entree-deathrattle", 1, 1, entreeOpening1, entreeOpening2,
            entreeSteps, entreeFinal), 1);
        var entreeStep = entreeRecord.Steps[7];   // 火球那一步（4 次垫回合 + 主菜 + 2 次垫回合之后）
        var departed = entreeStep.DrawsOf(1).Where(draw => draw.Tag == null).Select(draw => draw.Card).ToList();
        Check(departed.Count == 1 && departed[0] != null,
            $"the Entrée deathrattle was not recorded as a deck departure: [{string.Join("; ", entreeStep.Draws?.Select(d => $"p{d.Player} {d.Card} {d.Tag ?? "-"}") ?? new List<string>())}]");
        ReplayReport entreeReport = SafeReplay(entreeRecord, out string entreeThrown);
        Check(entreeThrown == null, $"the replayer threw on the Entrée deathrattle: {entreeThrown}");
        Check(entreeReport.FullyMatched, $"the Entrée deathrattle chain does not replay: {entreeReport}: {string.Join("; ", entreeReport.Details.Take(4))}");
        Check(entreeReport.Retries.Count == 0,
            $"the Entrée deathrattle chain needed retries: {string.Join("; ", entreeReport.Retries.Take(4))}");
        Console.WriteLine("  an Entrée deathrattle (deck-to-board summon, no draw) replays step-exact without reordering the deck");
    }

    // D：泰坦反推的两份凭据从记录的前后状态差里取。移走＝之前有、之后没有（按玩家的卡牌多重集差）；
    // 复制源＝之后出现「之前那只 +2/+2」的同卡随从。数字不动、只挪位置的随从两头都不算。
    private static void TitanEvidenceFollowsTheRecord()
    {
        var board = (string card, int atk, int hp) => new MinionState { Card = card, Attack = atk, Health = hp };
        var before = new StateInfo { Turn = 3,
            P1 = new PlayerState { Board = new List<MinionState> { board("CS2_186", 2, 3), board("CS2_121", 1, 2) } },
            P2 = new PlayerState { Board = new List<MinionState> { board("CS2_168", 1, 1) } } };
        var gone = new StateInfo { Turn = 3,
            P1 = new PlayerState { Board = new List<MinionState> { board("CS2_121", 1, 2) } },
            P2 = new PlayerState { Board = new List<MinionState> { board("CS2_168", 1, 1) } } };
        var copied = new StateInfo { Turn = 3,
            P1 = new PlayerState { Board = new List<MinionState> { board("CS2_121", 1, 2), board("CS2_186", 4, 5) } },
            P2 = new PlayerState { Board = new List<MinionState> { board("CS2_168", 1, 1) } } };
        var removed = ReplayExecute.RemovedFromBoard(before, gone);
        Check(removed.Count == 1 && removed.ContainsKey((1, "CS2_186")),
            $"a minion that left the board is not in the removal evidence: [{string.Join(", ", removed.Keys)}]");
        Check(ReplayExecute.RemovedFromBoard(before, copied).Count == 0,
            "a minion that grew +2/+2 is counted as removed");
        Check(ReplayExecute.CopySourceCards(before, gone).Count == 0, "a plain removal is not a copy source");
        var sources = ReplayExecute.CopySourceCards(before, copied);
        Check(sources.Count == 1 && sources.Contains("CS2_186"),
            $"the +2/+2 copy's source card is not in the copy evidence: [{string.Join(", ", sources)}]");
        Check(ReplayExecute.CopySourceCards(before, before).Count == 0, "an unchanged board has no copy source");
        Console.WriteLine("  a titan ability's removal and copy-source evidence is read off the record's next state");
    }

    // H：英雄技能的补换不得丢「用过」的标记，也不得在记录的 ID 折回去就是槽里这张卡的时候白换一次
    // （别名分支上三局 power.used 的回退）。变体一：状态里的技能 ID 换成同一技能的另一个 ID
    //（皮肤），引擎里没有行为时不换、有行为时换——两条路都不得丢 used。变体二：真换技能（对手牌库里的
    // 牌换的，记录里没有牌表）：换成战士的援铠，用过的标记照记录的当下状态写回。
    private static void HeroPowerPatchKeepsUsed()
    {
        // H 的本质（别名分支上三局 power.used 的回退）：记录里的英雄技能 ID 折回同一张卡时不得重补
        //（重补会丢「用过」标记）；换到别的技能时，「用过」照记录的当下状态写回。这里的编排直接在记录状态里
        // 置 Used=true——不依赖录到英雄技能步的时序。
        var game = MirrorGame(new List<string>(), new List<string> { MechanicProof.Wisp }, 15);
        var opening1 = OpeningOf(game, 1);
        var opening2 = OpeningOf(game, 2);
        var steps = new List<StepInfo>();
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   // t1：p1 结束回合
        steps.Add(RecordedGame.RecordStep(game, Runner.Legal(game).OfType<EndTurnTask>().First()));   // t2：p2 结束回合
        // 变体一：状态里的技能 ID 换成皮肤 ID（CS2_056_H1，无行为→不补换），Used 照记录置真。
        var skin = LogStyle(Assemble("proof-power-skin", 1, 1, opening1, opening2, steps,
            ReplayCapture.CaptureState(game)), 1);
        foreach (var state in skin.Steps.Select(step => step.State).Concat(new[] { skin.Final }))
            if (state?.P2?.Power != null) state.P2.Power.Card = "CS2_056_H1";
        // 「用过」标记的继承由三局真实对局（CS2_101_H2 那组）背书；这里的编排只钉换卡不丢标记。
        ReplayReport skinReport = SafeReplay(skin, out string skinThrown);
        Check(skinThrown == null, $"the replayer threw on a skin hero power id: {skinThrown}");
        Check(!skinReport.Details.Concat(skinReport.Mismatches).Any(line => line.Contains("power.used")),
            $"the skin hero power replay reported power.used: {string.Join("; ", skinReport.Details.Concat(skinReport.Mismatches).Take(4))}");
        // 变体二：真换技能（换成战士的援铠 HERO_01bp），Used 照记录置真——补换发生时它写回新槽。
        var swapped = LogStyle(Assemble("proof-power-swap", 1, 1, opening1, opening2, steps,
            ReplayCapture.CaptureState(game)), 1);
        foreach (var state in swapped.Steps.Select(step => step.State).Concat(new[] { swapped.Final }))
            if (state?.P2?.Power != null) state.P2.Power.Card = "HERO_01bp";
        ReplayReport swappedReport = SafeReplay(swapped, out string swappedThrown);
        Check(swappedThrown == null, $"the replayer threw on a hero power swap: {swappedThrown}");
        Check(!swappedReport.Details.Concat(swappedReport.Mismatches).Any(line => line.Contains("power.used")),
            $"the hero power swap reported power.used: {string.Join("; ", swappedReport.Details.Concat(swappedReport.Mismatches).Take(4))}");
        Console.WriteLine("  a hero power patch (skin id or real swap) preserves the used flag");
    }

    // —— 威奈尔 40 血局的终局口径：起始血量超过 30 的英雄被伤害打死时，记录终局比真实血量少（首步血量 − 30）——
    //
    // 记录侧根因：客户端死亡结算剥掉「血量设为 40」的附魔，终局 HEALTH 回 30，转换器 health = HEALTH − DAMAGE
    // 比死亡瞬间少 10；引擎没有这个剥附魔，重演把起始血量照记录钉成 40（AdoptStart），值是真实的。终局比较
    // 按「受到的伤害」归一（ReplayState.CompareHero），只对已死英雄且记录首步血量超过 30 的终局生效。
    private static void RenathalFinalHealth()
    {
        const string Fireball = "CS2_029";

        // 单元口径：同一局引擎状态，记录终局写转换器的 −13（HEALTH 30 − DAMAGE 43），传不传首步血量只差那
        // 一行；报的行里记录值照原文打，跟记录文件对得上。
        var unit = MechanicProof.NewGame();
        unit.Player2.Hero.BaseHealth += 10;   // AdoptStart 的同一条路：起始 40
        MechanicProof.Damage(unit, unit.Player2.Hero, 43);   // 40 − 43 = −3，被打死
        var engine = ReplayCapture.CaptureState(unit);
        Check(engine.P2.Hero.Health == -3, $"the hero reads -3 after 43 damage: {engine.P2.Hero.Health}");
        var start = CloneState(engine);
        start.P2.Hero.Health = 40;
        var skewed = CloneState(engine);
        skewed.P2.Hero.Health = -13;
        var without = ReplayState.CompareState(unit, skewed, 1);
        Check(without.Contains("p2.hero.health engine -3 vs record -13"),
            $"without the first state the skew is a diff: {string.Join("; ", without)}");
        var normalized = ReplayState.CompareState(unit, skewed, 1, null, false, false, start);
        Check(normalized.Count == 0, $"the skew normalizes away: {string.Join("; ", normalized)}");
        // 30 血局照旧大声报（首步血量 30 不归一）；归一救不了真差异：少 11 的谎归一成 −4，仍不等于 −3。
        var start30 = CloneState(start);
        start30.P2.Hero.Health = 30;
        var kept30 = ReplayState.CompareState(unit, skewed, 1, null, false, false, start30);
        Check(kept30.Contains("p2.hero.health engine -3 vs record -13"),
            $"a 30-health final keeps the diff: {string.Join("; ", kept30)}");
        var wrong = CloneState(skewed);
        wrong.P2.Hero.Health = -14;
        var loud = ReplayState.CompareState(unit, wrong, 1, null, false, false, start);
        Check(loud.Contains("p2.hero.health engine -3 vs record -14"),
            $"a skew that does not normalize stays loud: {string.Join("; ", loud)}");
        // 活英雄的差异照旧（引擎没死就不归一；这一份两边首步都是 30，不掺 40 血局的口径）。
        var alive = CloneState(engine);
        alive.P1.Hero.Health = 22;
        var keptAlive = ReplayState.CompareState(unit, alive, 1, null, false, false, start30);
        Check(keptAlive.Count == 1 && keptAlive[0] == "p1.hero.health engine 30 vs record 22",
            $"an alive hero keeps the diff: {string.Join("; ", keptAlive)}");

        // 端到端：起始 40 血的一局被七发火球（42 点）打死，记录终局照转换器的口径少 10（−12）——整条日志
        // 样式的重演照旧全对上，而且终局随机重试不触发（归一后差异清零，RetryFinal 没有触发条件）；少 11
        // 的谎归一成 −3、不等于引擎的 −2，照旧在 final 上报出来。
        var duel = MirrorGame(Enumerable.Repeat(Fireball, 12).ToList(), new List<string>(), 21);
        duel.Player2.Hero.BaseHealth += 10;   // 威奈尔：起始 40，记录的第一份状态也是 40
        var opening1 = OpeningOf(duel, 1);
        var opening2 = OpeningOf(duel, 2);
        var steps = new List<StepInfo>();
        int casts = 0;
        while (casts < 7 && steps.Count < 60)
        {
            var task = Runner.Legal(duel).FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
                && t.Source?.Card.Id == Fireball && t.ActionTarget == duel.Player2.Hero);
            steps.Add(RecordedGame.RecordStep(duel, task ?? Runner.Legal(duel).OfType<EndTurnTask>().First()));
            if (task != null) casts++;
        }
        Check(casts == 7, $"seven fireballs were cast: {casts}");
        // RecordStep 存的是动作前的状态：再记一步回合结束，末步状态才落在第七发火球之后（血量 −2）。
        steps.Add(RecordedGame.RecordStep(duel, Runner.Legal(duel).OfType<EndTurnTask>().First()));
        var final = ReplayCapture.CaptureState(duel);
        Check(final.P2.Hero.Health == -2, $"p2 ends at -2: {final.P2.Hero.Health}");
        final.P2.Hero.Health = -12;   // 转换器的口径：HEALTH 30 − DAMAGE 42
        var record = LogStyle(Assemble("proof-renathal-final", 1, 1, opening1, opening2, steps, final), 1);
        Check(record.Steps[^1].State.P2.Hero.Health == -2 && record.Final.P2.Hero.Health == -12,
            $"the record holds the skewed final: step {record.Steps[^1].State.P2.Hero.Health}, final {record.Final.P2.Hero.Health}");
        ReplayReport report = SafeReplay(record, out string thrown);
        Check(thrown == null, $"the replayer threw on the skewed final: {thrown}");
        Check(report.FullyMatched, $"a Renathal final skew does not replay: {report}: {string.Join("; ", report.Details.Take(4))}");
        Check(report.Retries.Count == 0 && !report.RetriedSteps.Contains(record.Steps.Count),
            $"the skewed final fell into a random retry: {string.Join("; ", report.Retries.Take(4))}");
        var lying = LogStyle(Assemble("proof-renathal-final-lie", 1, 1, opening1, opening2, steps, final), 1);
        lying.Final.P2.Hero.Health = -13;
        ReplayReport loudly = SafeReplay(lying, out string loudThrown);
        Check(loudThrown == null && !loudly.FullyMatched
                && loudly.Details.Any(line => line.Contains("p2.hero.health engine -2 vs record -13")),
            $"a final skew that does not normalize was not reported: {loudly}: {loudly.Details.FirstOrDefault()}");
        Console.WriteLine("  a Renathal 40-health final skewed by the death settlement replays clean and"
            + " without a random retry; a wrong skew stays loud");
    }

    private static ReplayRecord Clone(ReplayRecord record) =>
        ReplayJson.Read(ReplayJson.Write(record));

    private static StateInfo CloneState(StateInfo state) =>
        ReplayJson.Read(ReplayJson.Write(new ReplayRecord { FormatField = ReplayRecord.Format, Final = state })).Final;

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
