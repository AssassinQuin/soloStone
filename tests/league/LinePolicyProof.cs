using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 野猪术的线策略（sim/league/BoarlockLinePolicy.cs）：换牌照攻略的留牌率，只弃恩佐斯，恐龙统领当回合下、当回合死，
// 恩佐斯的循环（大军拉回、操纵打绵羊）走到出剑为止，线上没有规则的局面交给贪心。钉的是策略挑的动作，不是引擎的行为
// （引擎那一半在 league-boarlock-line 和 league-boarlock-sword-loop）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
// 牌：BE_017 恩佐斯，梦境之末、UNG_830 残暴的恐龙统领、GVG_076 自爆绵羊、SW_075 艾尔文野猪、SW_075t 锯齿符文剑、
// LOOT_017 黑暗契约、CATA_490 魔眼秘术师、WW_441 锅炉燃料。
internal static class LinePolicyProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string Nzoth = "BE_017", Sheep = "GVG_076", Boar = "SW_075", Sword = "SW_075t", Dinomancer = "UNG_830";
    private const string DarkPact = "LOOT_017", Wavefinder = "CATA_490", Fuel = "WW_441";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static void Die(Minion minion)
    {
        minion.ToBeDestroyed = true;
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    private static void Discard(Controller player, string id) => Generic.DiscardBlock(player, MechanicProof.InHand(player, id));

    private static string Chosen(Game game, PlayerTask task) =>
        task is ChooseTask pick && pick.Choices.Count == 1 && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable entity) ? entity.Card.Id : null;

    [GroupProof("league-boarlock-line-policy")]
    internal static void Run()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        var others = new List<DeckList>();
        foreach (string part in new[] { "Warrior", "Mage" })
        {
            DeckList deck = decks.FirstOrDefault(candidate => candidate.Id != boarlock.Id && candidate.Archetype.Contains(part, StringComparison.OrdinalIgnoreCase)
                && candidate.Cards.All(card => card.Implemented));
            if (deck != null) others.Add(deck);
        }
        Check(others.Count == 2, "the meta file has implemented lists of two other archetypes to play against");
        MulliganKeepsTheLine(boarlock, others[0]);
        TheLoopFromASetupState();
        TheSetupFromHand();
        ItDiscardsTheOldGodFirst();
        (int[] phases, int swords, int arrived, int games, int unfinished) = RealGames(boarlock, others);
        Check(phases[BoarlockLinePolicy.PhaseSetup] >= 1 && phases[BoarlockLinePolicy.PhaseLoop] >= 1 && phases[BoarlockLinePolicy.PhaseDiscard] >= 1,
            $"in real games the line policy reaches the setup, the loop and a discard choice: setup {phases[BoarlockLinePolicy.PhaseSetup]},"
            + $" loop {phases[BoarlockLinePolicy.PhaseLoop]}, discard {phases[BoarlockLinePolicy.PhaseDiscard]}");
        Console.WriteLine($"PASS league boarlock line policy: the mulligan keeps the guide's cards, the discard choice takes the Old God first and a spell"
            + $" before any other minion, the setup plays the Dinomancer and kills it the same turn, the loop runs from a set-up state to the Sword"
            + $" and stops there, and every decision it names is legal; in {games} real games against greedy ({unfinished} not finished):"
            + $" setup {phases[BoarlockLinePolicy.PhaseSetup]}, loop {phases[BoarlockLinePolicy.PhaseLoop]}, discard {phases[BoarlockLinePolicy.PhaseDiscard]},"
            + $" feed {phases[BoarlockLinePolicy.PhaseFeed]} decisions; BE_017 reached the board in {arrived} games, the Sword in {swords}");
    }

    // 换牌：该留的都留、其余都换。野猪术在一号位。
    private static void MulliganKeepsTheLine(DeckList boarlock, DeckList other)
    {
        var line = new BoarlockLinePolicy(new GreedyPolicy(1));
        var greedy = new GreedyPolicy(3);
        var game = Runner.NewGame(new GameSpec(boarlock, other, 7, 1));
        int judged = 0;
        while (game.Step == Step.BEGIN_MULLIGAN && judged < 4)
        {
            List<PlayerTask> legal = Runner.Legal(game);
            Controller mulligan = legal[0].Controller;
            if (mulligan != game.Player1)
            {
                Runner.Act(game, greedy.Choose(game, mulligan, legal));
                continue;
            }
            (PlayerTask task, int phase) = line.Judge(game, mulligan, legal);
            Check(phase == BoarlockLinePolicy.PhaseMulligan && legal.Contains(task) && task is ChooseTask, "the mulligan decision is a legal keep list with the mulligan phase");
            var kept = (ChooseTask)task;
            Check(mulligan.Choice.Choices.Count >= 3, "the Boarlock seat was dealt at least three cards");
            foreach (int id in mulligan.Choice.Choices)
            {
                string card = game.IdEntityDic.TryGetValue(id, out IPlayable dealt) ? dealt.Card.Id : null;
                Check(kept.Choices.Contains(id) == BoarlockLinePolicy.Keeps(card), $"{card} is kept exactly when the line keeps it");
            }
            judged++;
            Runner.Act(game, task);
        }
        Check(judged == 1 && game.Step != Step.BEGIN_MULLIGAN, "the Boarlock seat judged one mulligan and the game went on");
    }

    // 摆出循环前的局面（弃掉的恩佐斯被恐龙统领拉回来了，两只野猪和一只绵羊死过），交给线策略打到结束：
    // 它激活恩佐斯、选大军、选操纵、打在绵羊上，八轮以后出剑，然后不再转。
    private static void TheLoopFromASetupState()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        Controller player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Nzoth);
        Discard(player, Nzoth);
        Die(LeagueCardsProof.Summon(player, Boar));
        Die(LeagueCardsProof.Summon(player, Boar));
        Die(LeagueCardsProof.Summon(player, Sheep));
        Die(LeagueCardsProof.Summon(player, Dinomancer));
        Check(player.BoardZone.Any(minion => minion.Card.Id == Nzoth), "the discarded BE_017 is back through the Dinomancer");
        var phases = new int[8];
        var watching = new Watching(new BoarlockLinePolicy(new GreedyPolicy(5)), phases);
        GameResult result = Runner.Play(game, watching, new GreedyPolicy(6), check: true);
        Check(watching.Stats[4] == 1, $"the first activation comes on turn 1 (turn {watching.Stats[4]})");
        Check(watching.Stats[1] == 8, $"Mastery lands on the Sheep once per cycle, eight cycles and no more ({watching.Stats[1]})");
        Check(watching.Stats[2] == 1, "the Sword is equipped before the turn is over");
        Check(watching.Stats[0] >= 16, $"at least one activation per ability use ({watching.Stats[0]} activations)");
        Check(phases[BoarlockLinePolicy.PhaseLoop] >= 8 * 5, $"{phases[BoarlockLinePolicy.PhaseLoop]} loop decisions");
        Check(result.Finished || !result.Error.Contains("not legal"), "the loop ends by itself: " + (result.Error ?? "the game finished"));
    }

    // 起手：恩佐斯弃掉了，手里有恐龙统领和黑暗契约，6 个法力：先下恐龙统领，再用黑暗契约杀它，恩佐斯回来，接着激活。
    private static void TheSetupFromHand()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        Controller player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Nzoth);
        Discard(player, Nzoth);
        LeagueCardsProof.SetHand(game, player, Dinomancer, DarkPact, Boar);
        MechanicProof.Mana(player, 6);
        var line = new BoarlockLinePolicy(new GreedyPolicy(7));
        List<PlayerTask> legal = Runner.Legal(game);
        (PlayerTask first, int phase) = line.Judge(game, player, legal);
        Check(phase == BoarlockLinePolicy.PhaseSetup && first.PlayerTaskType == PlayerTaskType.PLAY_CARD && first.Source.Card.Id == Dinomancer,
            "with BE_017 discarded, the Dinomancer and a Dark Pact in hand and 6 mana, the line plays the Dinomancer");
        Check(game.Process(first), "the Dinomancer is played");
        legal = Runner.Legal(game);
        (PlayerTask second, int again) = line.Judge(game, player, legal);
        Check(again == BoarlockLinePolicy.PhaseSetup && second.PlayerTaskType == PlayerTaskType.PLAY_CARD && second.Source.Card.Id == DarkPact
            && second.Target is Minion target && target.Card.Id == Dinomancer,
            "then the Dark Pact on the Dinomancer it just played");
        Check(game.Process(second), "the Dark Pact destroys the Dinomancer");
        Check(player.BoardZone.Any(minion => minion.Card.Id == Nzoth), "the Dinomancer's Deathrattle brings BE_017 back");
        legal = Runner.Legal(game);
        (PlayerTask third, int loop) = line.Judge(game, player, legal);
        Check(loop == BoarlockLinePolicy.PhaseLoop && third.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD && third.Source.Card.Id == Nzoth,
            "then it activates BE_017");

        // 恩佐斯还没弃掉：不下恐龙统领（会白死），杀它的牌也不乱用。
        var early = LeagueCardsProof.NewGame(true, Nzoth);
        Controller eager = early.Player1;
        LeagueCardsProof.SetHand(early, eager, Dinomancer, DarkPact);
        MechanicProof.Mana(eager, 10);
        legal = Runner.Legal(early);
        (PlayerTask held, int idle) = line.Judge(early, eager, legal);
        Check(held.PlayerTaskType != PlayerTaskType.PLAY_CARD || held.Source.Card.Id != Dinomancer && held.Source.Card.Id != DarkPact,
            "before BE_017 is discarded the Dinomancer and the Dark Pact stay in hand");
        Check(idle == BoarlockLinePolicy.PhaseOrdinary, "that decision is left to the greedy policy");
    }

    // 魔眼秘术师的战吼在一手牌里挑一张弃：有恩佐斯弃恩佐斯；没有就弃抽牌的法术，随从放最后，非弃不可才弃野猪。
    private static void ItDiscardsTheOldGodFirst()
    {
        foreach (var (hand, expected, what) in new[] {
            (new[] { Wavefinder, Nzoth, Boar, DarkPact }, Nzoth, "BE_017 goes first"),
            (new[] { Wavefinder, Boar, DarkPact, Fuel }, Fuel, "without BE_017 the fuel that draws goes before the Boar"),
            (new[] { Wavefinder, Boar, Sheep }, Boar, "with only minions left the Boar goes before the Sheep"),
        })
        {
            var game = LeagueCardsProof.NewGame(true, Wavefinder);
            Controller player = game.Player1;
            LeagueCardsProof.SetHand(game, player, hand);
            MechanicProof.Mana(player, 10);
            var line = new BoarlockLinePolicy(new GreedyPolicy(9));
            PlayerTask play = Runner.Legal(game).First(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Card.Id == Wavefinder);
            Check(game.Process(play), "CATA_490 is played");
            List<PlayerTask> legal = Runner.Legal(game);
            Check(legal.Count > 1 && legal.All(task => task is ChooseTask), what + ": the Battlecry asks which card to discard");
            (PlayerTask task, int phase) = line.Judge(game, player, legal);
            Check(phase == BoarlockLinePolicy.PhaseDiscard && Chosen(game, task) == expected, what + ": it discards " + expected + " (got " + Chosen(game, task) + ")");
        }
    }

    // 真实的联赛对局：野猪术用线策略，对两个别的原型（贪心），两个座位都坐。数每个阶段各做了多少个决定、恩佐斯上过场几局、出剑几局。
    private static (int[] Phases, int Swords, int Arrived, int Games, int Unfinished) RealGames(DeckList boarlock, List<DeckList> others)
    {
        var phases = new int[8];
        int swords = 0, arrived = 0, games = 0, unfinished = 0;
        foreach (DeckList other in others)
            for (int seed = 1; seed <= 3; seed++)
                for (int seat = 1; seat <= 2; seat++)
                {
                    var watching = new Watching(new BoarlockLinePolicy(new GreedyPolicy(seed * 5 + seat)), phases);
                    var spec = seat == 1 ? new GameSpec(boarlock, other, seed, seed % 2 + 1) : new GameSpec(other, boarlock, seed, seed % 2 + 1);
                    var greedy = new GreedyPolicy(seed * 5 + 3 - seat);
                    GameResult result = Runner.Play(spec, seat == 1 ? watching : greedy, seat == 2 ? watching : greedy, check: true);
                    if (!result.Finished) { unfinished++; Console.WriteLine("  note: seat " + seat + " seed " + seed + " not finished: " + result.Error.Split('\n')[0]); }
                    games++;
                    if (watching.Stats[2] == 1) swords++;
                    if (watching.Stats[3] == 1) arrived++;
                }
        return (phases, swords, arrived, games, unfinished);
    }

    // 线策略加上记账：每个决定它挑的动作必须在合法清单里，按阶段计数，每局的统计照录音策略那样记。
    private sealed class Watching : IPolicy
    {
        private readonly BoarlockLinePolicy _line;
        private readonly int[] _phases;
        public int[] Stats { get; } = new int[SampleWriter.Stats];
        public Watching(BoarlockLinePolicy line, int[] phases) { _line = line; _phases = phases; }
        public string Name => "watching " + _line.Name;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            (PlayerTask task, int phase) = _line.Judge(game, player, legal);
            Proof.Check(task != null && legal.Contains(task), $"the line policy names a legal action (phase {phase}, turn {game.Turn})");
            _phases[phase]++;
            _line.Watch(game, player, task, Stats);
            return task;
        }
    }
}
