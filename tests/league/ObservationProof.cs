using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks.PlayerTasks;

// 局面编码（sim/league/Observation.cs）：一个做决定的玩家看得见的一切编成整数行，给网络当输入、写进样本文件。
// 钉住：对手的暗牌（手牌、牌库、奥秘是哪一张）到不了输入里，连次序也到不了；每一行对得上局面；
// 候选卡组行（V2 修订第 1 节）装对方职业的原型身份和占比，匹配/排除/未见只数对方打过的牌和墓地；
// 本回合答过的场上选择计数（路线 A 0.2(a)）单独一行；组合技那几步（激活恩佐斯、选技能、选目标）在动作行里认得出是哪张卡、
// 引自哪张卡。另外在真实的对局里每个决定都编一遍。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
// 牌：BE_017 恩佐斯，梦境之末（技能 BE_017t4 触发两次亡语）、GVG_076 自爆绵羊、SW_075 艾尔文野猪、UNG_830 残暴的恐龙统领，
// CS2_200 石拳食人魔、CS2_186 作战傀儡、CS2_231 小精灵、EX1_295 寒冰屏障、EX1_594 蒸发，
// CATA_484 冬泉雏龙、ULD_003 了不起的杰弗里斯（都在「XL HL Exodia Mage」的主牌表里）。
internal static class ObservationProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string Nzoth = "BE_017", Mastery = "BE_017t4", Sheep = "GVG_076", Boar = "SW_075", Dinomancer = "UNG_830";
    private const string Ogre = "CS2_200", Golem = "CS2_186", Wisp = "CS2_231", IceBlock = "EX1_295", Vaporize = "EX1_594";
    private const string Whelp = "CATA_484", Jeff = "ULD_003";
    private const string ExodiaMage = "XL HL Exodia Mage", Seedlock = "XL Seedlock";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-observation")]
    internal static void Run()
    {
        Archetypes.Load(DeckList.FindFile(MetaFile));
        HiddenCardsStayOut();
        RowsMatchTheState();
        CountsReflectThePublicCards();
        VersionDecksShowTheirExtras();
        MulliganCarriesCandidates();
        TheMetaRefusesMoreThanThree();
        ChoiceRowsNameTheOptionAndItsSource();
        TooManyActionsAreCut();
        (int decisions, int games, int unfinished) = RealGames();
        Check(decisions > 200, $"real games encoded enough decisions to mean something ({decisions})");
        Console.WriteLine($"PASS league observation: the opponent's hand, deck and secrets change nothing in the input, in content"
            + $" or in order, and neither does the order of my own deck; every row matches the state; the candidate deck rows name the"
            + $" opponent's class archetypes and count the public cards; the activation row carries this turn's answered board choices;"
            + $" an Old God's ability choice and its target choice name the option and the card that asked; {decisions} decisions of"
            + $" {games} league games encoded ({unfinished} of those games did not finish)");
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
            int row = Enumerable.Range(0, left.Length).First(i => left[i] != right[i]) / Observation.RowStride;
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

        // 候选卡组行：对方（法师）的原型占满三行，行次序同统计文件；身份在 Deck 里，占比在第一格。
        // 这一步还没人公开过牌：匹配和排除是 0，「未见」是整张牌表，后验就是归一化的先验
        // （换牌时连「未见」也是 0，见 MulliganCarriesCandidates）。
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);
        Check(candidates.Count == 3, "the meta file has three Mage archetypes");
        double priorSum = candidates.Sum(entry => entry.Share);
        for (int i = 0; i < Observation.MaxCandidates; i++)
        {
            int row = 7 + i;
            Check(observation.Kind(row) == Observation.KindCandidate, $"candidate row {row} has the candidate kind");
            Check(observation.Card[row] == Observation.None && observation.Card2[row] == Observation.None, "a candidate row names no card");
            Check(observation.Deck[row] == Archetypes.IndexOf(candidates[i].Name),
                $"candidate row {i} names {candidates[i].Name} by its index in the file's order");
            Check(observation.Num1(row, 0) == candidates[i].Share, $"candidate row {i} holds the share in ten-thousandths");
            Check(observation.Num1(row, 1) == 0 && observation.Num1(row, 2) == 0, "no public card matches or excludes before any card was played");
            Check(observation.Num1(row, 3) == candidates[i].CardIds.Count,
                $"candidate row {i} has not seen any card of its list, so the unseen count is the whole list");
            Check(observation.Num1(row, 4) == (int)Math.Round(candidates[i].Share / priorSum * 10000),
                $"candidate row {i}'s posterior is its normalized prior while nothing is public");
            Check(Enumerable.Range(5, Observation.Width - 5).All(slot => observation.Num1(row, slot) == 0),
                $"candidate row {i} keeps its remaining slots at zero");
        }
        Check(Archetypes.IndexOf(candidates[0].Name) < Archetypes.IndexOf(candidates[1].Name)
            && Archetypes.IndexOf(candidates[1].Name) < Archetypes.IndexOf(candidates[2].Name), "the candidate rows follow the file's order");

        // 激活计数行：对方随从段之后单独一行，装我自己这回合答过的场上选择数（这一局还没人答过）。
        int activation = observation.CountStart - Observation.ActivationRows;
        Check(observation.Kind(activation) == Observation.KindActivation && observation.Card[activation] == Observation.None
            && observation.Deck[activation] == Observation.None && observation.Num1(activation, 0) == me[AnsweredChoicesRules.AnsweredBoardChoices]
            && observation.Num1(activation, 0) == 0, "the activation row sits after their board and holds this turn's count");
    }

    // 候选行的数只认对方公开的牌（打过的牌和墓地）。对方的回合里打两张在「XL HL Exodia Mage」主牌表里的随从
    // （冬泉雏龙、了不起的杰弗里斯）和一张哪个法师候选都不在的石拳食人魔：匹配/排除/未见三格各行对得上，
    // 贝叶斯后验按先验和这几张牌的似然更新。
    private static void CountsReflectThePublicCards()
    {
        var game = Setup(Wisp, Ogre, IceBlock);
        Controller me = game.Player1, them = game.Player2;
        MechanicProof.EndTurn(me);
        MechanicProof.Mana(them, 10);
        MechanicProof.SetHand(them, Whelp, Jeff, Ogre, "CS2_026");
        foreach (string id in new[] { Whelp, Jeff, Ogre }) PlayAndAnswer(game, them, id);
        Check(them.BoardZone.Count == 4, "the three played minions join the setup ogre on their board");
        // 一张打完就进墓地的法术：打牌历史和墓地里是同一实例，只能算一次证据（终审发现 1）。
        // 冰霜新星（CS2_026）：三份法师候选都带的经典无目标法术，冻结不影响任何断言。
        MechanicProof.Mana(them, 10);
        PlayAndAnswer(game, them, "CS2_026");
        Check(them.GraveyardZone.Any(dead => dead.Card.Id == "CS2_026"), "the resolved spell went to their graveyard");
        MechanicProof.EndTurn(them);
        var legal = Runner.Legal(game);
        Observation observation = Observation.Build(game, me, legal);
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);
        var played = new[] { Whelp, Jeff, Ogre, "CS2_026" };
        var union = new HashSet<string>(candidates.SelectMany(entry => entry.CardIds));
        Check(!union.Contains(Ogre), "the Boulderfist Ogre (CS2_200) is in no Mage candidate list");
        int RowOf(string archetype) => Enumerable.Range(7, Observation.MaxCandidates).First(row => observation.Deck[row] == Archetypes.IndexOf(archetype));
        for (int i = 0; i < candidates.Count; i++)
        {
            Archetypes.Entry entry = candidates[i];
            int match = played.Count(id => entry.Contains(id));
            int exclude = played.Count(id => union.Contains(id)) - match;
            int unseen = entry.CardIds.Count(id => !played.Contains(id));
            int row = RowOf(entry.Name);
            Check(observation.Num1(row, 1) == match && observation.Num1(row, 2) == exclude && observation.Num1(row, 3) == unseen,
                $"{entry.Name}: match {observation.Num1(row, 1)}=={match}, exclude {observation.Num1(row, 2)}=={exclude}, unseen {observation.Num1(row, 3)}=={unseen}");
        }
        int exodia = RowOf(ExodiaMage);
        Check(observation.Num1(exodia, 1) == 3 && observation.Num1(exodia, 2) == 0 && observation.Num1(exodia, 3) == candidates[0].CardIds.Count - 3,
            "the Exodia row matches its three public cards (two minions plus the resolved spell); the ogre is in no list and counts toward neither match nor exclusion");
        int lpg = RowOf("XL HL Lpg Mage");
        Check(observation.Num1(lpg, 1) >= 1, "XL HL Lpg Mage also runs Zephrys (ULD_003): the played cards discriminate among the candidates");
        // 贝叶斯后验：三行的后验加起来是 10000；没吃排除的原型不掉到先验之下，吃了排除的掉下去。
        double priorSum = candidates.Sum(entry => entry.Share);
        int total = Enumerable.Range(7, Observation.MaxCandidates).Sum(row => observation.Num1(row, 4));
        Check(total >= 9999 && total <= 10001, "the three candidates' posteriors sum to one within a rounding step (in ten-thousandths): " + total);
        for (int i = 0; i < candidates.Count; i++)
        {
            int prior = (int)Math.Round(candidates[i].Share / priorSum * 10000);
            int posterior = observation.Num1(RowOf(candidates[i].Name), 4);
            if (played.Count(id => !candidates[i].Contains(id) && union.Contains(id)) > 0)
                Check(posterior < prior, $"{candidates[i].Name} took an exclusion, so its posterior dropped below the prior ({posterior} < {prior})");
            else
                Check(posterior >= prior, $"{candidates[i].Name} took no exclusion, so evidence did not hurt it ({posterior} >= {prior})");
        }
    }

    // 同一原型的版本牌表：这份统计文件里每个版本都是主牌表的子集（「别的版本和主牌表差几张」在这份数据里没有，
    // 「排除」对真原型不归零要等真实对局的牌表，设计也把「随机改对手几张牌」排在后面）。这里钉子集的情形：
    // 对方跑野猪术的一个真版本，打两张主牌表里、别的术士候选没有的牌——三行的数从同一份数据推出来逐行对上，
    // 野猪术行的排除是 0，别的候选把这几张全排除。
    private static void VersionDecksShowTheirExtras()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        IReadOnlyList<string> main = Archetypes.Table[Archetypes.IndexOf("Boarlock")].CardIds;
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(CardClass.WARLOCK);
        var union = new HashSet<string>(candidates.SelectMany(entry => entry.CardIds));
        DeckList version = decks.FirstOrDefault(deck => deck.Archetype == "Boarlock"
            && deck.Cards.All(card => card.Id != "ETC_080" && card.Id != "TOY_330"));
        Check(version != null, "the meta file has a Boarlock version deck without deck-building cards");
        if (version == null) return;
        IReadOnlyList<string> seedlockIds = candidates.First(entry => entry.Name == Seedlock).CardIds;
        // 打的牌从版本自己的表里挑：主牌表里有、别的术士候选（Seedlock）没有的随从，费用合计出得起。
        var played = version.Cards.Select(card => card.Id).Distinct()
            .Where(id => main.Contains(id) && !seedlockIds.Contains(id) && Cards.FromId(id).Type == CardType.MINION
                && Cards.FromId(id).Cost <= 4)
            .Take(2).ToList();
        Check(played.Count == 2, "the version has two own-list minions outside XL Seedlock to play: " + string.Join(",", played));
        if (played.Count < 2) return;
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player2HeroCard = version.Hero, Player2HeroClass = version.Hero.Class,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList(),
            Player2Deck = version.Cards.ToList() });
        game.StartGame();
        Controller me = game.Player1, them = game.Player2;
        MechanicProof.EndTurn(me);
        MechanicProof.Mana(them, 10);
        MechanicProof.SetHand(them, played.ToArray());
        foreach (string id in played) PlayAndAnswer(game, them, id);
        MechanicProof.EndTurn(them);
        var legal = Runner.Legal(game);
        Observation observation = Observation.Build(game, me, legal);
        int RowOf(string archetype) => Enumerable.Range(7, Observation.MaxCandidates).First(row => observation.Deck[row] == Archetypes.IndexOf(archetype));
        double priorSum = candidates.Sum(entry => entry.Share);
        for (int i = 0; i < candidates.Count; i++)
        {
            Archetypes.Entry entry = candidates[i];
            int match = played.Count(id => entry.Contains(id));
            int exclude = played.Count(id => union.Contains(id)) - match;
            int unseen = entry.CardIds.Count(id => !played.Contains(id));
            int row = RowOf(entry.Name);
            Check(observation.Num1(row, 1) == match && observation.Num1(row, 2) == exclude && observation.Num1(row, 3) == unseen,
                $"{entry.Name}: match {observation.Num1(row, 1)}=={match}, exclude {observation.Num1(row, 2)}=={exclude}, unseen {observation.Num1(row, 3)}=={unseen}");
            int prior = (int)Math.Round(entry.Share / priorSum * 10000);
            if (exclude > 0)
                Check(observation.Num1(row, 4) < prior, $"{entry.Name} took an exclusion, so its posterior dropped below the prior");
            else
                Check(observation.Num1(row, 4) >= prior, $"{entry.Name} took no exclusion, so evidence did not hurt it");
        }
        int boarlock = RowOf("Boarlock"), seedlock = RowOf(Seedlock);
        Check(observation.Num1(boarlock, 2) == 0 && observation.Num1(boarlock, 2) < observation.Num1(seedlock, 2),
            "the true archetype excludes none of its own version's cards; XL Seedlock excludes them all");
        Check(observation.Num1(boarlock, 3) == main.Count - played.Count,
            "the unseen count of the main list drops by exactly the played cards");
    }

    // 换牌的时候三行候选也在：身份和占比都在，公开的数都是 0（什么都还没打过），激活计数是 0。
    private static void MulliganCarriesCandidates()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        // 换牌局面用不着卡牌行为，只要求牌表装得起来：Exodia Mage 的一个版本就行（带乐队/齐利亚斯也装得起来，
        // Runner.NewGame 照 DeckList.Sideboards 带上备牌）。
        DeckList mage = decks.First(deck => deck.Archetype == ExodiaMage);
        Game game = Runner.NewGame(new GameSpec(boarlock, mage, Seed: 1, FirstPlayer: 1));
        Controller me = game.Player1, them = game.Player2;
        Check(me.Choice?.ChoiceType == ChoiceType.MULLIGAN, "the first player's mulligan is pending");
        var legal = Runner.Legal(game);
        Observation observation = Observation.Build(game, me, legal);
        Check(observation.Mulligan && observation.Actions == 0, "the mulligan decision has no action rows");
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);
        double priorSum = candidates.Sum(entry => entry.Share);
        for (int i = 0; i < Observation.MaxCandidates; i++)
        {
            int row = 7 + i;
            Check(observation.Kind(row) == Observation.KindCandidate && observation.Deck[row] == Archetypes.IndexOf(candidates[i].Name)
                && observation.Num1(row, 0) == candidates[i].Share
                && observation.Num1(row, 4) == (int)Math.Round(candidates[i].Share / priorSum * 10000)
                && Enumerable.Range(1, 3).Concat(Enumerable.Range(5, Observation.Width - 5)).All(slot => observation.Num1(row, slot) == 0),
                $"the mulligan's candidate row {i} carries the identity, the share and the prior-as-posterior only");
        }
        int activation = observation.CountStart - Observation.ActivationRows;
        Check(observation.Num1(activation, 0) == 0, "the mulligan's activation row is zero");
    }

    // 一个职业的原型多于 3 个：装载即报错，不截断。装载失败不留半张表。
    private static void TheMetaRefusesMoreThanThree()
    {
        string path = Path.Combine(Path.GetTempPath(), "solostone-archetypes-overfull.json");
        File.WriteAllText(path, "{\"archetypes\":[" + string.Join(",", Enumerable.Range(1, 4).Select(i =>
            $"{{\"name\":\"Extra {i}\",\"card_class\":\"Warlock\",\"share_class\":0.1,\"card_ids\":[],\"versions\":[]}}")) + "]}");
        try
        {
            int before = Archetypes.Table.Count;
            Check(Throws(() => Archetypes.Load(path)), "loading a class with more than three archetypes fails at load");
            Check(Archetypes.Table.Count == before, "a failed load leaves the previous table in place");
        }
        finally { File.Delete(path); }
    }

    private static bool Throws(Action action)
    {
        try { action(); return false; }
        catch (InvalidOperationException) { return true; }
    }

    // 打出一张手牌，把它带出的选择答完：冬泉雏龙、了不起的杰弗里斯这类决策战吼挂着选择，真实对局里出牌的人自己会答。
    private static void PlayAndAnswer(Game game, Controller player, string id)
    {
        PlayerTask play = MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, id));
        Check(play != null && game.Process(play), "the opponent plays " + id);
        while (player.Choice != null) MechanicProof.Answer(game, player);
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
            Check(observation.Rows == Observation.FixedRows + observation.Hand + observation.Mine + observation.Theirs
                + Observation.ActivationRows + observation.Counts + observation.Actions,
                "the row blocks add up");
            Check(observation.Card.All(card => card >= Observation.None && card < CardIndex.Count), "every card index is in the vocabulary");
            Decisions++;
            return task;
        }
    }
}
