using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 猎人这一批（batch-19-hunter）的行为，清单是 .superpowers/survey/batch-19-hunter.tsv。
// 清单 26 张：ULD_156 的联赛行为另一路已经做了，不在这里重复登记；GDB_841（拉达里侦察兵）跳过——
// 「在你发现一张牌后」需要引擎在发现完成时发一个触发事件，现在的引擎里只有 TLC_483 被硬接进
// DiscoverRealRules.Completed，没有通用的发现触发，补它属于引擎级机制，这批不做。
// 所以写了行为的是 24 张（CS3_015/LEG_CS3_015、REV_360/CORE_REV_360、REV_361/CORE_REV_361 是三个证件对，
// 各共用一份 Configure）。近似的口径在每张卡的段落注释里：观察鸟/太阳之望的「无论它们在哪」按结算那一刻
// 有的实体算；瑟尔杜林的「套牌里没有相同的牌」按战吼结算时的牌库算；狗狗饼干的「在你交易此牌后」
// 2026-12-13 引擎有了 Actions/TradeRules，补上，照文本钉住。灵种的休眠走引擎现成的 DormantRules。
// 每张写了行为的卡一段检查，按文本钉数值、目标和触发时机；末尾是冒烟局：双方的牌表由这一批能打出的牌
// 加填充牌组成。一段里有一条检查不成立，这一段就地停住，记下说明，其余各段照跑；最后一起报出来。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueHunterProof
{
    private const int HunterHero = 31;   // HERO_05

    // 这一批写了行为的 24 张（25 个可打出的证件）都要在冒烟局里至少被打出一次。
    private static readonly string[] Behaved = {
        "VAC_408", "VAC_409", "WC_007", "BAR_801", "RLK_828", "SW_460", "TTN_078", "TTN_081", "WW_806",
        "WW_815", "CS3_015", "LEG_CS3_015", "REV_360", "CORE_REV_360", "REV_361", "CORE_REV_361",
        "MIS_105", "TOY_353", "NX2_013", "NX2_013t2", "BT_214", "CORE_DED_009", "CORE_REV_363",
        "ETC_208", "NX2_014" };
    private static readonly string[] Fillers = { "CS2_168", "CS2_179", "CS2_121", "CS2_146", "CS2_182", "EX1_531" };

    private static readonly List<string> Failures = new List<string>();

    [GroupProof("league-hunter")]
    internal static void Run()
    {
        Birdwatching();
        ParrotSanctuary();
        Serpentbloom();
        WoundPrey();
        HopeOfQuelThalas();
        DevouringSwarm();
        ObserverOfMyths();
        AwakeningTremors();
        SneakySnakes();
        TheldurinTheLost();
        SelectiveBreeder();
        SpiritPoacher();
        WildSpirits();
        BargainBin();
        PatchworkPals();
        Zombeees();
        ImprovedZombeees();
        BeastmasterLeoroxx();
        DoggieBiscuit();
        Aralon();
        StranglethornHeart();
        TrinketTracker();
        CoreReprints();
        Smoke();
        Proof.Check(Failures.Count == 0, string.Join(" || ", Failures));
        Console.WriteLine("PASS league hunter: 24 Hunter cards behave by their text (three id pairs share one"
            + " behaviour); the wildseeds sleep and wake through the engine's DormantRules with Wild Spirits"
            + " accelerating them, the two secrets reveal themselves and fire once, the wherever-they-are"
            + " buffs reach hand, deck and board, Doggie Biscuit gives a friendly minion Rush after its trade,"
            + " and the smoke decks finish greedy games with the invariants"
            + " holding and every card played");
    }

    private static void Scenario(string name, Action body)
    {
        try { body(); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // 断言抛的是裸 Exception；别的异常是跑出来的，带上出事的那几帧，好找。
            bool assertion = error.GetType() == typeof(Exception);
            Failures.Add(name + ": " + error.Message + (assertion ? "" : " @ " + Where(error)));
        }
    }

    private static string Where(Exception error) => string.Join(" <- ", (error.StackTrace ?? "").Split('\n')
        .Select(line => line.Trim()).Where(line => line.StartsWith("at ", StringComparison.Ordinal))
        .Select(line => line.Length > 120 ? line.Substring(0, 120) : line).Take(6));

    private static void Check(bool value, string message) => Proof.Check(value, message);

    // ---------------------------------------------------------------- 帮助函数

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static int HandCount(Controller player, string id) => player.HandZone.Count(c => c.Card.Id == id);

    // 和 LeagueCardsProof 的对局一样：固定种子、不洗牌、狂野格式、联赛卡。
    // 开局引擎总会先发 3/4 张随机牌，hand1/hand2 在开局后用 SetHand 落位：把发到的随机牌扫回牌库，
    // 再摆上指定手牌，后面的精确手牌断言不受开局发牌影响。
    private static Game NewGame(IEnumerable<Card> deck1, IEnumerable<Card> deck2,
        IEnumerable<string> hand1 = null, IEnumerable<string> hand2 = null)
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1Deck = deck1.ToList(), Player2Deck = deck2.ToList() });
        game.StartGame();
        if (hand1 != null) SetHand(game.Player1, hand1.ToArray());
        if (hand2 != null) SetHand(game.Player2, hand2.ToArray());
        return game;
    }

    // 把 player 的手牌换成 ids（从左到右）。原来手里的牌（开局发到的）挪到牌库底，牌库顶的顺序不变。
    private static void SetHand(Controller player, params string[] ids)
    {
        foreach (var card in player.HandZone.ToArray())
            player.DeckZone.Add(player.HandZone.Remove(card), 0);
        foreach (string id in ids)
            Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId(id)));
    }

    // 往 player 的牌库顶上依次放 ids：先放的在下面，最后放的在最上面（下一次抽牌抽到它）。
    private static void PutOnTop(Controller player, params string[] idsBottomUp)
    {
        foreach (string id in idsBottomUp)
            Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone);
    }

    // 直接放进某一方玩家的战场，写法同 LeagueCardsProof.Summon。
    private static Minion Summon(Controller owner, string id)
    {
        var game = owner.Game;
        var minion = (Minion)Entity.FromCard(owner, Cards.FromId(id));
        Generic.SummonBlock(game, minion, -1, null);
        game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    // 杀法和引擎一样：标 ToBeDestroyed，走完整的死亡结算。
    private static void Kill(Game game, Minion minion)
    {
        minion.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
    }

    // 从 player 手里打出 id；target 是目标实体的编号，-1 表示无目标。法力照 LeagueCardsProof.Play 顶满。
    private static void Play(Controller player, string id, int target = -1)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var source = player.HandZone.First(c => c.Card.Id == id);
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(player.Game.Process(task), "legal play rejected: " + id);
    }

    // 激活一个地标，法力先顶满（激活有花费，照打出的做法）。
    private static void Activate(Controller player, BoardObject location)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        Check(player.Game.Process(new ActivateLocationTask(player, location)),
            "activating the location is accepted");
    }

    // 回答挂起的一般选择（LeagueChoices 的选择在 Options() 里是 ChooseTask，Process 就答得了）。
    private static void Answer(Controller player, IPlayable chosen)
    {
        var task = player.Options().OfType<ChooseTask>().SingleOrDefault(t => t.Choices[0] == chosen.Id);
        Check(task != null, "the discover choice shows as a ChooseTask in Options()");
        Check(player.Game.Process(task), "answering the discover choice is accepted");
    }

    private static void HeroAttack(Game game, Controller player, ICharacter target) =>
        Check(game.Process(HeroAttackTask.Any(player, target)), "the hero attacks");

    private static void EndTurn(Game game, Controller player)
    {
        Check(game.Process(EndTurnTask.Any(player)), "end turn is accepted");
    }

    // ---------------------------------------------------------------- 各卡检查

    // VAC_408：牌库里的随从牌出选项（法术不出）；选中的牌复制进手，牌库里的两个复制和手上的复制都 +2/+1；
    // 打出复制就是 4/2。
    private static void Birdwatching()
    {
        Scenario("VAC_408", () => {
            var deck = Copies("CS2_168", 2).Concat(Copies("CS2_024", 28));
            var game = NewGame(deck, deck, hand1: new[] { "VAC_408" });
            Play(game.Player1, "VAC_408");
            var task = game.Player1.Options().OfType<ChooseTask>().SingleOrDefault();
            Check(task != null && task.Choices.Count == 1
                && game.IdEntityDic[task.Choices[0]].Card.Id == "CS2_168",
                "the discovery offers exactly the one minion card of the deck");
            var copy = (IPlayable)game.IdEntityDic[task.Choices[0]];
            // 卡面说「发现」：选完发「在你发现一张牌后」，带着选中的那张。
            var listener = new MechanicProof.DiscoverListener(game.Player1);
            Answer(game.Player1, copy);
            listener.Remove();
            Check(listener.Raised == 1 && listener.LastSenderId == copy.Id,
                $"the pick raises the after-Discover event once with the picked card: {listener.Raised}, sender {listener.LastSenderId}");
            Check(HandCount(game.Player1, "CS2_168") == 1, "a copy of the chosen card joins the hand");
            foreach (var murloc in game.Player1.DeckZone.Where(p => p.Card.Id == "CS2_168"))
                Check(murloc[GameTag.ATK] == 4 && murloc[GameTag.HEALTH] == 2,
                    "every copy in the deck is buffed to 4/2");
            var handCopy = game.Player1.HandZone.First(p => p.Card.Id == "CS2_168");
            Check(handCopy[GameTag.ATK] == 4 && handCopy[GameTag.HEALTH] == 2,
                "the copy in the hand is buffed to 4/2 as well");
            Play(game.Player1, "CS2_168");
            var minion = game.Player1.BoardZone.Last(m => m.Card.Id == "CS2_168");
            Check(minion.AttackDamage == 4 && minion.Health == 2, "playing the copy summons a 4/2 minion");
        });
    }

    // VAC_409：激活后手牌里的战吼随从牌 -1 费（无战吼的不少）；打出战吼随从后地标重新开启、光环撤掉。
    private static void ParrotSanctuary()
    {
        Scenario("VAC_409", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "VAC_409", "CS2_189", "CS2_189", "CS2_121" });
            Play(game.Player1, "VAC_409");
            var location = game.Player1.BoardZone.GetLocations().Single(l => l.Card.Id == "VAC_409");
            Activate(game.Player1, location);
            Check(location[GameTag.LOCATION_ACTION_COOLDOWN] == 1, "the location waits on its cooldown");
            var archer = game.Player1.HandZone.First(p => p.Card.Id == "CS2_189");
            var grunt = game.Player1.HandZone.First(p => p.Card.Id == "CS2_121");
            Check(archer.Cost == 0 && grunt.Cost == 2,
                "the next battlecry minion costs 1 less and the minion without one stays at full cost");
            Play(game.Player1, "CS2_189", game.Player2.Hero.Id);
            Check(location[GameTag.LOCATION_ACTION_COOLDOWN] == 0, "the location reopens after a battlecry minion");
            var secondArcher = game.Player1.HandZone.First(p => p.Card.Id == "CS2_189");
            Check(secondArcher.Cost == 1, "the discount is spent after one minion");
        });
    }

    // WC_007：只能指定友方野兽；野兽挂上剧毒。
    private static void Serpentbloom()
    {
        Scenario("WC_007", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "WC_007" });
            var hyena = Summon(game.Player1, "EX1_531");
            var grunt = Summon(game.Player1, "CS2_121");
            var options = game.Player1.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
                && t.Source?.Card.Id == "WC_007").ToList();
            Check(options.Count == 1 && options[0].Target?.Id == hyena.Id,
                "the spell only targets the friendly beast on the board");
            Play(game.Player1, "WC_007", hyena.Id);
            Check(hyena[GameTag.POISONOUS] == 1 && grunt[GameTag.POISONOUS] == 0,
                "the friendly beast gains Poisonous");
        });
    }

    // BAR_801：目标吃 1 点伤害，召唤一只 1/1 突袭的土狼。
    private static void WoundPrey()
    {
        Scenario("BAR_801", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "BAR_801" });
            var grunt = Summon(game.Player2, "CS2_121");
            Play(game.Player1, "BAR_801", grunt.Id);
            Check(grunt.Damage == 1, "the target takes 1 damage");
            var hyena = game.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "BAR_035t");
            Check(hyena != null && hyena.AttackDamage == 1 && hyena.Health == 1 && hyena[GameTag.RUSH] == 1,
                "a 1/1 Hyena with Rush joins the board");
        });
    }

    // RLK_828：英雄攻击后，手牌、牌库、战场上的随从都 +1/+1；手上的那张打出就是 3/2。
    private static void HopeOfQuelThalas()
    {
        Scenario("RLK_828", () => {
            var deck = Copies("CS2_024", 29).Concat(new[] { Cards.FromId("CS2_168") });
            var game = NewGame(deck, deck, hand1: new[] { "RLK_828", "CS2_168" });
            PutOnTop(game.Player1, "CS2_168");
            var boardMinion = Summon(game.Player1, "CS2_168");
            Play(game.Player1, "RLK_828");
            Check(game.Player1.Hero.Weapon != null && game.Player1.Hero.Weapon.AttackDamage == 4,
                "the 4/2 weapon is equipped");
            HeroAttack(game, game.Player1, game.Player2.Hero);
            Check(boardMinion.AttackDamage == 3 && boardMinion.Health == 2,
                "the minion on the board is buffed to 3/2");
            var handMinion = game.Player1.HandZone.First(p => p.Card.Id == "CS2_168");
            var deckMinion = game.Player1.DeckZone.First(p => p.Card.Id == "CS2_168");
            Check(handMinion[GameTag.ATK] == 3 && handMinion[GameTag.HEALTH] == 2
                && deckMinion[GameTag.ATK] == 3 && deckMinion[GameTag.HEALTH] == 2,
                "the copies in the hand and in the deck are buffed to 3/2");
            Play(game.Player1, "CS2_168");
            var played = game.Player1.BoardZone.Last(m => m.Card.Id == "CS2_168");
            Check(played.AttackDamage == 3 && played.Health == 2, "playing the hand copy summons a 3/2 minion");
        });
    }

    // SW_460：所有随从攻击选中的敌方随从；死掉的攻手移回手牌，活着的留在场上。
    private static void DevouringSwarm()
    {
        Scenario("SW_460", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "SW_460" });
            var first = Summon(game.Player1, "CS2_168");
            var second = Summon(game.Player1, "CS2_168");
            var grunt = Summon(game.Player2, "CS2_121");
            Play(game.Player1, "SW_460", grunt.Id);
            Check(grunt.IsDead, "the chosen enemy minion dies under the attacks");
            Check(first.Zone.Type == Zone.HAND && second.Zone.Type == Zone.PLAY,
                "the attacker that died returns to the hand and the survivor stays on the board");
        });
    }

    // TTN_078：召唤攻击力更高的随从后全场友方随从 +1 攻击力；攻击力不比它高的召唤不触发。
    private static void ObserverOfMyths()
    {
        Scenario("TTN_078", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck);
            var observer = Summon(game.Player1, "TTN_078");
            var raider = Summon(game.Player1, "CS2_168");
            Check(observer.AttackDamage == 2 && raider.AttackDamage == 3,
                "summoning a stronger minion gives every friendly minion +1 Attack");
            var boar = Summon(game.Player1, "CS2_171");
            Check(observer.AttackDamage == 2 && boar.AttackDamage == 1,
                "a summon with equal or less Attack does not trigger");
        });
    }

    // TTN_081：手里多三张费用 1 的冰虫，打出的是 4/1。
    private static void AwakeningTremors()
    {
        Scenario("TTN_081", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "TTN_081" });
            Play(game.Player1, "TTN_081");
            var worms = game.Player1.HandZone.Where(p => p.Card.Id == "TTN_081t").ToList();
            Check(worms.Count == 3 && worms.All(p => p.Cost == 1),
                "three 1-Cost worms join the hand");
            Play(game.Player1, "TTN_081t");
            var worm = game.Player1.BoardZone.First(m => m.Card.Id == "TTN_081t");
            Check(worm.AttackDamage == 4 && worm.Health == 1, "the worm is a 4/1 minion");
        });
    }

    // WW_806：两条 1/1 的潜行蛇；场上 6 只时只补剩下的 1 只，7 只时不再召唤（满场硬召唤会抛 ZoneException）。
    private static void SneakySnakes()
    {
        Scenario("WW_806", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "WW_806", "WW_806", "WW_806" });
            Play(game.Player1, "WW_806");
            var snakes = game.Player1.BoardZone.Where(m => m.Card.Id == "WW_806t").ToList();
            Check(snakes.Count == 2 && snakes.All(m => m.AttackDamage == 1 && m.Health == 1 && m[GameTag.STEALTH] == 1),
                "two 1/1 snakes with Stealth join the board");
            for (int i = 0; i < 4; i++) Summon(game.Player1, "CS2_168");
            Play(game.Player1, "WW_806");
            Check(game.Player1.BoardZone.Count(m => m.Card.Id == "WW_806t") == 3,
                "a 6-minion board leaves room for exactly one more snake");
            Play(game.Player1, "WW_806");
            Check(game.Player1.BoardZone.Count(m => m.Card.Id == "WW_806t") == 3
                && game.Player1.BoardZone.Count == 7,
                "a full board summons nothing and does not crash");
        });
    }

    // WW_815：无重复牌的牌库，战吼获得免疫并攻击全部敌人；有重复的牌库什么都不发生。
    private static void TheldurinTheLost()
    {
        Scenario("WW_815", () => {
            string[] distinct = {
                "CS2_168", "CS2_179", "CS2_121", "CS2_146", "CS2_182", "CS2_200", "CS2_171", "CS2_189",
                "EX1_531", "CS2_142", "CS2_131", "CS2_155", "CS2_161", "CS2_162", "CS2_187", "CS2_201",
                "CS2_033", "CS2_150", "CS2_147", "DS1_055", "CS2_042", "CS2_024", "CS2_029", "CS2_105",
                "CS2_077", "CS2_008", "AT_004", "EX1_582", "GVG_096", "CS2_106" };
            var deck1 = distinct.Select(id => Cards.FromId(id));
            var deck2 = Copies("CS2_024", 30);
            var game = NewGame(deck1, deck2, hand1: new[] { "WW_815" });
            var victim1 = Summon(game.Player2, "CS2_146");
            var victim2 = Summon(game.Player2, "CS2_121");
            Play(game.Player1, "WW_815");
            Check(victim1.IsDead && victim2.IsDead && game.Player2.Hero.Damage == 3,
                "Theldurin attacks every enemy, each minion dies and the hero takes 3");
            Check(game.Player1.Hero.Damage == 0, "our hero takes no damage during the attacks");
            var body = game.Player1.BoardZone.OfType<Minion>().First(m => m.Card.Id == "WW_815");
            Check(body[GameTag.IMMUNE] == 1 && body.Damage == 0, "Theldurin is immune during the attacks");
            EndTurn(game, game.Player1);
            Check(body[GameTag.IMMUNE] == 0, "the immunity is gone after the turn");

            // 负面口径：牌库里有相同的牌时战吼什么都不做。
            var dupDeck = Copies("CS2_168", 2).Concat(Copies("CS2_024", 28));
            var dupGame = NewGame(dupDeck, deck2, hand1: new[] { "WW_815" });
            Summon(dupGame.Player2, "CS2_146");
            Play(dupGame.Player1, "WW_815");
            var dupBody = dupGame.Player1.BoardZone.OfType<Minion>().First(m => m.Card.Id == "WW_815");
            Check(dupBody[GameTag.IMMUNE] == 0 && dupGame.Player2.Hero.Damage == 0
                && dupGame.Player2.BoardZone.All(m => m.IsDead == false),
                "a deck with duplicates leaves the battlecry without an effect");
        });
    }

    // CS3_015：牌库里的野兽牌出选项（非野兽不出）；选中的复制进手，原牌留在牌库。
    private static void SelectiveBreeder()
    {
        Scenario("CS3_015", () => {
            var deck = Copies("EX1_531", 1).Concat(Copies("CS2_024", 29));
            var game = NewGame(deck, deck, hand1: new[] { "CS3_015" });
            Play(game.Player1, "CS3_015");
            var task = game.Player1.Options().OfType<ChooseTask>().SingleOrDefault();
            Check(task != null && task.Choices.Count == 1
                && game.IdEntityDic[task.Choices[0]].Card.Id == "EX1_531",
                "the discovery offers exactly the beast card of the deck");
            Answer(game.Player1, game.IdEntityDic[task.Choices[0]]);
            Check(HandCount(game.Player1, "EX1_531") == 1
                && game.Player1.DeckZone.Count(p => p.Card.Id == "EX1_531") == 1,
                "a copy of the beast joins the hand and the original stays in the deck");
        });
    }

    // REV_360：随机一个休眠灵种，休眠回合数是各自定义的 1/2/3（REV_360 本身是随从，也在场上）。
    private static void SpiritPoacher()
    {
        Scenario("REV_360", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "REV_360" });
            Play(game.Player1, "REV_360");
            var seed = game.Player1.BoardZone.OfType<Minion>().First(m => m.Card.Id != "REV_360");
            Check(game.Player1.BoardZone.Count == 2, "the poacher and exactly one wildseed are on the board");
            int[] turns = { 1, 2, 3 };
            string[] ids = { "REV_360t", "REV_360t1", "REV_360t2" };
            int index = Array.IndexOf(ids, seed.Card.Id);
            Check(index >= 0 && seed.IsDormant && DormantRules.TurnsRemaining(seed) == turns[index],
                $"a random wildseed joins the board dormant, the fox for 1 turn, the bear for 2, the stag for 3 (got {seed.Card.Id})");
            Check(game.Player1.Hero.Weapon == null, "no greatbow before the stag wakes");
        });
    }

    // REV_361：两个不同的灵种；召唤后场上的灵种都提前 1 回合唤醒（只差 1 回合的狐狸当场醒来）。
    private static void WildSpirits()
    {
        Scenario("REV_361", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "REV_361" });
            Play(game.Player1, "REV_361");
            var seeds = game.Player1.BoardZone.OfType<Minion>().ToList();
            Check(seeds.Count == 2 && seeds[0].Card.Id != seeds[1].Card.Id,
                "two different wildseeds join the board");
            foreach (var seed in seeds)
            {
                int expected = seed.Card.Id == "REV_360t" ? -1 : seed.Card.Id == "REV_360t1" ? 1 : 2;
                if (expected < 0)
                    Check(!seed.IsDormant, "the fox spirit (1 turn left) wakes up on the spot");
                else
                    Check(seed.IsDormant && DormantRules.TurnsRemaining(seed) == expected,
                        $"the {seed.Card.Id} sleeps one turn sooner than its definition ({expected} left)");
            }
        });
    }

    // MIS_105：对手使用随从牌后，抽到其余两种类型的牌各一张；奥秘用完就离场。
    private static void BargainBin()
    {
        Scenario("MIS_105", () => {
            var deck = new[] { Cards.FromId("CS2_024"), Cards.FromId("CS2_106") }.Concat(Copies("CS2_182", 28));
            var game = NewGame(deck, Copies("CS2_024", 30), hand1: new[] { "MIS_105" });
            Play(game.Player1, "MIS_105");
            Check(game.Player1.SecretZone.Count == 1, "the secret sits in the secret zone");
            EndTurn(game, game.Player1);
            SetHand(game.Player2, "CS2_146");
            Play(game.Player2, "CS2_146");
            Check(game.Player1.SecretZone.Count == 0, "the secret reveals itself and leaves");
            Check(HandCount(game.Player1, "CS2_024") == 1 && HandCount(game.Player1, "CS2_106") == 1,
                "a spell and a weapon are drawn, one of each of the other two types");
            EndTurn(game, game.Player2);
            EndTurn(game, game.Player1);
            SetHand(game.Player2, "CS2_121");
            Play(game.Player2, "CS2_121");
            Check(HandCount(game.Player1, "CS2_024") == 1 && HandCount(game.Player1, "CS2_106") == 1,
                "a second minion of the same type draws nothing once the secret is spent");
        });
    }

    // TOY_353：三种动物伙伴各一张，费用都是 2（3-1）。
    private static void PatchworkPals()
    {
        Scenario("TOY_353", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "TOY_353" });
            Play(game.Player1, "TOY_353");
            string[] companions = { "NEW1_032", "NEW1_033", "NEW1_034" };
            foreach (string id in companions)
                Check(HandCount(game.Player1, id) == 1
                    && game.Player1.HandZone.First(p => p.Card.Id == id).Cost == 2,
                    $"{id} joins the hand costing 2 instead of 3");
        });
    }

    // NX2_013：对手使用随从牌后四只 1/1 的尸蜂攻击它；目标死后剩下的蜂不再攻击。
    private static void Zombeees()
    {
        Scenario("NX2_013", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "NX2_013" });
            Play(game.Player1, "NX2_013");
            Check(game.Player1.SecretZone.Count == 1, "the secret sits in the secret zone");
            EndTurn(game, game.Player1);
            SetHand(game.Player2, "CS2_146");
            Play(game.Player2, "CS2_146");
            var bees = game.Player1.BoardZone.Where(m => m.Card.Id == "NX2_013t").ToList();
            Check(bees.Count == 3 && game.Player1.GraveyardZone.Count(m => m.Card.Id == "NX2_013t") == 1,
                $"four 1/1 Zombees are summoned (board {bees.Count}, graveyard {game.Player1.GraveyardZone.Count(m => m.Card.Id == "NX2_013t")},"
                + $" secret {game.Player1.SecretZone.Count}, enemy board {game.Player2.BoardZone.Count})");
            Check(bees.All(m => m.AttackDamage == 1 && m.Health == 1), "the Zombees are 1/1");
            Check(game.Player2.BoardZone.Count(m => m.Card.Id == "CS2_146") == 0,
                "the played minion dies under the bee attacks");
            Check(game.Player1.SecretZone.Count == 0, "the secret reveals itself and leaves");
        });
    }

    // NX2_013t2 强化版：同一段行为，蜂是 2/2 的 NX2_013t3（新开一局单独钉）。
    private static void ImprovedZombeees()
    {
        Scenario("NX2_013t2", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "NX2_013t2" });
            Play(game.Player1, "NX2_013t2");
            Check(game.Player1.SecretZone.Count == 1, "the improved secret sits in the secret zone");
            EndTurn(game, game.Player1);
            SetHand(game.Player2, "CS2_171");
            Play(game.Player2, "CS2_171");
            var bigBees = game.Player1.BoardZone.Where(m => m.Card.Id == "NX2_013t3").ToList();
            Check(bigBees.Count == 4 && bigBees.All(m => m.AttackDamage == 2 && m.Card.Health == 2),
                $"the improved secret summons four 2/2 Zombees (board big {bigBees.Count}, all {game.Player1.BoardZone.Count},"
                + $" secret {game.Player1.SecretZone.Count}, enemy board {game.Player2.BoardZone.Count})");
            Check(game.Player2.BoardZone.Count(m => m.Card.Id == "CS2_171") == 0
                && game.Player1.SecretZone.Count == 0,
                "the played minion dies and the improved secret leaves");
        });
    }

    // BT_214：手牌里的野兽全部上场面（三只以内），非野兽留在手里。
    private static void BeastmasterLeoroxx()
    {
        Scenario("BT_214", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "BT_214", "EX1_531", "EX1_543", "CS2_121" });
            Play(game.Player1, "BT_214");
            Check(game.Player1.BoardZone.Count(m => m.Card.Id == "EX1_531") == 1
                && game.Player1.BoardZone.Count(m => m.Card.Id == "EX1_543") == 1,
                "the beasts of the hand are summoned to the board");
            Check(HandIds(game.Player1).SequenceEqual(new[] { "CS2_121" }),
                "the hand keeps only the minion that is not a beast");
        });
    }

    // CORE_DED_009：目标随从 +2/+3；交易后给一个友方随从突袭（随机哪一个不钉，场上只有它一个），
    // 刚进场的它当场醒（本回合就能打随从）；场上没有友方随从时交易，什么都不发生。
    private static void DoggieBiscuit()
    {
        Scenario("CORE_DED_009", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "CORE_DED_009" });
            var grunt = Summon(game.Player1, "CS2_121");
            Check(Cards.FromId("CORE_DED_009")[GameTag.TRADEABLE] == 1, "the card is tradeable");
            Play(game.Player1, "CORE_DED_009", grunt.Id);
            Check(grunt.AttackDamage == 4 && grunt.Health == 5, "the minion is buffed to 4/5");

            game = NewGame(deck, deck, hand1: new[] { "CORE_DED_009" });
            var player = game.Player1;
            var minion = Summon(player, "CS2_121");
            player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
            var biscuit = player.HandZone.Single(c => c.Card.Id == "CORE_DED_009");
            var trade = player.Options().OfType<TradeCardTask>().SingleOrDefault(t => t.Source.Id == biscuit.Id);
            Check(trade != null, "trading CORE_DED_009 is a legal action");
            Check(game.Process(trade), "trading CORE_DED_009 is accepted");
            Check(biscuit.Zone.Type == Zone.DECK, "the traded biscuit is back in the deck");
            Check(minion.IsRush && !minion.IsExhausted && minion.AttackableByRush,
                $"the after-trade Rush wakes the friendly minion: rush {minion.IsRush}, exhausted {minion.IsExhausted}");

            game = NewGame(deck, deck, hand1: new[] { "CORE_DED_009" });
            player = game.Player1;
            player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
            biscuit = player.HandZone.Single(c => c.Card.Id == "CORE_DED_009");
            trade = player.Options().OfType<TradeCardTask>().SingleOrDefault(t => t.Source.Id == biscuit.Id);
            Check(trade != null, "trading CORE_DED_009 with no minion up is a legal action");
            Check(game.Process(trade), "trading CORE_DED_009 with no minion up is accepted");
            Check(biscuit.Zone.Type == Zone.DECK, "the traded biscuit is back in the deck and nothing else happened");
        });
    }

    // CORE_REV_363：狐狸、熊、鹿各一只，各自按定义休眠 1/2/3 回合（阿拉隆本身是随从，也在场上）。
    private static void Aralon()
    {
        Scenario("CORE_REV_363", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "CORE_REV_363" });
            Play(game.Player1, "CORE_REV_363");
            var seeds = game.Player1.BoardZone.Where(m => m.Card.Id != "CORE_REV_363").ToList();
            int[] turns = { 1, 2, 3 };
            string[] ids = { "REV_360t", "REV_360t1", "REV_360t2" };
            Check(game.Player1.BoardZone.Count == 4 && seeds.Select(m => m.Card.Id).OrderBy(id => id)
                    .SequenceEqual(ids.OrderBy(id => id)),
                "one wildseed of each kind joins the board");
            foreach (var seed in seeds)
                Check(seed.IsDormant && DormantRules.TurnsRemaining(seed) == turns[Array.IndexOf(ids, seed.Card.Id)],
                    $"the {seed.Card.Id} sleeps for its definition's turns");
        });
    }

    // ETC_208：墓地里的野兽按费用 ≥5 复活；便宜的不复活。
    private static void StranglethornHeart()
    {
        Scenario("ETC_208", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "ETC_208" });
            var krush = Summon(game.Player1, "EX1_543");
            var hyena = Summon(game.Player1, "EX1_531");
            Kill(game, krush);
            Kill(game, hyena);
            Check(Cards.FromId("ETC_208")[GameTag.TRADEABLE] == 1, "the card is tradeable");
            Play(game.Player1, "ETC_208");
            Check(game.Player1.BoardZone.Count(m => m.Card.Id == "EX1_543") == 1
                && game.Player1.BoardZone.Count(m => m.Card.Id == "EX1_531") == 0,
                "the beast that cost 9 comes back and the one that cost 2 stays dead");
        });
    }

    // NX2_014：战吼抽一张费用 1 的法术（牌库顶的 AT_004）。
    private static void TrinketTracker()
    {
        Scenario("NX2_014", () => {
            var deck = Copies("CS2_182", 29);
            var game = NewGame(deck, deck, hand1: new[] { "NX2_014" });
            PutOnTop(game.Player1, "AT_004");
            Play(game.Player1, "NX2_014");
            Check(HandCount(game.Player1, "AT_004") == 1, "a 1-Cost spell is drawn");
        });
    }

    // 三个证件对里的另一张：CORE_REV_360、CORE_REV_361、LEG_CS3_015 各走一遍与本体相同的路径。
    private static void CoreReprints()
    {
        Scenario("CORE_REV_360", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "CORE_REV_360" });
            Play(game.Player1, "CORE_REV_360");
            var seed = game.Player1.BoardZone.OfType<Minion>().First(m => m.Card.Id != "CORE_REV_360");
            Check(game.Player1.BoardZone.Count == 2, "the core reprint poacher and one wildseed are on the board");
            int[] turns = { 1, 2, 3 };
            string[] ids = { "REV_360t", "REV_360t1", "REV_360t2" };
            int index = Array.IndexOf(ids, seed.Card.Id);
            Check(index >= 0 && seed.IsDormant && DormantRules.TurnsRemaining(seed) == turns[index],
                $"the core reprint summons a dormant wildseed like the original (got {seed.Card.Id})");
        });
        Scenario("CORE_REV_361", () => {
            var deck = Copies("CS2_024", 30);
            var game = NewGame(deck, deck, hand1: new[] { "CORE_REV_361" });
            Play(game.Player1, "CORE_REV_361");
            var seeds = game.Player1.BoardZone.OfType<Minion>().ToList();
            Check(seeds.Count == 2 && seeds[0].Card.Id != seeds[1].Card.Id
                && seeds.All(s => s.Card.Id != "REV_360t" || !s.IsDormant)
                && seeds.All(s => s.Card.Id != "REV_360t1" || DormantRules.TurnsRemaining(s) == 1)
                && seeds.All(s => s.Card.Id != "REV_360t2" || DormantRules.TurnsRemaining(s) == 2),
                "the core reprint summons two different wildseeds and wakes them one turn sooner");
        });
        Scenario("LEG_CS3_015", () => {
            var deck = Copies("EX1_531", 1).Concat(Copies("CS2_024", 29));
            var game = NewGame(deck, deck, hand1: new[] { "LEG_CS3_015" });
            Play(game.Player1, "LEG_CS3_015");
            var task = game.Player1.Options().OfType<ChooseTask>().SingleOrDefault();
            Check(task != null && task.Choices.Count == 1
                && game.IdEntityDic[task.Choices[0]].Card.Id == "EX1_531",
                "the league reprint offers exactly the beast card of the deck");
            Answer(game.Player1, (IPlayable)game.IdEntityDic[task.Choices[0]]);
            Check(HandCount(game.Player1, "EX1_531") == 1, "the discovered copy joins the hand");
        });
    }

    // ---------------------------------------------------------------- 冒烟局

    // 两副牌表：这一批能打出的 25 个证件加填充牌凑满 30 张，猎人英雄（HERO_05，dbf 31）。
    private static DeckList SmokeDeck(string id, params string[] cards)
    {
        var deck = new Deck { HeroDbfId = HunterHero, Format = FormatType.FT_WILD };
        foreach (string cardId in cards)
            deck.CardDbfIds[Cards.FromId(cardId).AssetId] = deck.CardDbfIds.TryGetValue(Cards.FromId(cardId).AssetId, out int count) ? count + 1 : 1;
        return DeckList.FromCode(DeckSerializer.Serialize(deck, false), id, id);
    }

    private static void Smoke()
    {
        var first = new List<string>();
        foreach (string id in new[] { "VAC_408", "VAC_409", "WC_007", "BAR_801", "RLK_828", "SW_460", "TTN_078",
                     "TTN_081", "WW_806", "WW_815" })
            first.AddRange(new[] { id, id });
        first.AddRange(new[] { "CS3_015", "MIS_105", "REV_360", "TOY_353", "NX2_013", "EX1_531", "EX1_531",
            "CS2_168", "CS2_168", "CS2_179" });
        var second = new List<string>();
        foreach (string id in new[] { "REV_361", "CORE_REV_361", "BT_214", "CORE_DED_009", "ETC_208", "NX2_014",
                     "NX2_013t2", "CORE_REV_363" })
            second.AddRange(new[] { id, id });
        second.AddRange(new[] { "CS3_015", "LEG_CS3_015", "REV_360", "CORE_REV_360", "CS2_146", "CS2_146", "CS2_146",
            "CS2_168", "CS2_168", "CS2_168", "CS2_121", "CS2_121", "CS2_121", "CS2_121" });
        var deck1 = SmokeDeck("hunter-smoke-1", first.ToArray());
        var deck2 = SmokeDeck("hunter-smoke-2", second.ToArray());
        Check(deck1.Cards.Count == 30 && deck2.Cards.Count == 30 && deck1.Hero.Id == "HERO_05" && deck2.Hero.Id == "HERO_05",
            $"the two smoke decks hold 30 cards each under the Hunter hero: {deck1.Cards.Count}/{deck2.Cards.Count}");
        Check(deck1.Cards.Concat(deck2.Cards).All(card => card.Implemented && (Behaved.Contains(card.Id) || Fillers.Contains(card.Id))),
            "every card of the smoke decks has a behaviour and is either from this batch or a filler");

        var played = new Dictionary<string, int>();
        int games = 0;
        foreach (var (mine, theirs) in new[] { (deck1, deck2), (deck2, deck1), (deck1, deck1), (deck2, deck2) })
            for (int seed = 1; seed <= 10; seed++)
            {
                var spec = new GameSpec(mine, theirs, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
                var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                    (game, task, step) =>
                    {
                        if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD) played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                    },
                    check: true);
                games++;
                Check(result.Finished, $"smoke game {mine.Id} vs {theirs.Id}, seed {seed} did not finish: {result.Error}");
                Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                    $"smoke game {mine.Id} vs {theirs.Id}, seed {seed} finished without a result: {result.Error}");
            }
        var never = Behaved.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in {games} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  {games} smoke games, every card of the batch played; the least played one was played {Behaved.Where(id => played.ContainsKey(id)).Min(id => played[id])} times");
    }
}
