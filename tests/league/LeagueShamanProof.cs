using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 萨满（第 3 批）28 张卡的行为（清单 batch-17）。登记在 Sets/League/LeagueCards.cs。
// 对局里双方都是萨满英雄（英雄技能：图腾召唤，费用 2）。测试牌都取自基础卡表：
//   随从：CS2_168 鱼人袭击者（1 费 2/1）  CS2_172 血沼迅猛龙（2 费 3/2）  CS2_120 沼泽爬行者（2 费 2/3）
//         CS2_121 冰霜狼步兵（2 费 2/2 嘲讽）  CS2_179 森金持盾卫士（4 费 3/5 嘲讽）  CS2_182 雪人（4 费 4/5）
//         CS2_186 战争傀儡（7 费 7/7）  CS2_033 水元素（4 费 4/5 元素）
//   法术：CS2_023 奥术智慧（3 费奥术）  CS2_029 火球术（4 费火焰）  EX1_259 闪电风暴（3 费自然）
//   战吼随从：EX1_015 工程师学徒（2 费 1/1，战吼抽一张牌）
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueShamanProof
{
    // 这一批写了行为的 28 张卡（卡牌 ID；衍生牌跟宿主一起验，冒烟局的「都打出过」只数打出的卡）。
    private static readonly string[] BatchCards = {
        "VAC_323", "DED_509", "NX2_009", "TOY_500", "AV_255", "GIFT_06",
        "CORE_GIFT_06", "SW_115", "WC_005", "WORK_013", "WW_010",
        "WON_090", "AV_266", "CORE_CS2_039", "CORE_CS2_045", "GDB_451", "SW_025", "TOY_507",
        "TSC_637", "WW_382", "BT_101", "CORE_REV_517", "CORE_SW_114", "ETC_813", "GDB_479",
        "SW_095", "TOY_877", "YOD_041"
    };

    private const int SmokeSeeds = 16;   // 冒烟局的局数：种子 1..SmokeSeeds，先手轮流

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-shaman")]
    internal static void Run()
    {
        MaltedMagma();
        ThrallsGift();
        ColdStorage();
        BakingSodaVolcano();
        SnowfallGuardian();
        BrilliantMacaw();
        BolnerHammerbeak();
        PrimalDungeoneer();
        Turbulus();
        DoctorHollidaeAndStaff();
        PebblyPage();
        Windchill();
        CoreWindfury();
        CoreRockbiter();
        Triangulate();
        AuctionhouseGavel();
        FairyTaleForest();
        ScaldingGeyser();
        WalkingMountain();
        VividSpores();
        CriminalLineup();
        Overdraft();
        JazzBass();
        Nebula();
        InvestmentOpportunity();
        WishUponAStar();
        EyeOfTheStorm();
        Smoke();
        Console.WriteLine("PASS league shaman: Malted Magma deals 1 to all enemies and shuffles the next drink"
            + " into the deck until the last drink is gone; Thrall's Gift discovers Lightning Storm, Hex or Bloodlust;"
            + " Cold Storage and Windchill freeze their minion (Cold Storage copying it into hand, Windchill drawing);"
            + " Baking Soda Volcano splits 10 damage over all minions (a minion that dies mid-split stops absorbing)"
            + " and heals for what was dealt with Overload (1);"
            + " Snowfall Guardian freezes every other minion but itself; Brilliant Macaw repeats the last Battlecry"
            + " played and Bolner repeats the first battlecry of the turn after every battlecry minion;"
            + " Primal Dungeoneer draws a spell and, when it is a Nature spell, an Elemental too; Turbulus buffs every other"
            + " Battlecry minion in hand, deck and board by +1/+1; Doctor Holli'dae equips the Staff of the Nine Frogs"
            + " on a duplicate-free deck and the staff summons growing frogs after each hero attack; Pebbly Page draws"
            + " an Overload card and the owed crystals are unlocked next turn; Core Windfury and Core Rockbiter behave"
            + " like their classic versions; Triangulate shuffles 3 copies of a discovered deck spell;"
            + " Auctionhouse Gavel discounts a random Battlecry minion after a hero attack; Fairy Tale Forest draws a"
            + " Battlecry minion at 1 less; Scalding Geyser deals 2 to a minion and dredges; Walking Mountain carries"
            + " Rush, Lifesteal, Mega-Windfury and Overload (2); Vivid Spores grants a resummoning deathrattle;"
            + " Criminal Lineup summons 3 copies with Overload (2); Overdraft unlocks the overloaded crystals and"
            + " deals their sum; Jazz Bass's next-spell discount grows with the overloads taken while equipped;"
            + " Nebula discovers an 8-Cost minion and summons two of it with Taunt and Elusive (single-discover approximation); Investment Opportunity"
            + " draws an Overload card; Wish Upon a Star gives +2/+3 in hand, deck and board; Eye of the Storm summons"
            + " three 5/6 Taunt Stormblockers with Overload (3); and the batch's cards finish greedy smoke games with"
            + " every card played");
    }

    // ---- 帮助函数 ----

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    private static int CountIn(Controller player, string id, bool deck = false) => deck
        ? player.DeckZone.Count(c => c.Card.Id == id)
        : player.HandZone.Count(c => c.Card.Id == id);

    // 这一批的对局：固定种子、不洗牌、狂野联赛、跳过换牌，开到一号玩家第一回合的行动阶段；双方都是萨满英雄。
    // 牌表默认各是 10 张 CS2_168。
    private static Game NewGame(IEnumerable<Card> deck1 = null, IEnumerable<Card> deck2 = null)
    {
        var deck = Copies("CS2_168", 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroClass = CardClass.SHAMAN, Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = (deck1 ?? deck).ToList(), Player2Deck = (deck2 ?? deck).ToList() });
        game.StartGame();
        return game;
    }

    private static IEnumerable<Card> DeckOf(params string[] idsTopDown) => idsTopDown.Select(Cards.FromId);

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    private static void SetHand(Game game, Controller player, params string[] ids) => LeagueCardsProof.SetHand(game, player, ids);

    // 牌库只剩 idsTopDown（第一张在牌库顶）：原来的牌挪到搁置区，再从下往上放进去。
    private static void DeckOfOnly(Controller player, params string[] idsTopDown)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        for (int i = idsTopDown.Length - 1; i >= 0; i--)
            Entity.FromCard(player, Cards.FromId(idsTopDown[i]), new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone);
    }

    // 从 player 的手里打出 id；target 是目标实体的编号，-1 表示无目标。法力顶满（照 LeagueCardsProof.Play）。
    private static void Play(Controller player, string id, int target = -1)
    {
        var source = player.HandZone.First(c => c.Card.Id == id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(player.Game.Process(task), "legal play rejected: " + id);
    }

    // 回答挂起的选择：选项就是选项实体自己的编号（发现的选项是搁置区里的展示实体，选择的选项是原实体），
    // 一律走引擎的 TryAnswer（模拟器的 Runner.Act 也是这条路）。
    // 在续跑里开的第二个选择不挂在 controller.Choice 上，走待回答决定系统（照模拟器的路）。
    private static void Answer(Controller player, int offerId)
    {
        var game = player.Game;
        var pending = game.GetPendingDecisions().Single(d => d.ControllerId == player.Id);
        var task = ChooseTask.Pick(player, offerId);
        Check(pending.Options.Any(o => o.EntityId == offerId), "the pending choice offers the expected option");
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, player.Id, new[] { offerId }), out var error),
            "answering through TryAnswer is accepted: " + error);
    }

    private static bool Pending(Controller player) =>
        player.Game.GetPendingDecisions().Any(d => d.ControllerId == player.Id);

    // 挂起选择的选项实体（照选项顺序）：choice 挂在 controller 上就直接读；
    // 在待回答决定系统里的（续跑里开的第二个发现）从 Options() 的各个 PICK 任务里取。
    private static IPlayable[] Offers(Controller player) => player.Choice != null
        ? player.Choice.Choices.Select(id => player.Game.IdEntityDic[id]).ToArray()
        : player.Game.GetPendingDecisions().Single(d => d.ControllerId == player.Id).Options
            .Select(o => player.Game.IdEntityDic[o.EntityId]).ToArray();

    // 英雄攻击（武器攻击力在场时才打得出去）。
    private static void HeroAttack(Controller player, ICharacter target)
    {
        Check(player.Game.Process(HeroAttackTask.Any(player, target)), "the hero attack was accepted");
    }

    // 牌库顶（下标最大的那张）。
    private static IPlayable DeckTop(Controller player) => player.DeckZone[player.DeckZone.Count - 1];

    // ---- 每张卡 ----

    // 麦芽岩浆（VAC_323/t/t2）：对所有敌人 1 点伤害；打完把下一杯洗进牌库，最后一杯不再洗。
    private static void MaltedMagma()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var enemy = Summon(opponent, "CS2_172");          // 3/2：三杯正好打死
        SetHand(game, player, "VAC_323", "CS2_168");
        DeckOfOnly(player, "CS2_168");
        Play(player, "VAC_323");
        Check(enemy.Damage == 1 && opponent.Hero.Health == opponent.Hero.BaseHealth - 1,
            "Malted Magma dealt 1 to every enemy (minion and hero)");
        Check(CountIn(player, "VAC_323t", deck: true) == 1, "the deck now holds the 2-Drinks version");

        Generic.Draw(player, player.DeckZone.First(c => c.Card.Id == "VAC_323t"));
        Play(player, "VAC_323t");
        Check(CountIn(player, "VAC_323t2", deck: true) == 1, "the 2-Drinks version shuffles the Last Drink into the deck");
        Generic.Draw(player, player.DeckZone.First(c => c.Card.Id == "VAC_323t2"));
        Play(player, "VAC_323t2");
        Check(enemy.Zone.Type == Zone.GRAVEYARD && opponent.Hero.Health == opponent.Hero.BaseHealth - 3,
            "the third drink dealt its damage too (the minion died from the three 1-damage hits)");
        Check(CountIn(player, "VAC_323t2", deck: true) == 0 && CountIn(player, "VAC_323t", deck: true) == 0,
            "the Last Drink leaves nothing in the deck");
    }

    // 萨尔的礼物（GIFT_06 / CORE_GIFT_06）：发现闪电风暴、妖术或嗜血（临时近似成正牌，见类说明）。
    private static void ThrallsGift()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "GIFT_06", "CORE_GIFT_06");
        Play(player, "GIFT_06");
        var offers = Offers(player);
        Check(player.Choice != null && offers.Length == 3 && offers.All(p => p.Card.Type == CardType.SPELL)
                && offers.Select(p => p.Card.Id).OrderBy(id => id).SequenceEqual(
                    new[] { "CS2_046", "EX1_246", "EX1_259" }.OrderBy(id => id)),
            "Thrall's Gift offers exactly Lightning Storm, Hex and Bloodlust");
        // 卡面说「发现」（固定三张也是发现）：选完发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(player);
        Answer(player, offers[0].Id);
        listener.Remove();
        Check(listener.Raised == 1 && listener.LastSenderId == offers[0].Id,
            $"the pick raises the after-Discover event once with the picked card: {listener.Raised}, sender {listener.LastSenderId}");
        Check(CountIn(player, offers[0].Card.Id) == 1, "the discovered spell entered hand");
        Play(player, "CORE_GIFT_06");
        Check(player.Choice != null, "the Core version opens the same discover");
        Answer(player, Offers(player)[0].Id);
        Check(player.HandZone.Count(c => new[] { "CS2_046", "EX1_246", "EX1_259" }.Contains(c.Card.Id)) == 2,
            "both casts put one of the three spells into hand");
    }

    // 冰冷贮藏（NX2_009）：冻结一个随从，复制进手牌。
    private static void ColdStorage()
    {
        var game = NewGame();
        var player = game.Player1;
        var minion = Summon(game.Player2, "CS2_120");
        SetHand(game, player, "NX2_009", "CS2_168");
        DeckOfOnly(player, "CS2_168");
        Play(player, "NX2_009", minion.Id);
        Check(minion[GameTag.FROZEN] == 1, "Cold Storage froze the minion");
        Check(CountIn(player, "CS2_120") == 1, "a copy of the frozen minion was added to hand");
    }

    // 苏打火山（TOY_500）：吸血；10 点伤害随机分给所有随从；过载（1）。
    private static void BakingSodaVolcano()
    {
        var game = NewGame();
        var player = game.Player1;
        var minion = Summon(player, "CS2_186");    // 一只加到 7/12 的随从：10 点全落它头上都装得下，期望是确定的
        minion[GameTag.HEALTH] += 5;
        player.Hero.TakeDamage(player.Hero, 10);
        SetHand(game, player, "TOY_500");
        Play(player, "TOY_500");
        Check(minion.Zone.Type == Zone.PLAY && minion.Damage == 10,
            "all 10 split damage landed on the only minion (10 damage dealt)");
        Check(player.Hero.Health == player.Hero.BaseHealth,
            "lifesteal healed the hero for the 10 damage dealt (from 20 back to full)");
        Check(player.OverloadOwed == 1, "Overload (1) was recorded");

        // 分裂中途死掉的随从立刻出池：场上只剩一只 1 血随从时，第一点就把它打死，
        // 剩下的 9 点没有目标可落（引擎的分裂配方逐点结死亡），吸血只回实际打出的 1 点。
        game = NewGame();
        player = game.Player1;
        var frail = Summon(player, "CS2_168");     // 2/1：第一点就把它打死
        player.Hero.TakeDamage(player.Hero, 10);
        SetHand(game, player, "TOY_500");
        Play(player, "TOY_500");
        Check(frail.Zone.Type == Zone.GRAVEYARD, "the lone 1-Health minion died to the first point of the split");
        Check(player.Hero.Health == player.Hero.BaseHealth - 9,
            "a minion that dies mid-split stops absorbing (only 1 point landed, hero healed 1)");
    }

    // 雪落守护者（AV_255）：战吼冻结所有其他随从，自己不冻。
    private static void SnowfallGuardian()
    {
        var game = NewGame();
        var player = game.Player1;
        var mine = Summon(player, "CS2_172");
        var enemy1 = Summon(game.Player2, "CS2_172");
        var enemy2 = Summon(game.Player2, "CS2_120");
        SetHand(game, player, "AV_255", "CS2_168");
        Play(player, "AV_255");
        Check(mine[GameTag.FROZEN] == 1 && enemy1[GameTag.FROZEN] == 1 && enemy2[GameTag.FROZEN] == 1,
            "every other minion on both boards is frozen");
        Check(player.BoardZone.First(m => m.Card.Id == "AV_255")[GameTag.FROZEN] != 1,
            "Snowfall Guardian itself is not frozen");
    }

    // 艳丽的金刚鹦鹉（DED_509）：战吼重复上一个战吼（工程师学徒的抽牌）。
    private static void BrilliantMacaw()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "EX1_015", "DED_509", "CS2_168");
        DeckOfOnly(player, "CS2_168", "CS2_120");
        Play(player, "EX1_015");
        Check(CountIn(player, "CS2_168") == 2, "Novice Engineer's battlecry drew a card (hand's copy plus the drawn one)");
        Play(player, "DED_509");
        Check(CountIn(player, "CS2_120") == 1 && player.DeckZone.Count == 0,
            "Brilliant Macaw repeated the last battlecry and drew the second card");
    }

    // 伯尔纳·锤喙（SW_115）：每打出一个战吼随从，重演本回合的第一个战吼。
    private static void BolnerHammerbeak()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "SW_115", "EX1_015", "EX1_015", "CS2_168");
        DeckOfOnly(player, "CS2_168", "CS2_120", "CS2_179", "CS2_182");
        Play(player, "SW_115");
        Check(player.DeckZone.Count == 4, "playing Bolner (no battlecry) repeats nothing");
        Play(player, "EX1_015");
        Play(player, "EX1_015");
        Check(player.DeckZone.Count == 0,
            "each battlecry minion played made Bolner repeat the first battlecry of the turn (two draws per play)");
    }

    // 原初地下城历险家（WC_005）：抽一张法术；自然法术再抽一张元素。
    private static void PrimalDungeoneer()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "WC_005", "CS2_168");
        DeckOfOnly(player, "CS2_029", "CS2_033");     // 火球（火焰）在上：只抽法术
        Play(player, "WC_005");
        Check(CountIn(player, "CS2_029") == 1 && CountIn(player, "CS2_033") == 0,
            "a non-Nature spell drew no Elemental");
        SetHand(game, player, "WC_005", "CS2_168");
        DeckOfOnly(player, "EX1_259", "CS2_033");     // 闪电风暴（自然）在上：再抽元素
        Play(player, "WC_005");
        Check(CountIn(player, "EX1_259") == 1 && CountIn(player, "CS2_033") == 1,
            "a Nature spell also drew the Elemental");
    }

    // 湍流元素特布勒斯（WORK_013）：手牌、牌库、战场上的所有战吼随从 +1/+1。
    private static void Turbulus()
    {
        var game = NewGame();
        var player = game.Player1;
        var board = Summon(player, "EX1_015");
        SetHand(game, player, "WORK_013", "EX1_015", "CS2_172");
        DeckOfOnly(player, "EX1_015");
        Play(player, "WORK_013");
        Check(InHand(player, "EX1_015")[GameTag.ATK] == 2 && InHand(player, "EX1_015")[GameTag.HEALTH] == 2,
            "the Battlecry minion in hand got +1/+1");
        var deckCopy = player.DeckZone.Single(c => c.Card.Id == "EX1_015");
        Check(deckCopy[GameTag.ATK] == 2 && deckCopy[GameTag.HEALTH] == 2, "the Battlecry minion in the deck got +1/+1");
        Check(board[GameTag.ATK] ==2 && board.Health == 2, "the Battlecry minion on the board got +1/+1");
        var self = player.BoardZone.First(m => m.Card.Id == "WORK_013");
        Check(self[GameTag.ATK] == 3 && self[GameTag.HEALTH] == 3, "Turbulus itself is not buffed (all OTHER Battlecry minions)");
        Check(InHand(player, "CS2_172")[GameTag.ATK] == 3, "the non-Battlecry minion in hand was untouched");
    }

    // 荷利戴医生（WW_010）+ 九蛙魔杖（WW_010t）+ 蛙（WW_010hexfrog）：
    // 无重复的牌表装备魔杖；每次英雄攻击后召唤一只更大的嘲讽蛙。
    private static void DoctorHollidaeAndStaff()
    {
        // 「开局没有相同的牌」看的是开局牌表（Controller.DeckCards），所以两局分别用带重复/无重复的牌表开。
        var game = NewGame(deck1: DeckOf("CS2_168", "CS2_168", "CS2_120", "CS2_179", "CS2_182", "CS2_186", "CS2_200"));
        var player = game.Player1;
        var opponent = game.Player2;
        SetHand(game, player, "WW_010", "CS2_168");
        Play(player, "WW_010");
        Check(player.Hero.Weapon == null, "a starting deck with duplicates equips no Staff");

        game = NewGame(deck1: DeckOf("CS2_168", "CS2_120", "CS2_121", "CS2_179", "CS2_182", "CS2_186", "CS2_200", "CS2_033"));
        player = game.Player1;
        opponent = game.Player2;
        SetHand(game, player, "WW_010", "CS2_168");
        Play(player, "WW_010");
        Check(player.Hero.Weapon?.Card.Id == "WW_010t", "a duplicate-free starting deck equips the Staff of the Nine Frogs");

        HeroAttack(player, opponent.Hero);
        var frog = player.BoardZone.Single(m => m.Card.Id == "WW_010hexfrog");
        Check(frog[GameTag.ATK] ==1 && frog.Health == 1 && frog[GameTag.TAUNT] == 1, "the first frog is a 1/1 with Taunt");
        Check(game.Process(EndTurnTask.Any(player)), "ending the turn is accepted");
        Check(game.Process(EndTurnTask.Any(opponent)), "ending the opponent's turn is accepted");
        HeroAttack(player, opponent.Hero);
        frog = player.BoardZone.Where(m => m.Card.Id == "WW_010hexfrog").OrderBy(m => m.Id).Last();
        Check(player.BoardZone.Count(m => m.Card.Id == "WW_010hexfrog") == 2 && frog[GameTag.ATK] ==2 && frog.Health == 2,
            "each frog is bigger than the last (2/2)");
    }

    // 砾岩旅伴（WON_090）+ Pebbled（WON_090e）：抽一张过载牌；下回合开始欠的过载被解锁。
    private static void PebblyPage()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "WON_090", "CS2_168");   // 手上不放过载牌，抽的那张只来自牌库
        DeckOfOnly(player, "WW_382");
        Play(player, "WON_090");
        Check(CountIn(player, "WW_382") == 1, "Pebbly Page drew the Overload card from the deck");
        Play(player, "WW_382");
        Check(player.OverloadOwed == 2, "playing the Overload card owed 2 crystals");
        Check(game.Process(EndTurnTask.Any(player)), "ending the turn is accepted");
        Check(game.Process(EndTurnTask.Any(game.Player2)), "ending the opponent's turn is accepted");
        Check(player.OverloadLocked == 0, "the owed crystals were unlocked at the start of the next turn");
        Check(player.RemainingMana == player.BaseMana, "no mana was lost to the overload");
    }

    // 冷风（AV_266）：冻结一个随从，抽一张牌。
    private static void Windchill()
    {
        var game = NewGame();
        var player = game.Player1;
        var minion = Summon(game.Player2, "CS2_172");
        SetHand(game, player, "AV_266");
        DeckOfOnly(player, "CS2_168");
        Play(player, "AV_266", minion.Id);
        Check(minion[GameTag.FROZEN] == 1, "Windchill froze the minion");
        Check(CountIn(player, "CS2_168") == 1, "Windchill drew a card");
    }

    // 核心版风怒（CORE_CS2_039）。
    private static void CoreWindfury()
    {
        var game = NewGame();
        var player = game.Player1;
        var minion = Summon(player, "CS2_172");
        SetHand(game, player, "CORE_CS2_039", "CS2_168");
        Play(player, "CORE_CS2_039", minion.Id);
        Check(minion[GameTag.WINDFURY] == 1, "Core Windfury gave the minion Windfury");
    }

    // 核心版石化武器（CORE_CS2_045）。
    private static void CoreRockbiter()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "CORE_CS2_045", "CS2_168");
        Play(player, "CORE_CS2_045", player.Hero.Id);
        Check(player.Hero[GameTag.ATK] == 3, "Core Rockbiter Weapon gave the hero +3 Attack");
    }

    // 三角测量（GDB_451）：从牌库发现一张法术，把它的 3 张复制洗进牌库。
    private static void Triangulate()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "GDB_451", "CS2_168");
        DeckOfOnly(player, "CS2_023", "CS2_029");
        Play(player, "GDB_451");
        var offers = Offers(player);
        Check(player.Choice != null && offers.Length == 2 && offers.All(p => p.Card.Type == CardType.SPELL),
            "Triangulate offers the deck's spells (two distinct ones here)");
        var chosenId = offers[0].Card.Id;
        // 卡面说「发现」：选完发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(player);
        Answer(player, offers[0].Id);
        listener.Remove();
        Check(listener.Raised == 1 && listener.LastSenderId == offers[0].Id,
            $"the pick raises the after-Discover event once with the picked card: {listener.Raised}, sender {listener.LastSenderId}");
        Check(CountIn(player, chosenId, deck: true) == 4, "the deck holds the discovered spell 4 times (original + 3 copies)");
    }

    // 拍卖行木槌（SW_025）：英雄攻击后，手牌里一张战吼随从便宜 1 点（这里只有一张候选，随机也唯一）。
    private static void AuctionhouseGavel()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "SW_025", "EX1_015", "CS2_168");
        DeckOfOnly(player, "CS2_168");
        Play(player, "SW_025");
        Check(InHand(player, "EX1_015").Cost == 2, "the Battlecry minion starts at its printed cost");
        HeroAttack(player, game.Player2.Hero);
        Check(InHand(player, "EX1_015").Cost == 1, "after the hero attacked, the Battlecry minion costs 1 less");
    }

    // 童话林地（TOY_507）：地标激活抽一张战吼随从，便宜 1 点。
    private static void FairyTaleForest()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "TOY_507", "CS2_168");
        DeckOfOnly(player, "EX1_015", "CS2_168");
        Play(player, "TOY_507");
        var location = player.BoardZone.GetLocations().Single(l => l.Card.Id == "TOY_507");
        Check(game.Process(new ActivateLocationTask(player, location)), "activating the location is accepted");
        Check(CountIn(player, "EX1_015") == 1 && InHand(player, "EX1_015").Cost == 1,
            "the location drew a Battlecry minion whose cost is 1 less");
    }

    // 间歇热泉（TSC_637）：对一个随从 2 点伤害；探底。
    private static void ScaldingGeyser()
    {
        var game = NewGame();
        var player = game.Player1;
        var minion = Summon(game.Player2, "CS2_168");    // 2/1
        SetHand(game, player, "TSC_637", "CS2_168");
        DeckOfOnly(player, "CS2_168", "CS2_120", "CS2_179");
        Play(player, "TSC_637", minion.Id);
        Check(minion.Damage == 2, "Scalding Geyser dealt 2 to the minion");
        var offers = Offers(player);
        Check(player.Choice != null && offers.Length == 3, "the dredge offers the bottom three cards");
        Answer(player, offers[0].Id);
        Check(minion.Zone.Type == Zone.GRAVEYARD, "the minion died once the pending dredge choice was answered");
        Check(DeckTop(player).Card.Id == offers[0].Card.Id, "the chosen dredge card went back on top of the deck");
    }

    // 步移山丘（WW_382）：突袭、吸血、超级风怒（卡表漏了，代码补上）、过载（2）；4/16。
    private static void WalkingMountain()
    {
        var card = Cards.FromId("WW_382");
        Check(card[GameTag.RUSH] == 1 && card[GameTag.LIFESTEAL] == 1 && card[GameTag.MEGA_WINDFURY] == 1
                && card.Overload == 2,
            "Walking Mountain carries Rush, Lifesteal, Mega-Windfury and Overload (2)");
        var game = NewGame();
        var minion = Summon(game.Player1, "WW_382");
        Check(minion[GameTag.ATK] ==4 && minion.Health == 16, "Walking Mountain is a 4/16");
    }

    // 鲜活孢子（BT_101）+ Glowcapped（BT_101e）：所有随从获得「亡语：再次召唤本随从」。
    private static void VividSpores()
    {
        var game = NewGame();
        var player = game.Player1;
        var minion = Summon(player, "CS2_172");
        SetHand(game, player, "BT_101", "CS2_168");
        Play(player, "BT_101");
        Check(minion[GameTag.DEATHRATTLE] == 1, "Vivid Spores gave the minion a Deathrattle");
        minion.TakeDamage(player.Hero, 99);
        game.DeathProcessingAndAuraUpdate();
        var again = player.BoardZone.Single(m => m.Card.Id == "CS2_172");
        Check(again.Id != minion.Id && again[GameTag.ATK] ==3 && again.Health == 2,
            "the minion was resummoned as a fresh 3/2");
    }

    // 罪犯列队（CORE_REV_517）：选一个友方随从召唤 3 个复制；过载（2）。
    private static void CriminalLineup()
    {
        var game = NewGame();
        var player = game.Player1;
        var minion = Summon(player, "CS2_172");
        SetHand(game, player, "CORE_REV_517", "CS2_168");
        Play(player, "CORE_REV_517", minion.Id);
        Check(player.BoardZone.Count(m => m.Card.Id == "CS2_172") == 4, "the minion plus 3 copies are on the board");
        Check(player.OverloadOwed == 2, "Overload (2) was recorded");
    }

    // 强行透支（CORE_SW_114）：解锁过载的结晶并对目标造成等量伤害（这里 2+1=3）。
    private static void Overdraft()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        player.OverloadLocked = 2;
        player.OverloadOwed = 1;
        SetHand(game, player, "CORE_SW_114", "CS2_168");
        Play(player, "CORE_SW_114", opponent.Hero.Id);
        Check(player.OverloadLocked == 0 && player.OverloadOwed == 0, "Overdraft unlocked both locked and owed crystals");
        Check(opponent.Hero.Health == opponent.Hero.BaseHealth - 3, "Overdraft dealt the unlocked 3 to the target");
    }

    // 爵士贝斯（ETC_813）+ Electric Slide（ETC_813e）：亡语让下一张法术便宜（1+过载数）点。
    private static void JazzBass()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        SetHand(game, player, "ETC_813", "WW_382", "CS2_029", "CS2_023");
        DeckOfOnly(player, "CS2_168");
        Play(player, "ETC_813");                        // 装备 3/2 武器
        Play(player, "WW_382");                         // 装备期间过载 2
        Check(player.OverloadOwed == 2, "the overload while equipped was owed");
        HeroAttack(player, opponent.Hero);
        Check(game.Process(EndTurnTask.Any(player)), "ending the turn is accepted");
        Check(game.Process(EndTurnTask.Any(opponent)), "ending the opponent's turn is accepted");
        HeroAttack(player, opponent.Hero);
        Check(player.Hero.Weapon == null, "the Jazz Bass died after its durability ran out");
        Check(InHand(player, "CS2_029").Cost == 1,
            "the next spell costs 3 less (1 + 2 overloads while equipped); actual: " + InHand(player, "CS2_029").Cost
            + ", weapon: " + (player.Hero.Weapon?.Card.Id ?? "none"));
        Play(player, "CS2_029", opponent.Hero.Id);      // 4 费火球只花 1 点
        Check(opponent.Hero.Health == opponent.Hero.BaseHealth - 12, "the fireball (6) and the two attacks (3+3) hit the hero");
        Check(InHand(player, "CS2_023").Cost == 3, "after the first spell was cast the discount is gone");
    }

    // 星云（GDB_479）：发现两个 8 费随从，带嘲讽和扰魔召唤。
    private static void Nebula()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "GDB_479", "CS2_168");
        Play(player, "GDB_479");
        var offers = Offers(player);
        Check(player.Choice != null && offers.Length >= 1
                && offers.All(p => p.Card.Type == CardType.MINION && p.Card.Cost == 8),
            $"Nebula discovers 8-Cost minions ({offers.Length} offered)");
        var chosenId = offers[0].Card.Id;
        // 卡面说「发现」（近似：两次发现合成一次，见类说明）：这一次选择答完发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(player);
        Answer(player, offers[0].Id);
        listener.Remove();
        Check(listener.Raised == 1 && listener.LastSenderId == offers[0].Id,
            $"the pick raises the after-Discover event once with the picked card: {listener.Raised}, sender {listener.LastSenderId}");
        Check(player.BoardZone.Count == 2 && player.BoardZone.All(m => m.Card.Id == chosenId),
            "the chosen 8-Cost minion was summoned twice (single-discover approximation)");
        Check(player.BoardZone.All(m => m[GameTag.TAUNT] == 1 && m[GameTag.CANT_BE_TARGETED_BY_SPELLS] == 1
                && m[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] == 1),
            "the summoned minions have Taunt and Elusive");
    }

    // 投资良机（SW_095）：抽一张过载牌。
    private static void InvestmentOpportunity()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "SW_095", "CS2_168");
        DeckOfOnly(player, "CS2_168", "TOY_500");    // 顶上先是一张非过载牌
        Play(player, "SW_095");
        Check(CountIn(player, "TOY_500") == 1,
            "Investment Opportunity drew the Overload card past the non-Overload one on top of it");
    }

    // 星空祈愿（TOY_877）：手牌、牌库、战场上的所有随从 +2/+3。
    private static void WishUponAStar()
    {
        var game = NewGame();
        var player = game.Player1;
        var board = Summon(player, "CS2_172");
        SetHand(game, player, "TOY_877", "CS2_172", "CS2_120");
        DeckOfOnly(player, "CS2_172");
        Play(player, "TOY_877");
        Check(InHand(player, "CS2_172")[GameTag.ATK] == 5 && InHand(player, "CS2_172")[GameTag.HEALTH] == 5,
            "the minion in hand got +2/+3 (3/2 to 5/5)");
        Check(board[GameTag.ATK] ==5 && board.Health == 5, "the minion on the board got +2/+3");
        Check(player.DeckZone.Single(c => c.Card.Id == "CS2_172")[GameTag.ATK] == 5, "the deck copy got +2/+3");
        Check(InHand(player, "CS2_120")[GameTag.ATK] == 4 && InHand(player, "CS2_120")[GameTag.HEALTH] == 6,
            "the other minion in hand got +2/+3 as well (2/3 to 4/6)");
    }

    // 风暴之眼（YOD_041）+ 拦路风暴（YOD_041t）：召唤三个 5/6 嘲讽元素；过载（3）。
    private static void EyeOfTheStorm()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "YOD_041", "CS2_168");
        Play(player, "YOD_041");
        Check(player.BoardZone.Count == 3 && player.BoardZone.All(m => m.Card.Id == "YOD_041t"
                && m[GameTag.ATK] ==5 && m.Health == 6 && m[GameTag.TAUNT] == 1),
            "three 5/6 Taunt Stormblockers were summoned");
        Check(player.OverloadOwed == 3, "Overload (3) was recorded");
    }

    // ---- 冒烟局 ----

    // 冒烟局：两副牌表都由这一批能打出的牌加填充牌组成（填充牌是 CS2_172 血沼迅猛龙和 CS2_182 雪人），
    // 萨满英雄，贪心对贪心、固定种子，先手轮流。每一步之后查不变量，每局都要打完、有一边赢（或平局），
    // 这一批每张牌至少被打出过一次。
    private static void Smoke()
    {
        var all = SmokeDeck("shaman all",
            ("VAC_323", 1), ("DED_509", 1), ("NX2_009", 1), ("TOY_500", 1), ("AV_255", 1), ("GIFT_06", 1),
            ("CORE_GIFT_06", 1), ("SW_115", 1), ("WC_005", 1), ("WORK_013", 1), ("WW_010", 1), ("WON_090", 1),
            ("AV_266", 1), ("CORE_CS2_039", 1), ("CORE_CS2_045", 1), ("GDB_451", 1), ("SW_025", 1), ("TOY_507", 1),
            ("TSC_637", 1), ("WW_382", 1), ("BT_101", 1), ("CORE_REV_517", 1), ("CORE_SW_114", 1), ("ETC_813", 1),
            ("GDB_479", 1), ("SW_095", 1), ("TOY_877", 1), ("YOD_041", 1), ("CS2_172", 1), ("CS2_182", 1));
        foreach (var deck in new[] { all })
            Check(deck.Cards.Count == 30 && deck.Cards.All(card => card.Implemented),
                $"the deck list {deck.Id} holds 30 cards, each with a behaviour: {deck.Cards.Count} cards");

        var played = new Dictionary<string, int>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        for (int seed = 1; seed <= SmokeSeeds; seed++)
        {
            var spec = new GameSpec(all, all, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) =>
                {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                },
                check: true);
            Check(result.Finished, $"greedy smoke game, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2, $"greedy smoke game, seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  {SmokeSeeds} smoke games (batch deck mirror) in {clock.Elapsed.TotalSeconds:F1} s:"
            + $" player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}");
        var never = BatchCards.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in {SmokeSeeds} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  every card of the batch was played; the least played one was played {BatchCards.Min(id => played[id])} times");
    }

    // 用引擎自带的 DeckSerializer 拼一副牌表字符串（和游戏里复制出来的一样），再照模拟器的入口读回 DeckList。
    private static LeagueSim.DeckList SmokeDeck(string id, params (string Card, int Count)[] cards)
    {
        var deck = new Deck { HeroDbfId = Cards.FromId("HERO_02").AssetId, Format = FormatType.FT_WILD };
        foreach (var (card, count) in cards) deck.CardDbfIds[Cards.FromId(card).AssetId] = count;
        return LeagueSim.DeckList.FromCode(DeckSerializer.Serialize(deck, false), id, id);
    }
}
