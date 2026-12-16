using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks.PlayerTasks;

// 局面编码（sim/league/Observation.cs）：一个做决定的玩家看得见的一切编成整数行，给网络当输入、写进样本文件。
// 钉住三件事：对手的暗牌（手牌、牌库、奥秘是哪一张）到不了输入里，连次序也到不了；每一行对得上局面；
// 组合技那几步（激活恩佐斯、选技能、选目标）在动作行里认得出是哪张卡、引自哪张卡。另外在真实的对局里每个决定都编一遍。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
// 牌：BE_017 恩佐斯，梦境之末（技能 BE_017t4 触发两次亡语）、GVG_076 自爆绵羊、SW_075 艾尔文野猪、UNG_830 残暴的恐龙统领，
// CS2_200 石拳食人魔、CS2_186 作战傀儡、CS2_231 小精灵、EX1_295 寒冰屏障、EX1_594 蒸发。
internal static class ObservationProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string Nzoth = "BE_017", Mastery = "BE_017t4", Sheep = "GVG_076", Boar = "SW_075", Dinomancer = "UNG_830";
    private const string Ogre = "CS2_200", Golem = "CS2_186", Wisp = "CS2_231", IceBlock = "EX1_295", Vaporize = "EX1_594";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-observation")]
    internal static void Run()
    {
        HiddenCardsStayOut();
        RowsMatchTheState();
        ChoiceRowsNameTheOptionAndItsSource();
        TooManyActionsAreCut();
        (int decisions, int games, int unfinished) = RealGames();
        Check(decisions > 200, $"real games encoded enough decisions to mean something ({decisions})");
        Console.WriteLine($"PASS league observation: the opponent's hand, deck and secrets change nothing in the input, in content"
            + $" or in order, and neither does the order of my own deck; every row matches the state; an Old God's ability choice"
            + $" and its target choice name the option and the card that asked; {decisions} decisions of {games} league games encoded"
            + $" ({unfinished} of those games did not finish)");
    }

    // 我这边两局一模一样：手牌、场面、牌库。对面（their 参数）是别的牌。
    private static Game Setup(string theirCard, string theirMinion, string theirSecret)
    {
        var mine = Enumerable.Repeat(Cards.FromId(Ogre), 30).ToList();
        var theirs = Enumerable.Repeat(Cards.FromId(theirCard), 30).ToList();
        var game = LeagueCardsProof.NewGame(true, mine, theirs);
        LeagueCardsProof.SetHand(game, game.Player1, Boar, Sheep, Dinomancer);
        LeagueCardsProof.SetHand(game, game.Player2, theirCard, theirCard, theirCard);
        LeagueCardsProof.Summon(game.Player1, Sheep);
        LeagueCardsProof.Summon(game.Player2, theirMinion);
        game.Player2.SecretZone.Add((Spell)Entity.FromCard(game.Player2, Cards.FromId(theirSecret)));
        return game;
    }

    // 把一个区域里的牌整个倒过来排：先全部摘掉，再倒着放回去（摘掉再放回去是 DeckScripting 的做法）。
    private static void Reverse<T>(Zone<T> zone) where T : class, IPlayable
    {
        List<T> all = zone.ToList();
        foreach (T card in all) zone.Remove(card);
        all.Reverse();
        foreach (T card in all) zone.Add(card);
    }

    private static int Index(IReadOnlyList<PlayerTask> legal, PlayerTask task)
    {
        for (int i = 0; i < legal.Count; i++)
            if (ReferenceEquals(legal[i], task)) return i;
        return -1;
    }

    private static void Same(Observation expected, Observation actual, string what)
    {
        byte[] left = expected.Bytes(), right = actual.Bytes();
        Check(left.Length == right.Length, what + ": the same number of rows (" + left.Length + " against " + right.Length + " bytes)");
        Check(left.SequenceEqual(right), what + ": the input differs");
        if (!left.SequenceEqual(right))
        {
            int row = Enumerable.Range(0, left.Length).First(i => left[i] != right[i]) / (8 + Observation.Width * 2);
            Check(false, what + ": first differing row: " + expected.Describe(row) + "  against  " + actual.Describe(row));
        }
    }

    // 对面的手牌从石拳食人魔换成小精灵、牌库换成作战傀儡、奥秘从寒冰屏障换成蒸发：我的输入一个字节都不变。
    // 再把对面的手牌、牌库、奥秘和我的牌库倒过来排：还是不变。我自己的手牌倒过来排：变（手牌的位置是看得见的）。
    private static void HiddenCardsStayOut()
    {
        Game a = Setup(Wisp, Ogre, IceBlock), b = Setup(Golem, Ogre, Vaporize);
        Check(a.Player2.HandZone.Count == 3 && a.Player2.DeckZone.Count == b.Player2.DeckZone.Count && a.Player2.SecretZone.Count == 1,
            "the opponent holds three cards, a deck and one secret in both games");
        var legal = Runner.Legal(a);
        Observation first = Observation.Build(a, a.Player1, legal);
        Observation other = Observation.Build(b, b.Player1, Runner.Legal(b));
        Same(first, other, "another opponent hand, deck and secret");
        Check(!first.Card.Concat(first.Card2).Any(card => card == CardIndex.Of(Wisp) || card == CardIndex.Of(Golem)
                || card == CardIndex.Of(IceBlock) || card == CardIndex.Of(Vaporize)),
            "none of the opponent's hand cards, deck cards or secret is anywhere in the input");

        Reverse(a.Player2.DeckZone);
        Reverse(a.Player2.HandZone);
        Reverse(a.Player2.SecretZone);
        Reverse(a.Player1.DeckZone);
        Same(first, Observation.Build(a, a.Player1, Runner.Legal(a)), "the hidden zones reversed");
        Reverse(a.Player1.HandZone);
        Check(!first.Bytes().SequenceEqual(Observation.Build(a, a.Player1, Runner.Legal(a)).Bytes()), "my own hand order is in the input");
    }

    private static void RowsMatchTheState()
    {
        Game game = Setup(Wisp, Ogre, IceBlock);
        Controller me = game.Player1, them = game.Player2;
        var legal = Runner.Legal(game);
        Observation observation = Observation.Build(game, me, legal);
        Check(observation.Hand == 3 && observation.Mine == 1 && observation.Theirs == 1, "three hand rows and one minion on each side");
        Check(observation.Num1(0, 5) == 3 && observation.Num1(0, 10) == 3, "the global row counts both hands");
        Check(observation.Num1(0, 6) == me.DeckZone.Count && observation.Num1(0, 11) == them.DeckZone.Count, "the global row counts both decks");
        Check(observation.Num1(0, 7) == 0 && observation.Num1(0, 12) == 1, "the global row counts both secret zones");
        Check(observation.Num1(0, 1) == 1 && observation.Num1(0, 0) == game.Turn, "the global row holds the turn and that I am first");
        var hand = me.HandZone.ToList();
        hand.Sort((x, y) => x.ZonePosition.CompareTo(y.ZonePosition));
        for (int row = 0; row < hand.Count; row++)
        {
            Check(observation.Card[Observation.FixedRows + row] == CardIndex.Of(hand[row].Card.Id) && observation.HandIds[row] == hand[row].Id,
                $"hand row {row} is {hand[row].Card.Id} from the left");
            Check(observation.Kind(Observation.FixedRows + row) == Observation.KindHand, $"hand row {row} has the hand kind");
        }
        Check(observation.Num1(Observation.FixedRows, 8) == hand[0].ZonePosition && observation.Num1(Observation.FixedRows, 14) == hand[0].Card.Cost,
            "a hand row holds its position and its printed cost");
        Check(observation.Card[Observation.FixedRows + observation.Hand] == CardIndex.Of(Sheep)
            && (observation.Num1(Observation.FixedRows + observation.Hand, 6) & 32) != 0,
            "my Explosive Sheep (GVG_076) is a minion row and carries its Deathrattle");
        Check(observation.Card[Observation.FixedRows + observation.Hand + observation.Mine] == CardIndex.Of(Ogre)
            && observation.Kind(Observation.FixedRows + observation.Hand + observation.Mine) == Observation.KindTheirMinion,
            "their Boulderfist Ogre (CS2_200) is their minion row");
        var counts = Enumerable.Range(observation.CountStart, observation.Counts).ToList();
        int In(int zone) => counts.Where(row => observation.Num1(row, 0) == zone).Sum(row => observation.Num1(row, 1));
        Check(In(Observation.ZoneMyDeck) == me.DeckZone.Count, "my deck rows add up to the cards left in my deck");
        Check(counts.All(row => observation.Kind(row) == Observation.KindCount)
                && counts.Select(row => (observation.Card[row], observation.Num1(row, 0))).Distinct().Count() == counts.Count,
            "count rows are one per card and zone");
        Check(observation.Actions == legal.Count && observation.Rows == observation.ActionStart + legal.Count, "one action row per legal action");
        for (int i = 0; i < legal.Count; i++)
        {
            int row = observation.ActionStart + i;
            PlayerTask task = legal[i];
            Check(observation.Kind(row) == Observation.KindAction && observation.Num1(row, 0) == (int)task.PlayerTaskType + 1,
                $"action row {i} is a {task.PlayerTaskType} row");
            if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
            {
                Check(observation.Card[row] == CardIndex.Of(task.Source.Card.Id) && observation.Num1(row, 1) == 1,
                    $"the play of {task.Source.Card.Id} names that hand card");
                Check(observation.Num1(row, 3) == task.Source.Cost, "the play row holds the card's current cost");
            }
        }
        Check(observation.Kind(0) == Observation.KindGlobal && observation.Kind(1) == Observation.KindMyHero && observation.Kind(6) == Observation.KindTheirWeapon,
            "the fixed rows have their kinds");
        Check(observation.Card[1] == CardIndex.Of(me.Hero.Card.Id) && observation.Card[4] == CardIndex.Of(them.Hero.Card.Id), "the hero rows name both heroes");
        Check(observation.Num1(1, 3) == me.Hero.AttackDamage && observation.Num1(1, 4) == me.Hero.Health, "my hero row holds its attack and health");
        Check(observation.Num1(6, 0) == 0 && observation.Card[6] == Observation.None, "no weapon leaves an empty weapon row");
    }

    // 恩佐斯（BE_017）的激活引出一串选项：每个动作行的卡是那个技能，第二张卡是恩佐斯；选了操纵（BE_017t4）以后要目标：
    // 每行的卡是那个随从，第二张卡是引出这个选择的那张（恩佐斯或它的技能）。
    private static void ChoiceRowsNameTheOptionAndItsSource()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        Controller me = game.Player1;
        Minion nzoth = LeagueCardsProof.Summon(game, Nzoth);
        LeagueCardsProof.Summon(game, Sheep);
        Observation before = Observation.Build(game, me, Runner.Legal(game));
        int body = Enumerable.Range(0, before.Rows).First(row => before.Card[row] == CardIndex.Of(Nzoth) && before.Kind(row) == Observation.KindMyMinion);
        Check(before.Num1(body, 10) == 0 && before.Num1(body, 11) == 1, "BE_017's board row shows no ability used and an activation available");
        Check(before.Actions > 0 && Enumerable.Range(before.ActionStart, before.Actions).Any(row => before.Card[row] == CardIndex.Of(Nzoth)
                && before.Num1(row, 0) == (int)PlayerTaskType.ACTIVATE_OLD_GOD + 1),
            "activating BE_017 is one of the action rows before the activation");
        PlayerTask activate = MechanicProof.Find(me, PlayerTaskType.ACTIVATE_OLD_GOD, nzoth);
        Check(activate != null && game.Process(activate), "activating BE_017 is accepted");
        var legal = Runner.Legal(game);
        Observation abilities = Observation.Build(game, me, legal);
        Check(abilities.Actions == 4 && legal.All(task => task is ChooseTask), "four abilities are offered");
        var offered = Enumerable.Range(abilities.ActionStart, abilities.Actions).Select(row => CardIndex.Ids[abilities.Card[row]]).ToList();
        Check(offered.ToHashSet().SetEquals(new[] { "BE_017t3", "BE_017t4", "BE_017t5", "BE_017t6" }), "the action rows are the four abilities: " + string.Join(",", offered));
        Check(Enumerable.Range(abilities.ActionStart, abilities.Actions).All(row => abilities.Card2[row] == CardIndex.Of(Nzoth)
                && abilities.Num1(row, 1) == 2 && abilities.Num1(row, 2) == 7),
            "each ability row names BE_017 as the card that asked");

        IPlayable mastery = MechanicProof.Answer(game, me, option => option.Card.Id == Mastery);
        Check(mastery != null, "Mastery of N'Zoth (BE_017t4) is among the abilities offered");
        var targets = Runner.Legal(game);
        Observation aimed = Observation.Build(game, me, legal: targets);
        var aimedAt = Enumerable.Range(aimed.ActionStart, aimed.Actions)
            .Select(row => (Card: CardIndex.Ids[aimed.Card[row]], From: aimed.Card2[row] < 0 ? "-" : CardIndex.Ids[aimed.Card2[row]])).ToList();
        Check(aimedAt.Any(option => option.Card == Sheep), "the Explosive Sheep (GVG_076) is a target row: " + string.Join(" ", aimedAt));
        Check(aimedAt.All(option => option.From == Nzoth || option.From == Mastery), "each target row names BE_017 or its ability as the card that asked");
        Check(aimed.Num1(aimed.ActionStart + aimed.Actions - 1, 0) == (int)PlayerTaskType.CHOOSE + 1, "a target row is a CHOOSE row");
    }

    private static void TooManyActionsAreCut()
    {
        Game game = Setup(Wisp, Ogre, IceBlock);
        var many = Enumerable.Range(0, Observation.MaxActions + 30).Select(_ => (PlayerTask)EndTurnTask.Any(game.Player1)).ToList();
        Observation observation = Observation.Build(game, game.Player1, many);
        Check(observation.Overflow && observation.Actions == Observation.MaxActions, "more legal actions than the cap are cut at the cap and said so");
        Check((observation.OverflowReasons & ObservationOverflow.ActionLimit) != 0, "action truncation has a specific diagnostic reason");
        Check(!Observation.Build(game, game.Player1, Runner.Legal(game)).Overflow, "an ordinary legal list is not cut");
    }

    // 真实的联赛对局：野猪术对三个别的原型，每个决定（换牌、选择、普通动作）都编一遍，选中的动作在自己的行里。
    private static (int Decisions, int Games, int Unfinished) RealGames()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        var others = new List<DeckList>();
        foreach (string part in new[] { "Warrior", "Mage", "Priest" })
        {
            DeckList deck = decks.FirstOrDefault(candidate => candidate.Id != boarlock.Id && candidate.Archetype.Contains(part, StringComparison.OrdinalIgnoreCase)
                && candidate.Cards.All(card => card.Implemented));
            if (deck != null) others.Add(deck);
        }
        Check(others.Count >= 2, "the meta file has implemented lists of other archetypes to play against");
        int decisions = 0, games = 0, unfinished = 0;
        foreach (DeckList other in others)
            for (int seed = 1; seed <= 2; seed++)
            {
                var encoding = new[] { new Encoding(new GreedyPolicy(seed * 2)), new Encoding(new GreedyPolicy(seed * 2 + 1)) };
                GameResult result;
                try { result = Runner.Play(new GameSpec(boarlock, other, seed, seed), encoding[0], encoding[1], check: true); }
                catch (Exception error) when (error is not Proof.Failure)
                {
                    Console.WriteLine($"  note: {other.Id} against the Boarlock list threw {error.GetType().Name}: {error.Message.Split('\n')[0]}");
                    continue;
                }
                decisions += encoding[0].Decisions + encoding[1].Decisions;
                games++;
                if (!result.Finished) unfinished++;
            }
        return (decisions, games, unfinished);
    }

    private sealed class Encoding : IPolicy
    {
        private readonly IPolicy _inner;
        public Encoding(IPolicy inner) => _inner = inner;
        public int Decisions { get; private set; }
        public string Name => "encoding " + _inner.Name;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            Observation observation = Observation.Build(game, player, legal);
            PlayerTask task = _inner.Choose(game, player, legal);
            int index = Index(legal, task);
            Check(index >= 0, "the greedy policy names a legal action");
            if (observation.Mulligan)
                Check(observation.Actions == 0 && observation.Hand == Math.Min(Observation.MaxHand, legal.SelectMany(pick => ((ChooseTask)pick).Choices).Distinct().Count()),
                    "a mulligan decision has one hand row per card dealt and no action rows");
            else if (!observation.Overflow)
                Check(observation.Num1(observation.ActionStart + index, 0) == (int)task.PlayerTaskType + 1, "the chosen action has its own row");
            Check(observation.Rows == Observation.FixedRows + observation.Hand + observation.Mine + observation.Theirs + observation.Counts + observation.Actions,
                "the row blocks add up");
            Check(observation.Card.All(card => card >= Observation.None && card < CardIndex.Count), "every card index is in the vocabulary");
            Decisions++;
            return task;
        }
    }
}
