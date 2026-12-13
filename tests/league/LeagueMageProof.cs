using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 法师（第 15 批）27 张联赛卡的行为，登记在 Sets/League/LeagueCards.cs。
// 每张卡按文本钉住数值、目标和触发时机；最后是一段冒烟局：双方用「这一批加填充牌」的牌表贪心对贪心打若干局。
// MAW_006（异议）和 REV_504（脱罪力证）没有行为：分别缺「反制随从打出」和「英雄受伤上限」的引擎机制，
// 详见本轮结果汇报。ULD_726（远古之谜）已在别的批次做完。
// 帮助函数照 LeagueWarrior1Proof，对局两边都是法师英雄（HERO_08，英雄技能火冲）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueMageProof
{
    // 这一批写了行为的 27 张卡。
    private static readonly string[] Batch = {
        "BAR_748", "TOY_037", "ETC_532", "GIFT_02", "MIS_302", "RLK_546", "RLK_547", "SW_108",
        "TTN_085", "TTN_478", "VAC_428", "VAC_522", "DED_515", "BAR_546", "BT_006", "BT_021",
        "JAM_001", "SW_107", "TOY_373", "TOY_378", "TSC_087", "VAC_520", "VAC_524", "VAC_953",
        "WORK_063", "WW_430", "SW_110"
    };

    [GroupProof("league-mage")]
    internal static void Run()
    {
        Registered();
        VardenDawngrasp();
        HiddenObjects();
        Rewind();
        JainasGift();
        BuyOneGetOneFreeze();
        VastWisdom();
        PrismaticElemental();
        FirstFlame();
        WisdomOfNorgannon();
        InquisitiveCreation();
        GoWithTheFlow();
        TidePools();
        GreySageParrot();
        Wildfire();
        Evocation();
        FontOfPower();
        CostumedSinger();
        FireSale();
        PuzzlemasterKhadgar();
        GalacticProjectionOrb();
        CommanderSivara();
        SeabreezeChalice();
        KingTide();
        RisingWaves();
        PortalmancerSkyla();
        TaethelanBloodwatcher();
        Ignite();
        Smoke();
        Console.WriteLine("PASS league mage: Varden freezes each enemy minion and deals 4 to the already frozen ones;"
            + " Hidden Objects discovers a Secret at Cost 1; Rewind discovers a copy of each distinct spell cast this game;"
            + " Jaina's Gift discovers a Temporary Frostbolt, Arcane Intellect or Fireball; Buy One Get One Freeze freezes a"
            + " minion and summons a frozen copy; Vast Wisdom discovers two spells of Cost 3 or less with swapped Costs;"
            + " Prismatic Elemental discovers any-class spell one cheaper; First Flame deals 2 and adds Second Flame;"
            + " Wisdom of Norgannon draws 2 and costs one less per distinct spell school cast;"
            + " Inquisitive Creation pings enemy minions for 1 plus that count; Go with the Flow freezes enemies and gives"
            + " friends Spell Damage +1; Tide Pools discovers a spell of Cost 3 or less and reopens after each friendly cast;"
            + " Grey Sage Parrot repeats the last spell of Cost 6 or more; Wildfire stacks hero power damage per cast;"
            + " Evocation fills the hand with temporary Mage spells; Font of Power keeps all three without deck minions;"
            + " Costumed Singer draws a Secret at end of turn; Fire Sale deals 3 to all minions;"
            + " Puzzlemaster Khadgar equips the Wisdomball that casts and loses Durability;"
            + " the Projection Orb recasts one spell per Cost with enemy targets; Commander Sivara returns the three spells"
            + " cast while held; Seabreeze Chalice deals 2 split and pours the next Drink; King Tide sets both hands' spells"
            + " to 5 until the caster's next turn ends; Rising Waves repeats when nothing died; Portalmancer Skyla swaps the"
            + " hand's cheapest and priciest spells; Tae'thelan discounts cards that didn't start in the deck;"
            + " Ignite deals 2 and shuffles a stronger Ignite; smoke games finish with the invariants holding and every card played");
    }

    // ------------------------------------------------------------------ 帮助函数

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    // 两边都是法师英雄（HERO_08，英雄技能「火焰冲击」）的联赛对局，其余同 LeagueCardsProof.NewGame：
    // 固定种子、不洗牌、跳过换牌，到一号玩家第一回合的行动阶段。开局照常发牌并在回合开始各抽一张。
    private static Game NewGame(IEnumerable<Card> deck1 = null, IEnumerable<Card> deck2 = null,
        IEnumerable<string> hand1 = null, IEnumerable<string> hand2 = null)
    {
        var mage = Cards.FromId("HERO_08");
        var deck = Copies("CS2_168", 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroCard = mage, Player1HeroClass = CardClass.MAGE,
            Player2HeroCard = mage, Player2HeroClass = CardClass.MAGE,
            Player1StartingHand = hand1?.ToList(), Player1Deck = (deck1 ?? deck).ToList(),
            Player2StartingHand = hand2?.ToList(), Player2Deck = (deck2 ?? deck).ToList() });
        game.StartGame();
        return game;
    }

    // 把 player 的手牌换成 ids（从左到右）。原来手里的牌（开局发到的）挪到牌库底，牌库顶的顺序不变。
    private static void SetHand(Game game, Controller player, params string[] ids)
    {
        foreach (var card in player.HandZone.ToArray())
            player.DeckZone.Add(player.HandZone.Remove(card), 0);
        foreach (var id in ids)
            Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId(id)));
    }

    // 往 player 的牌库顶上依次放 ids：先放的在下面，最后放的在最上面（下一次抽牌抽到它）。
    private static void PutOnTop(Controller player, params string[] idsBottomUp)
    {
        foreach (var id in idsBottomUp)
            Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone);
    }

    // 直接放进玩家的战场，写法同 LeagueCardsProof.Summon。
    private static Minion Summon(Controller owner, string id)
    {
        var game = owner.Game;
        var minion = (Minion)Entity.FromCard(owner, Cards.FromId(id));
        Generic.SummonBlock(game, minion, -1, null);
        game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    // 从一号玩家手里打出 id；target 是目标实体的编号，-1 表示无目标。法力顶满。
    private static void Play(Game game, string id, int target = -1)
    {
        var player = game.Player1;
        var source = InHand(player, id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    // 对一号玩家施放英雄技能，打给 target。
    private static void UseHeroPower(Game game, int target)
    {
        var player = game.Player1;
        player.BaseMana = 10; player.UsedMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER
            && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal hero power missing");
        Check(game.Process(task), "legal hero power rejected");
    }

    private static void Pass(Game game, Controller player) =>
        Check(game.Process(EndTurnTask.Any(player)), "end turn is accepted");

    // 此刻挂着的发现选择；玩家按选项下标作答。
    private static PendingDecision OnePending(Game game)
    {
        var pending = game.GetPendingDecisions();
        Check(pending.Count == 1, $"exactly one decision is pending, got {pending.Count}");
        return pending[0];
    }

    private static void Answer(Game game, int index)
    {
        var pending = OnePending(game);
        int option = pending.Options[index].EntityId;
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { option }),
                out string error), "answering the discover succeeds: " + error);
    }

    // 挂起选择里第 index 个选项的实体。
    private static IPlayable Option(Game game, int index) =>
        game.IdEntityDic[OnePending(game).Options[index].EntityId];

    // 登记核对：这一批的每张卡（含衍生物）都有行为；跳过的 Solid Alibi 和异议后来都补上了，各有自己的 card proof。
    private static void Registered()
    {
        foreach (var id in Batch.Concat(new[] { "BAR_546e", "TOY_373t", "VAC_520t", "VAC_520t2", "VAC_524e", "VAC_524e2", "VAC_428e" }))
            Check(Cards.FromId(id).Implemented, "league mage card has a behaviour: " + id);
        Check(Cards.FromId("MAW_006").Implemented, "Objection! has a behaviour since E16 (Actions/CounterRules; proof card-MAW_006)");
        Check(Cards.FromId("REV_504").Implemented, "Solid Alibi has a behaviour since 2026-12-13 (Actions/DamageCapRules; proof card-REV_504)");
    }

    // ------------------------------------------------------------------ 逐卡检查

    // 瓦尔登·晨拥（BAR_748）：逐个敌方随从分支——已冻结的吃 4 点，其余冻结。
    private static void VardenDawngrasp()
    {
        var game = NewGame();
        var a = Summon(game.Player2, "CS2_179");
        var b = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "BAR_748");
        Play(game, "BAR_748");
        Check(a[GameTag.FROZEN] == 1 && b[GameTag.FROZEN] == 1 && a.Damage == 0 && b.Damage == 0,
            "Varden freezes all enemy minions without damage when none was frozen");

        game = NewGame();
        var frozen = Summon(game.Player2, "CS2_179");
        var fresh = Summon(game.Player2, "CS2_179");
        frozen[GameTag.FROZEN] = 1;
        SetHand(game, game.Player1, "BAR_748");
        Play(game, "BAR_748");
        Check(frozen.Damage == 4 && fresh.Damage == 0, "the already frozen minion takes 4 instead");
        Check(frozen[GameTag.FROZEN] == 1 && fresh[GameTag.FROZEN] == 1, "both stay frozen");
    }

    // 寻物解谜（TOY_037）：发现的三个选项都是奥秘，回答后选中的进手牌、费用置 1。
    private static void HiddenObjects()
    {
        var game = NewGame();
        SetHand(game, game.Player1, "TOY_037");
        Play(game, "TOY_037");
        var options = game.GetPendingDecisions().Single().Options.Select(o => o.EntityId)
            .Select(id => game.IdEntityDic[id]).ToArray();
        Check(options.Length == 3 && options.All(o => o[GameTag.SECRET] == 1),
            "the three offers are Secrets");
        Answer(game, 0);
        var chosen = options[0];
        var inHand = game.Player1.HandZone.FirstOrDefault(c => c.Card.Id == chosen.Card.Id);
        Check(inHand != null, "the chosen Secret is in hand");
        Check(inHand != null && inHand.Cost == 1, $"the chosen Secret costs 1: {inHand?.Cost}");
    }

    // 倒带（ETC_532）：施放过的法术按定义去重进发现；本牌自己不在其中；一场没施放过就不开选择。
    private static void Rewind()
    {
        var game = NewGame();
        var enemy = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "CS2_023", "CS2_026", "ETC_532");
        Play(game, "CS2_023");
        Play(game, "CS2_026");
        Play(game, "ETC_532");
        var offers = game.GetPendingDecisions().Single().Options.Select(o => o.EntityId)
            .Select(id => game.IdEntityDic[id].Card.Id).OrderBy(id => id).ToArray();
        Check(offers.SequenceEqual(new[] { "CS2_023", "CS2_026" }),
            $"the offers are exactly the distinct spells cast this game: [{string.Join(", ", offers)}]");
        var chosenId = Option(game, 0).Card.Id;
        // 卡面说「发现」：选完发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(game.Player1);
        MechanicProof.AnswerRaisesDiscoverEvent(game, game.Player1, listener, p => p.Card.Id == chosenId);
        listener.Remove();
        Check(game.Player1.HandZone.Any(c => c.Card.Id == chosenId),
            "the answered copy is in hand: " + chosenId);

        game = NewGame();
        SetHand(game, game.Player1, "ETC_532");
        Play(game, "ETC_532");
        Check(game.GetPendingDecisions().Single().Kind == DecisionKind.Options && game.Player1.HandZone.IsEmpty,
            "no casts this game: Rewind opens no choice and does nothing");
    }

    // 吉安娜的礼物（GIFT_02）：三个固定选项，选中的进手牌且是临时牌。
    private static void JainasGift()
    {
        var game = NewGame();
        SetHand(game, game.Player1, "GIFT_02");
        Play(game, "GIFT_02");
        var offers = game.GetPendingDecisions().Single().Options.Select(o => o.EntityId)
            .Select(id => game.IdEntityDic[id].Card.Id).OrderBy(id => id).ToArray();
        Check(offers.SequenceEqual(new[] { "CS2_023", "CS2_024", "CS2_029" }),
            $"the offers are exactly Frostbolt, Arcane Intellect and Fireball: [{string.Join(", ", offers)}]");
        var chosenId = Option(game, 0).Card.Id;
        // 卡面说「发现」（固定三张也是发现）：选完发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(game.Player1);
        MechanicProof.AnswerRaisesDiscoverEvent(game, game.Player1, listener, p => p.Card.Id == chosenId);
        listener.Remove();
        var inHand = game.Player1.HandZone.Single();
        Check(inHand.Card.Id == chosenId, "the chosen spell is in hand: " + inHand.Card.Id);
        Check(TemporaryRules.IsTemporary(inHand), "the chosen spell is Temporary");

        // 选择挂起期间手牌满了：选中的那张进不了手牌，被烧掉；不抛异常，对局照常进行。
        // 2026-12-11 冒烟局种子 29：先给它标临时才想起它不在手牌里，抛了 ArgumentException。
        game = NewGame(Copies("CS2_168", 30), Copies("CS2_168", 30));
        SetHand(game, game.Player1, "GIFT_02", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168",
            "CS2_168", "CS2_168", "CS2_168", "CS2_168");
        Play(game, "GIFT_02");
        var option = Option(game, 0);
        Generic.AddHandPhase(game.Player1, Entity.FromCard(game.Player1, Cards.FromId("CS2_168")));   // 选择挂起时手牌又满了
        Answer(game, 0);
        Check(game.Player1.HandZone.Count == 10 && game.Player1.HandZone.All(c => c.Card.Id == "CS2_168"),
            $"with a full hand the discovered spell does not enter it: [{string.Join(", ", HandIds(game.Player1))}]");
        Check(option.Zone != game.Player1.HandZone, "the discovered spell is burnt instead: zone " + option.Zone);
        Play(game, "CS2_168");
        Check(game.Player1.BoardZone.Count == 1, "the game goes on after the burnt discover");
    }

    // 买一冻一（MIS_302）：目标冻结，召唤一个被冻结的复本到我方场上。
    private static void BuyOneGetOneFreeze()
    {
        var game = NewGame();
        var target = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "MIS_302");
        Play(game, "MIS_302", target.Id);
        Check(target[GameTag.FROZEN] == 1, "the target minion is frozen");
        var copy = game.Player1.BoardZone.Single(m => m.Card.Id == "CS2_179");
        Check(copy[GameTag.FROZEN] == 1, "the summoned copy is frozen");
    }

    // 广阔智慧（RLK_546）：两次发现费用 (3) 以下的法术，两张的费用互换后进手牌。
    private static void VastWisdom()
    {
        var game = NewGame();
        SetHand(game, game.Player1, "RLK_546");
        Play(game, "RLK_546");
        var firstOffers = game.GetPendingDecisions().Single().Options.Select(o => o.EntityId)
            .Select(id => game.IdEntityDic[id]).ToArray();
        Check(firstOffers.Length == 3 && firstOffers.All(o => o.Card.Type == CardType.SPELL && o.Card.Cost <= 3),
            "the first discover offers three spells of Cost 3 or less");
        var first = firstOffers[0];
        Answer(game, 0);
        var second = Option(game, 0);
        Check(second.Card.Type == CardType.SPELL && second.Card.Cost <= 3,
            "the second discover offers spells of Cost 3 or less");
        int firstCost = first.Card.Cost, secondCost = second.Card.Cost;
        Answer(game, 0);
        var inHand = game.Player1.HandZone.ToList();
        var firstInHand = inHand.FirstOrDefault(c => c.Card.Id == first.Card.Id);
        var secondInHand = inHand.FirstOrDefault(c => c.Card.Id == second.Card.Id);
        Check(firstInHand != null && secondInHand != null, "both discovered spells are in hand");
        Check(firstInHand != null && secondInHand != null &&
            firstInHand.Cost == secondCost && secondInHand.Cost == firstCost,
            $"the Costs are swapped: {first.Card.Id} {firstCost}->{firstInHand?.Cost}, {second.Card.Id} {secondCost}->{secondInHand?.Cost}");
    }

    // 棱光元素（RLK_547）：战吼发现任意职业的法术，费用减 1 后进手牌。
    private static void PrismaticElemental()
    {
        var game = NewGame();
        SetHand(game, game.Player1, "RLK_547");
        Play(game, "RLK_547");
        var offers = game.GetPendingDecisions().Single().Options.Select(o => o.EntityId)
            .Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.Length == 3 && offers.All(o => o.Card.Type == CardType.SPELL),
            "the battlecry discovers three spells from any class");
        var chosenCard = offers[0].Card;
        Answer(game, 0);
        var inHand = game.Player1.HandZone.FirstOrDefault(c => c.Card.Id == chosenCard.Id);
        Check(inHand != null, "the discovered spell is in hand");
        Check(inHand != null && inHand.Cost == Math.Max(0, chosenCard.Cost - 1),
            $"the discovered spell costs one less: {chosenCard.Cost} -> {inHand?.Cost}");
    }

    // 初始之火（SW_108）：目标吃 2 点、传承之火进手牌；传承之火再打 2 点。
    private static void FirstFlame()
    {
        var game = NewGame();
        var target = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "SW_108");
        Play(game, "SW_108", target.Id);
        Check(target.Damage == 2, "First Flame deals 2 to the minion");
        Check(game.Player1.HandZone.Count == 1 && game.Player1.HandZone[0].Card.Id == "SW_108t",
            "a Second Flame is added to hand");
        Play(game, "SW_108t", target.Id);
        Check(target.Damage == 4, "Second Flame deals 2 as well");
    }

    // 诺甘农的智慧（TTN_085）：费用 5 起步，每个不同派系各减 1。
    private static void WisdomOfNorgannon()
    {
        var game = NewGame();
        var enemy = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "TTN_085", "CS2_024", "CS2_029");
        Check(InHand(game.Player1, "TTN_085").Cost == 5, "Wisdom of Norgannon costs 5 with no school cast");
        Play(game, "CS2_024", enemy.Id);   // 寒冰箭：冰霜派系
        Play(game, "CS2_029", enemy.Id);   // 火球术：火焰派系
        Check(InHand(game.Player1, "TTN_085").Cost == 3, "two schools cast: it costs 3");
        Play(game, "TTN_085");
        Check(game.Player1.HandZone.Count == 2, "Wisdom of Norgannon draws 2 cards");

        game = NewGame();
        enemy = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "TTN_085", "CS2_024");
        Play(game, "CS2_024", enemy.Id);
        Check(InHand(game.Player1, "TTN_085").Cost == 4, "a second Frostbolt of the same school adds nothing");
    }

    // 求知造物（TTN_478）：战吼对所有敌方随从造成 1 加派系种数的伤害。
    private static void InquisitiveCreation()
    {
        var game = NewGame();
        var a = Summon(game.Player2, "CS2_179");
        var b = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "TTN_478");
        Play(game, "TTN_478");
        Check(a.Damage == 1 && b.Damage == 1, "no school cast: 1 damage to all enemy minions");

        game = NewGame();
        a = Summon(game.Player2, "CS2_179");
        b = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "TTN_478", "CS2_024", "CS2_029");
        Play(game, "CS2_024", a.Id);
        Play(game, "CS2_029", a.Id);
        Check(a.Zone.Type == Zone.GRAVEYARD, "the test minion dies to the two spells");
        Play(game, "TTN_478");
        Check(b.Damage == 3, "two schools cast: 3 damage to the surviving enemy minion");
    }

    // 顺水漂流（VAC_428）：敌方随从冻结，友方随从法术伤害 +1。
    private static void GoWithTheFlow()
    {
        var game = NewGame();
        var enemy = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "VAC_428");
        Play(game, "VAC_428", enemy.Id);
        Check(enemy[GameTag.FROZEN] == 1, "an enemy minion is frozen");

        var friend = Summon(game.Player1, "CS2_179");
        SetHand(game, game.Player1, "VAC_428");
        Play(game, "VAC_428", friend.Id);
        Check(friend[GameTag.SPELLPOWER] == 1 && game.Player1.CurrentSpellPower == 1,
            "a friendly minion gains Spell Damage +1");
    }

    // 潮汐之池（VAC_522）：激活发现费用 (3) 以下的法术进手牌；己方施放法术之后重新开启。
    private static void TidePools()
    {
        var game = NewGame();
        SetHand(game, game.Player1, "VAC_522");
        Play(game, "VAC_522");
        var location = game.Player1.BoardZone.GetLocations().Single();
        location.IsExhausted = false;
        location[GameTag.LOCATION_ACTION_COOLDOWN] = 0;
        var activate = game.Player1.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION);
        Check(activate != null && game.Process(activate), "the location activation is accepted");
        var offers = game.GetPendingDecisions().Single().Options.Select(o => o.EntityId)
            .Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.Length == 3 && offers.All(o => o.Card.Type == CardType.SPELL && o.Card.Cost <= 3),
            "the activation discovers three spells of Cost 3 or less");
        Answer(game, 0);
        Check(game.Player1.HandZone.Any(c => c.Card.Type == CardType.SPELL),
            "the discovered spell is in hand");
        Check(location[GameTag.LOCATION_ACTION_COOLDOWN] == 1, "the location is on cooldown after the activation");
        SetHand(game, game.Player1, "CS2_026");
        Play(game, "CS2_026");
        Check(location[GameTag.LOCATION_ACTION_COOLDOWN] == 0,
            "casting a spell reopens the location");
    }

    // 灰贤鹦鹉（DED_515）：重复上一个费用 (6) 以上的法术；没有就不重复。
    private static void GreySageParrot()
    {
        var game = NewGame();
        SetHand(game, game.Player1, "DED_515", "CS2_029");
        Play(game, "CS2_029", game.Player2.Hero.Id);   // 火球术 4 费：不够 (6)
        Play(game, "DED_515");
        Check(game.Player2.Hero.Damage == 6, "a 4-cost spell is not repeated: the hero only took Fireball's 6");

        game = NewGame();
        SetHand(game, game.Player1, "DED_515", "EX1_279");
        Play(game, "EX1_279", game.Player2.Hero.Id);   // 烈焰冲击 10 费
        Play(game, "DED_515");
        Check(game.Player2.Hero.Damage == 20, "the 10-cost Pyroblast is repeated onto the enemy hero");
    }

    // 野火（BAR_546）：英雄技能伤害 +1，可叠。
    private static void Wildfire()
    {
        var game = NewGame();
        int before = game.Player2.Hero.Damage;
        SetHand(game, game.Player1, "BAR_546");
        Play(game, "BAR_546");
        UseHeroPower(game, game.Player2.Hero.Id);
        Check(game.Player2.Hero.Damage == before + 2, "after one Wildfire the hero power deals 2");

        game = NewGame();
        before = game.Player2.Hero.Damage;
        SetHand(game, game.Player1, "BAR_546", "BAR_546");
        Play(game, "BAR_546");
        Play(game, "BAR_546");
        UseHeroPower(game, game.Player2.Hero.Id);
        Check(game.Player2.Hero.Damage == before + 3, "two Wildfires stack: the hero power deals 3");
    }

    // 唤醒（BT_006）：手牌填满随机法师法术，全是临时牌。
    private static void Evocation()
    {
        var game = NewGame(Copies("CS2_168", 30), Copies("CS2_168", 30));
        SetHand(game, game.Player1, "BT_006");
        Play(game, "BT_006");
        Check(game.Player1.HandZone.Count == 10, $"the hand is full: {game.Player1.HandZone.Count}");
        // 「是法师法术」按引擎的谓词判（法师牌组能放的卡）：池里有法师、术士双职业的回响 JAM_031，它的职业记的是术士。
        // 2026-12-13 类 A 的十四张卡进池以后随机结果变了，这一手抽到了它，原来按 Class == MAGE 判的那一条不认它。
        Check(game.Player1.HandZone.All(c => SabberStoneCore.Actions.CardClassRules.IsAllowedInDeck(c.Card, CardClass.MAGE)
                && c.Card.Type == CardType.SPELL),
            $"every card is a Mage spell: [{string.Join(", ", HandIds(game.Player1))}]");
        Check(game.Player1.HandZone.All(TemporaryRules.IsTemporary), "every card is Temporary");
    }

    // 能量之泉（BT_021）：牌库没有随从时不开选择，三张法师随从全进手牌；有随从时常规发现。
    private static void FontOfPower()
    {
        var game = NewGame(Copies("CS2_025", 20), Copies("CS2_168", 10));
        SetHand(game, game.Player1, "BT_021");
        Play(game, "BT_021");
        Check(game.GetPendingDecisions().Single().Kind == DecisionKind.Options,
            "no deck minions: no discover opens");
        var minions = game.Player1.HandZone.Where(c => c.Card.Type == CardType.MINION).ToList();
        Check(minions.Count == 3 && minions.All(c => c.Card.Class == CardClass.MAGE),
            $"all three Mage minions are kept: [{string.Join(", ", minions.Select(c => c.Card.Id))}]");

        game = NewGame();
        SetHand(game, game.Player1, "BT_021");
        Play(game, "BT_021");
        var offers = game.GetPendingDecisions().Single().Options.Select(o => o.EntityId)
            .Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.Length == 3 && offers.All(o => o.Card.Type == CardType.MINION && o.Card.Class == CardClass.MAGE),
            "a deck with minions discovers three Mage minions");
        // 卡面说「发现」：选完发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(game.Player1);
        MechanicProof.AnswerRaisesDiscoverEvent(game, game.Player1, listener, p => ReferenceEquals(p, offers[0]));
        listener.Remove();
        Check(game.Player1.HandZone.Count(c => c.Card.Type == CardType.MINION) == 1,
            "the chosen Mage minion is in hand");
    }

    // 盛装歌手（JAM_001）：回合结束抽一张奥秘；牌库没奥秘就不抽。
    private static void CostumedSinger()
    {
        var game = NewGame();
        SetHand(game, game.Player1, "JAM_001");
        PutOnTop(game.Player1, "EX1_287");   // 反制奥秘：牌库里唯一的一张
        Summon(game.Player1, "JAM_001");
        Pass(game, game.Player1);
        Check(HandIds(game.Player1).Contains("EX1_287"),
            $"the end of turn draws the Secret: [{string.Join(", ", HandIds(game.Player1))}]");

        game = NewGame();
        SetHand(game, game.Player1, "JAM_001");
        Summon(game.Player1, "JAM_001");
        Pass(game, game.Player1);
        Check(HandIds(game.Player1).SequenceEqual(new[] { "JAM_001" }),
            "no Secret in the deck: nothing is drawn");
    }

    // 火热促销（SW_107）：对所有随从造成 3 点（吃法强）。
    private static void FireSale()
    {
        var game = NewGame();
        var mine = Summon(game.Player1, "CS2_179");
        var theirs = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "SW_107");
        Play(game, "SW_107");
        Check(mine.Damage == 3 && theirs.Damage == 3, "Fire Sale deals 3 to all minions");
    }

    // 益智大师卡德加（TOY_373）：装备 0/6 的魔法智慧之球；回合结束施放一个法师法术并磨 1 点耐久。
    private static void PuzzlemasterKhadgar()
    {
        var game = NewGame();
        SetHand(game, game.Player1, "TOY_373");
        Play(game, "TOY_373");
        var ball = game.Player1.Hero.Weapon;
        Check(ball != null && ball.Card.Id == "TOY_373t" && ball.Durability == 6 && ball.AttackDamage == 0,
            "the Wisdomball is equipped as a 0/6 weapon");
        Pass(game, game.Player1);
        Check(game.Player1.Hero.Weapon != null && game.Player1.Hero.Weapon.Durability == 5,
            $"the Wisdomball casts a helpful Mage spell and loses 1 Durability: {game.Player1.Hero.Weapon?.Durability}");
    }

    // 星空投影球（TOY_378）：按施放过的每种费用各随机重放一个，目标给敌方。
    private static void GalacticProjectionOrb()
    {
        var game = NewGame();
        var enemy = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "CS2_024", "CS2_029", "TOY_378");
        Play(game, "CS2_024", enemy.Id);   // 3 费：寒冰箭
        Play(game, "CS2_029", enemy.Id);   // 4 费：火球术，随从被击杀
        Play(game, "TOY_378");
        Check(game.Player2.BoardZone.IsEmpty, "the recasts happen after the enemy board is empty");
        Check(game.Player2.Hero.Damage == 9,
            $"one spell of each Cost is recast at the enemy hero: Frostbolt 3 + Fireball 6 = {game.Player2.Hero.Damage}");

        // 敌方场上没有随从时，只能指定随从的冰锥术挑不到敌方目标：改在自己场上的随从里挑，不再空手施放。
        // 2026-12-11 冒烟局种子 17 就是空手施放后，取目标的相邻随从时抛了异常。
        game = NewGame();
        var mine = Summon(game.Player1, "CS2_179");
        SetHand(game, game.Player1, "EX1_275", "TOY_378");
        Play(game, "EX1_275", mine.Id);   // 4 费：冰锥术打在自己的随从身上，冰住并打 1 点
        Play(game, "TOY_378");
        Check(mine[GameTag.FROZEN] == 1 && mine.Damage == 2,
            $"Cone of Cold has no enemy minion to target, so it is recast on my minion: frozen {mine[GameTag.FROZEN]}, damage {mine.Damage}");
        Check(game.Player2.Hero.Damage == 0, "the enemy hero is not a target of the recast: Cone of Cold cannot hit a hero");

        // 一个合法目标都没有：冰锥术落空（引擎对自动施放的既有处理），也不抛异常，对局照常进行。
        game = NewGame();
        mine = Summon(game.Player1, "CS2_179");
        SetHand(game, game.Player1, "EX1_275", "TOY_378", "CS2_029");
        Play(game, "EX1_275", mine.Id);
        mine.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Play(game, "TOY_378");
        Play(game, "CS2_029", game.Player2.Hero.Id);   // 火球术：投影球结算完之后还能照常出牌
        Check(game.Player2.Hero.Damage == 6,
            $"with no minion on either board the recast of Cone of Cold fizzles and the game goes on: {game.Player2.Hero.Damage}");
    }

    // 指挥官西瓦拉（TSC_087）：在手期间施放过三个法术，战吼把它们按顺序置回手牌。
    private static void CommanderSivara()
    {
        var game = NewGame();
        var enemy = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "TSC_087", "CS2_024", "CS2_029", "CS2_023");
        Play(game, "CS2_024", enemy.Id);
        Play(game, "CS2_029", enemy.Id);
        Play(game, "CS2_023");
        Play(game, "TSC_087");
        // 奥术智慧抽的两张 CS2_168 在手牌左边，置回的三张按施放顺序排在右边。
        var tail = HandIds(game.Player1).ToArray();
        Check(tail.Length == 5 && tail[2] == "CS2_024" && tail[3] == "CS2_029" && tail[4] == "CS2_023",
            $"the three spells cast while held come back in cast order: [{string.Join(", ", tail)}]");

        game = NewGame();
        enemy = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "TSC_087", "CS2_024", "CS2_029");
        Play(game, "CS2_024", enemy.Id);
        Play(game, "CS2_029", enemy.Id);
        Play(game, "TSC_087");
        Check(game.Player1.HandZone.All(c => c.Card.Type != CardType.SPELL),
            "only two spells cast while held: nothing comes back");
    }

    // 银樽海韵（VAC_520）：2 点分两下随机打敌方随从，下一杯跟着进手牌，最后一杯倒完为止。
    private static void SeabreezeChalice()
    {
        var game = NewGame();
        var a = Summon(game.Player2, "CS2_179");
        var b = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "VAC_520");
        Play(game, "VAC_520");
        Check(a.Damage + b.Damage == 2, $"the first drink deals 2 split among the enemy minions: {a.Damage}+{b.Damage}");
        Check(HandIds(game.Player1).SequenceEqual(new[] { "VAC_520t" }), "the next Drink is poured into hand");
        Play(game, "VAC_520t");
        Check(HandIds(game.Player1).SequenceEqual(new[] { "VAC_520t2" }), "the last Drink follows the second");
        int before = a.Damage + b.Damage;
        Play(game, "VAC_520t2");
        Check(a.Damage + b.Damage == before + 2, "the last drink deals 2 as well");
        Check(game.Player1.HandZone.IsEmpty, "no Drink follows the last one");
    }

    // 海潮之王泰德（VAC_524）：双方手牌法术 5 费，直到施放者的下个回合结束。
    private static void KingTide()
    {
        var game = NewGame();
        int normal = Cards.FromId("CS2_024")[GameTag.COST];
        SetHand(game, game.Player1, "VAC_524", "CS2_024", "CS2_168");
        SetHand(game, game.Player2, "CS2_024");
        Play(game, "VAC_524");
        Check(InHand(game.Player1, "CS2_024").Cost == 5, "my spells cost 5");
        Check(InHand(game.Player1, "CS2_168").Cost == 1, "minions are not affected");
        Check(InHand(game.Player2, "CS2_024").Cost == 5, "the opponent's spells cost 5 as well");
        Pass(game, game.Player1);   // 对面回合：仍是 5 费
        Check(InHand(game.Player2, "CS2_024").Cost == 5, "still 5 during the opponent's turn");
        Pass(game, game.Player2);   // 我的下个回合
        Check(InHand(game.Player1, "CS2_024").Cost == 5, "still 5 during my next turn");
        Pass(game, game.Player1);   // 我的下个回合结束：失效
        Check(InHand(game.Player1, "CS2_024").Cost == normal,
            $"the effect expires at the end of my next turn: cost back to {normal}");
    }

    // 浪潮涌起（VAC_953）：对所有随从造成 2 点；没死随从就再造成 2 点。
    private static void RisingWaves()
    {
        var game = NewGame();
        var mine = Summon(game.Player1, "CS2_179");
        var theirs = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "VAC_953");
        Play(game, "VAC_953");
        Check(mine.Damage == 4 && theirs.Damage == 4, "nothing dies: a second wave brings every minion to 4");

        game = NewGame();
        mine = Summon(game.Player1, "CS2_179");
        var frail = Summon(game.Player2, "CS2_168");   // 1 点生命，第一波就死
        SetHand(game, game.Player1, "VAC_953");
        Play(game, "VAC_953");
        Check(frail.Zone.Type == Zone.GRAVEYARD && mine.Damage == 2,
            "a minion died: no second wave, survivors keep exactly 2");
    }

    // 传送门操控师斯奇拉（WORK_063）：手牌费用最低和最高的法术互换费用。
    private static void PortalmancerSkyla()
    {
        var game = NewGame();
        SetHand(game, game.Player1, "WORK_063", "CS2_024", "CS2_029", "CS2_023");
        Play(game, "WORK_063");
        Check(InHand(game.Player1, "CS2_024").Cost == 4 && InHand(game.Player1, "CS2_029").Cost == 2,
            "the cheapest and priciest spells swap Costs");
        Check(InHand(game.Player1, "CS2_023").Cost == 3, "a spell in between keeps its Cost");

        game = NewGame();
        SetHand(game, game.Player1, "WORK_063", "CS2_024");
        Play(game, "WORK_063");
        Check(InHand(game.Player1, "CS2_024").Cost == 2, "a single spell in hand: nothing to swap");
    }

    // 泰瑟兰·血望者（WW_430）：不是开局牌库里的牌费用减 4；离开战场后失效。
    private static void TaethelanBloodwatcher()
    {
        var game = NewGame(Copies("CS2_032", 30), Copies("CS2_168", 10));
        SetHand(game, game.Player1, "WW_430");
        Play(game, "WW_430");
        var fromDeck = Generic.Draw(game.Player1);   // 牌库里的烈焰风暴：开局就在牌库里，不减
        var generated = Entity.FromCard(game.Player1, Cards.FromId("CS2_032"));
        Generic.AddHandPhase(game.Player1, generated);   // 生成的烈焰风暴：套牌之外，减 4
        var cheap = Entity.FromCard(game.Player1, Cards.FromId("CS2_029"));
        Generic.AddHandPhase(game.Player1, cheap);   // 便宜的生成牌不在近似范围里（见卡面注释）
        game.DeathProcessingAndAuraUpdate();   // 手牌费用光环在下一次光环刷新时套上（真实对局里每个动作之后都会刷新）
        Check(fromDeck.Cost == 7, "a card that started in the deck keeps its Cost");
        Check(generated.Cost == 3, $"a generated card costs 4 less: {generated.Cost}");
        Check(cheap.Cost == 4, "the approximation leaves cheap cards alone (no floor mechanism, see the report)");
        var taethelan = game.Player1.BoardZone.Single(m => m.Card.Id == "WW_430");
        Generic.DestroyCardBlock(game.Player1, taethelan);
        game.DeathProcessingAndAuraUpdate();
        Check(generated.Cost == 7, "Tae'thelan gone: the discount is gone");
    }

    // 点燃（SW_110）：目标吃 2 点（吃法强），一张 +1 的点燃洗进牌库。
    private static void Ignite()
    {
        var game = NewGame();
        var target = Summon(game.Player2, "CS2_179");
        SetHand(game, game.Player1, "SW_110");
        Play(game, "SW_110", target.Id);
        Check(target.Damage == 2, "Ignite deals 2");
        int inDeck = game.Player1.DeckZone.Count(c => c.Card.Id == "SW_110");
        Check(inDeck == 1, $"a stronger Ignite is shuffled into the deck: {inDeck}");
        var shuffled = game.Player1.DeckZone.First(c => c.Card.Id == "SW_110");
        game.Player1.DeckZone.Remove(shuffled);
        Generic.AddHandPhase(game.Player1, shuffled);
        Play(game, "SW_110", target.Id);
        Check(target.Damage == 5, "the shuffled Ignite deals 3 (2 + 1 more)");
    }

    // ------------------------------------------------------------------ 冒烟局

    // 双方用「这一批 27 张加 3 张填充」的同一副牌表，贪心对贪心、种子 1 起打 40 局，先手轮流，
    // 每步之后查不变量；每一局的胜负要有着落，这一批每张牌都要被打出过一次。
    private static void Smoke()
    {
        var list = new List<string>(Batch) { "CS2_168", "CS2_168", "CS2_168" };
        Check(list.Count == 30, $"the smoke deck lists 30 cards: {list.Count}");
        var deckList = new Deck {
            HeroDbfId = Cards.FromId("HERO_08").AssetId, Format = FormatType.FT_WILD,
            CardDbfIds = list.GroupBy(id => id).ToDictionary(group => Cards.FromId(group.Key).AssetId, group => group.Count())
        };
        var deck = DeckList.FromCode(DeckSerializer.Serialize(deckList, false), "mage-smoke", "mage-smoke");
        Check(deck.Cards.Count == 30 && Batch.All(id => deck.Cards.Any(card => card.Id == id)),
            "the smoke deck enters the simulator with 30 cards and every card of the batch");

        var played = new Dictionary<string, int>();
        var clock = Stopwatch.StartNew();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        int games = 40;
        for (int seed = 1; seed <= games; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                },
                check: true);
            Check(result.Finished, $"mage smoke, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                $"mage smoke, seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  mage smoke, {games} greedy games in {clock.Elapsed.TotalSeconds:F1} s:"
            + $" player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}");
        var never = Batch.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in {games} smoke games: {string.Join(", ", never)}");
        Console.WriteLine("  every card of the batch was played: " + string.Join(", ", Batch.Select(id => $"{id} {played.GetValueOrDefault(id)}")));
    }
}
