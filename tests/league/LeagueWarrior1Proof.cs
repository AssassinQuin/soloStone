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
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 战士（第 1 批）16 张联赛新卡的行为，登记在 Sets/League/LeagueCards.cs。
// 每张卡按文本钉住数值、目标和触发时机；最后是一段冒烟局：双方用“这一批加填充牌”的牌表贪心对贪心打若干局。
// 帮助函数借用 LeagueCardsProof 的（SetHand、Summon），对局两边都是战士英雄（HERO_01）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueWarrior1Proof
{
    // 这一批的 16 张卡（登记过的行为）。
    private static readonly string[] Batch = {
        "TID_714", "DEEP_010", "AV_108", "TSC_940", "VAC_528", "TOY_605", "DEEP_020", "VAC_340",
        "TTN_469", "AV_660", "BT_117", "BT_781", "TOY_907", "GIFT_07", "YOD_022", "WW_372"
    };

    [GroupProof("league-warrior-1")]
    internal static void Run()
    {
        Registered();
        IgneousLavagorger();
        Aftershocks();
        ShieldShatter();
        FromTheDepths();
        AllYouCanEat();
        QualityAssurance();
        DeepminerBrann();
        HammTheHungry();
        StoneskinArmorer();
        IcebloodGarrison();
        Bladestorm();
        BulwarkOfAzzinoth();
        SafetyGoggles();
        GarroshsGift();
        RiskySkipper();
        BoombossThogrun();
        Smoke();
        Console.WriteLine("PASS league warrior 1: Igneous Lavagorger dredges then gains Armor equal to the chosen card's Cost;"
            + " Aftershocks deals 1 to all minions three times and costs 2 after a spell was cast last turn;"
            + " Shield Shatter deals 5 to all minions and costs one less per Armor;"
            + " From the Depths discounts the bottom five cards by 3, then dredges; All You Can Eat draws three minions of"
            + " different types; Quality Assurance draws two Taunt minions; Deepminer Brann doubles Battlecries for the rest"
            + " of the game when the deck started with no duplicates; Hamm eats one minion from the enemy deck at each of"
            + " his owner's end of turn and gains +2/+2; Stoneskin Armorer draws 2 when the Armor changed this turn;"
            + " Iceblood Garrison deals 1 to all minions at each of three end of turn; Bladestorm repeats 1 damage until a"
            + " minion dies; Bulwark of Azzinoth turns each hit on the hero into 1 Durability; Safety Goggles gains 6 Armor"
            + " and costs 0 without Armor; Garrosh's Gift discovers a Temporary Execute, Shield Block or Brawl;"
            + " Risky Skipper deals 1 to all minions after a friendly minion is played;"
            + " Boomboss Tho'grun shuffles three T.N.T. that destroy a card in hand, deck and board when drawn;"
            + " smoke games with the batch finish with the invariants holding, every card played in a deck with duplicates,"
            + " and Deepminer Brann doubling Battlecries in a deck without them");
    }

    // ------------------------------------------------------------------ 帮助函数

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static string[] GraveyardIds(Controller player) => player.GraveyardZone.Select(c => c.Card.Id).ToArray();

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    private static int MinionsInGraveyard(Controller player) => player.GraveyardZone.Count(c => c.Card.Type == CardType.MINION);

    // entity 身上挂着的卡牌 ID 为 id 的附魔张数。身上一个附魔都没有时 AppliedEnchantments 是空的引用（null），不是空表。
    private static int Enchantments(IEntity entity, string id) =>
        entity.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    // 排好序的一组卡牌 ID，用来和同样排过序的实际结果比（不关心顺序的比较两边都要排序）。
    private static string[] Sorted(params string[] ids) => ids.OrderBy(id => id).ToArray();

    // 两边都是战士英雄（HERO_01）的联赛对局，其余同 LeagueCardsProof.NewGame：固定种子、不洗牌、跳过换牌，
    // 到一号玩家第一回合（game.Turn 为 1）的行动阶段。开局照常发牌并在回合开始各抽一张。
    private static Game NewGame(IEnumerable<Card> deck1 = null, IEnumerable<Card> deck2 = null,
        IEnumerable<string> hand1 = null, IEnumerable<string> hand2 = null)
    {
        var warrior = Cards.FromId("HERO_01");
        var deck = Copies("CS2_168", 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroCard = warrior, Player1HeroClass = CardClass.WARRIOR,
            Player2HeroCard = warrior, Player2HeroClass = CardClass.WARRIOR,
            Player1StartingHand = hand1?.ToList(), Player1Deck = (deck1 ?? deck).ToList(),
            Player2StartingHand = hand2?.ToList(), Player2Deck = (deck2 ?? deck).ToList() });
        game.StartGame();
        return game;
    }

    // 从 player 的手里打出 id；target 是目标实体的编号，-1 表示无目标。法力顶满 10。写法同 LeagueCardsProof.Play。
    private static void Play(Game game, Controller player, string id, int target = -1)
    {
        var source = InHand(player, id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    private static void Pass(Game game, Controller player) =>
        Check(game.Process(EndTurnTask.Any(player)), "end turn is accepted");

    // 给 player 的英雄加 amount 点护甲（ArmorTask，英雄技能“全副武装”走的同一个任务），随后照引擎的流程刷新一次光环。
    private static void GainArmor(Game game, Controller player, int amount, bool opponent = false)
    {
        new ArmorTask(amount, opponent).Process(game, player, player.Hero, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
    }

    // 往 player 的牌库底上依次放 ids：先给的在上面，最后给的在最底下（PutAtBottom 的写法同 LeagueViscidusProof）。
    private static void PutAtBottom(Controller player, params string[] idsUpperToBottom)
    {
        foreach (var id in idsUpperToBottom)
            player.DeckZone.Add(Entity.FromCard(player, Cards.FromId(id)), 0);
    }

    // 牌库只剩给的那几张（从上往下）：原来的牌挪到搁置区，再把这几张放到牌库底。
    private static void DeckOfOnly(Controller player, params string[] idsUpperToBottom)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        PutAtBottom(player, idsUpperToBottom);
    }

    // 挂起的配方选择（探底、多米诺效应这一类）：恰好一个，由 TryAnswer 回答。
    private static PendingDecision SinglePending(Game game)
    {
        var pending = game.GetPendingDecisions().Where(d => d.Kind != DecisionKind.Options).ToArray();
        Check(pending.Length == 1, $"exactly one choice is pending: {pending.Length}");
        return pending[0];
    }

    private static IPlayable[] OfferedEntities(Game game, PendingDecision pending) =>
        pending.Options.Select(o => game.IdEntityDic[o.EntityId]).ToArray();

    private static void Answer(Game game, PendingDecision pending, int entityId) =>
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { entityId }), out string error),
            "answering the pending choice succeeds: " + error);

    // 没有挂着待回答的选择（引擎自己的动作选项不算）。
    private static bool NoOpenChoice(Game game) => game.GetPendingDecisions().All(d => d.Kind == DecisionKind.Options);

    // ------------------------------------------------------------------ 登记

    private static void Registered()
    {
        foreach (string id in Batch)
            Check(Cards.FromId(id).Implemented, id + " has a behaviour");
        // 衍生：会进场的 TNT炸药，和三个只当附魔用的。
        foreach (string id in new[] { "WW_372t", "TSC_940e2", "DEEP_020e", "VAC_340e" })
            Check(Cards.FromId(id) != null && Cards.FromId(id).Implemented, id + " has a definition and a behaviour");
        Check(Cards.FromId("WW_372t").Type == CardType.SPELL, "T.N.T. is a spell");
    }

    // ------------------------------------------------------------------ 火成熔岩吞食者

    // 火成熔岩吞食者（TID_714）：嘲讽；战吼探底，护甲等于选中的牌的费用。
    private static void IgneousLavagorger()
    {
        var game = NewGame(hand1: new[] { "TID_714" });
        var player = game.Player1;
        // 牌库底那一段从上往下：CS2_179（4 费）、CS2_120（2 费）、CS2_029（4 费）；下标 0 是最底下。
        PutAtBottom(player, "CS2_179", "CS2_120", "CS2_029");
        var bottom = player.DeckZone.Take(3).ToArray();
        Check(bottom.Select(p => p.Card.Id).SequenceEqual(new[] { "CS2_029", "CS2_120", "CS2_179" }),
            "from the bottom up the deck ends with CS2_029, CS2_120, CS2_179: " + string.Join(",", bottom.Select(p => p.Card.Id)));
        int deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, "TID_714");
        var body = player.BoardZone.Single(m => m.Card.Id == "TID_714");
        Check(body.AttackDamage == 3 && body.Health == 5 && body.HasTaunt, "Igneous Lavagorger is a 3/5 with Taunt");
        var pending = SinglePending(game);
        Check(pending.Kind == DecisionKind.SuspendedEffect && pending.ControllerId == player.Id, "its controller must answer the Dredge choice");
        var offered = OfferedEntities(game, pending);
        Check(offered.Select(o => o[DiscoverRealRules.BoundEntity]).SequenceEqual(bottom.Select(p => p.Id)),
            "the offers are the bottom three cards, the bottom card first");
        Check(player.Hero.Armor == 0, "no Armor is gained before the choice");
        Answer(game, pending, offered[1].Id);
        Check(bottom[1].Card.Id == "CS2_120" && bottom[1].Cost == 2, "the chosen card is CS2_120, which costs 2");
        Check(player.Hero.Armor == 2, $"Armor equals the chosen card's Cost: {player.Hero.Armor}");
        Check(player.DeckZone.TopCard.Id == bottom[1].Id, "the chosen card is put on top of the deck");
        Check(player.DeckZone.Count == deck && player.DeckZone[0].Id == bottom[0].Id && player.DeckZone[1].Id == bottom[2].Id,
            "the other two offered cards stay at the bottom and the deck keeps its size");
        Check(NoOpenChoice(game), "no choice is left pending");

        // 选中的是 0 费：不得护甲，照样放到牌库顶。
        game = NewGame(hand1: new[] { "TID_714" });
        player = game.Player1;
        PutAtBottom(player, "CS2_179", "GAME_005", "CS2_029");
        bottom = player.DeckZone.Take(3).ToArray();
        LeagueCardsProof.Play(game, "TID_714");
        pending = SinglePending(game);
        offered = OfferedEntities(game, pending);
        var coin = offered.Single(o => o[DiscoverRealRules.BoundEntity] == bottom[1].Id);
        Check(coin.Cost == 0, "The Coin offered from the bottom costs 0");
        Answer(game, pending, coin.Id);
        Check(player.Hero.Armor == 0 && player.DeckZone.TopCard.Id == bottom[1].Id,
            "a 0-Cost card grants no Armor and still goes on top");

        // 牌库空：没有选择，不得护甲，随从照常进场。
        game = NewGame(hand1: new[] { "TID_714" });
        player = game.Player1;
        DeckOfOnly(player);
        LeagueCardsProof.Play(game, "TID_714");
        Check(player.BoardZone.Any(m => m.Card.Id == "TID_714") && player.Hero.Armor == 0 && NoOpenChoice(game),
            "an empty deck leaves no choice and grants no Armor; the minion still enters play");
    }

    // ------------------------------------------------------------------ 余震

    // 余震（DEEP_010）：对所有随从造成 1 点，三次；上个回合施放过法术则费用减 2。
    private static void Aftershocks()
    {
        var game = NewGame(hand1: new[] { "DEEP_010", "DEEP_010", "GAME_005" });
        var player = game.Player1;
        Check(Cards.FromId("DEEP_010").Cost == 4 && InHand(player, "DEEP_010").Cost == 4,
            "Aftershocks costs 4 when no spell was cast last turn");
        Play(game, player, "GAME_005");
        Check(InHand(player, "DEEP_010").Cost == 4, "a spell cast this turn does not make it cheaper this turn");
        Pass(game, player);
        Pass(game, game.Player2);
        Check(game.CurrentPlayer == player && game.Turn == 3, $"player 1's next turn is turn 3: turn {game.Turn}, player {game.CurrentPlayer.Id}");
        Check(InHand(player, "DEEP_010").Cost == 2,
            $"Aftershocks costs 2 after a spell was cast last turn: {InHand(player, "DEEP_010").Cost}");
        // 场面：自己的银月城卫兵（3/3，圣盾）和冰霜狼 grunt（2/2），对方的 Sen'jin（3/5）。
        var shielded = Summon(player, "EX1_023");
        var grunt = Summon(player, "CS2_121");
        var theirs = Summon(game.Player2, "CS2_179");
        int health = player.Hero.Health, theirHealth = game.Player2.Hero.Health;
        Play(game, player, "DEEP_010");
        Check(player.UsedMana == 2, $"the discounted Aftershocks was played for 2: {player.UsedMana} used");
        Check(shielded.Zone == player.BoardZone && !shielded.HasDivineShield && shielded.Health == 1,
            $"three separate hits: the Divine Shield absorbs one, the other two leave the 3/3 at 1 Health: {shielded.Health}, shield {shielded.HasDivineShield}");
        Check(grunt.Zone.Type == Zone.GRAVEYARD, "the 2/2 Frostwolf Grunt dies");
        Check(theirs.Zone == game.Player2.BoardZone && theirs.Health == 2 && theirs.AttackDamage == 3,
            $"the enemy 3/5 Sen'jin ends at 2 Health: {theirs.Health}");
        Check(player.Hero.Health == health && game.Player2.Hero.Health == theirHealth, "heroes take no damage");
        // 这一回合施放了余震自己，下一回合手里另一张也只要 2 费。
        Pass(game, player);
        Pass(game, game.Player2);
        Check(InHand(player, "DEEP_010").Cost == 2, "the turn after Aftershocks itself was cast, the other copy also costs 2");
    }

    // ------------------------------------------------------------------ 裂盾一击

    // 裂盾一击（AV_108）：对所有随从造成 5 点；每有 1 点护甲费用减 1。
    private static void ShieldShatter()
    {
        var game = NewGame(hand1: new[] { "AV_108" });
        var player = game.Player1;
        Check(InHand(player, "AV_108").Cost == 10, "Shield Shatter costs 10 with no Armor");
        GainArmor(game, player, 4);
        Check(InHand(player, "AV_108").Cost == 6, $"4 Armor make it cost 6: {InHand(player, "AV_108").Cost}");
        GainArmor(game, player, 15);
        Check(InHand(player, "AV_108").Cost == 0, $"19 Armor make it cost 0, not less: {InHand(player, "AV_108").Cost}");
        // 场面：自己的科贝尔地卜师（2/2，法强 +1）和 6/7 的石拳食人魔，对方的 Sen'jin（3/5）和冰霜狼 grunt（2/2）。
        var kobold = Summon(player, "CS2_142");
        var ogre = Summon(player, "CS2_200");
        var theirs = Summon(game.Player2, "CS2_179");
        var grunt = Summon(game.Player2, "CS2_121");
        Play(game, player, "AV_108");
        Check(player.UsedMana == 0, $"it was played for 0: {player.UsedMana} used");
        Check(kobold.Zone.Type == Zone.GRAVEYARD && grunt.Zone.Type == Zone.GRAVEYARD && theirs.Zone.Type == Zone.GRAVEYARD,
            "minions with 5 or less Health die, on both sides");
        Check(ogre.Zone == player.BoardZone && ogre.Health == 1,
            $"the 6/7 takes 5 + 1 from Spell Damage and ends at 1 Health: {ogre.Health}");
        Check(player.Hero.Armor == 19, "the Armor is not spent");
    }

    // ------------------------------------------------------------------ 深海来客

    // 深海来客（TSC_940）：牌库底五张费用减 3，然后探底。
    private static void FromTheDepths()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TSC_940");
        // 牌库底五张从上往下：CS2_179（4）、CS2_171（1）、CS2_120（2）、CS2_029（4）、CS2_162（6）；再往上是原来的 CS2_168。
        PutAtBottom(player, "CS2_179", "CS2_171", "CS2_120", "CS2_029", "CS2_162");
        var bottom = player.DeckZone.Take(6).ToArray();
        Check(bottom.Select(p => p.Card.Id).SequenceEqual(new[] { "CS2_162", "CS2_029", "CS2_120", "CS2_171", "CS2_179", "CS2_168" }),
            "from the bottom up the deck ends with CS2_162, CS2_029, CS2_120, CS2_171, CS2_179 over a CS2_168: "
            + string.Join(",", bottom.Select(p => p.Card.Id)));
        Check(bottom.Select(p => p.Cost).SequenceEqual(new[] { 6, 4, 2, 1, 4, 1 }), "their Costs are 6, 4, 2, 1, 4 and 1");
        int deck = player.DeckZone.Count;
        Play(game, player, "TSC_940");
        var pending = SinglePending(game);
        Check(pending.Kind == DecisionKind.SuspendedEffect && pending.ControllerId == player.Id, "its controller must answer the Dredge choice");
        var offered = OfferedEntities(game, pending);
        Check(offered.Select(o => o[DiscoverRealRules.BoundEntity]).SequenceEqual(bottom.Take(3).Select(p => p.Id)),
            "the Dredge offers the bottom three cards, the bottom card first");
        Check(offered.Select(o => o.Cost).SequenceEqual(new[] { 3, 1, 0 }),
            "the offers show the reduced Costs 3, 1, 0: " + string.Join(",", offered.Select(o => o.Cost)));
        Check(bottom.Take(5).Select(p => p.Cost).SequenceEqual(new[] { 3, 1, 0, 0, 1 }) && bottom[5].Cost == 1,
            "the bottom five now cost 3, 1, 0, 0, 1 and the card above them is untouched: "
            + string.Join(",", bottom.Select(p => p.Cost)) + $"/{bottom[5].Cost}");
        Answer(game, pending, offered[0].Id);
        Check(player.DeckZone.TopCard.Id == bottom[0].Id && player.DeckZone.Count == deck,
            "the chosen CS2_162 goes on top and the deck keeps its size");
        Check(player.DeckZone[0].Id == bottom[1].Id && player.DeckZone[1].Id == bottom[2].Id && player.DeckZone[2].Id == bottom[3].Id
            && player.DeckZone[3].Id == bottom[4].Id,
            "the other four stay at the bottom in order");
        Check(NoOpenChoice(game), "no choice is left pending");
        // 抽上来，减过的费用还在。
        var drawn = Generic.Draw(player);
        Check(drawn.Id == bottom[0].Id && InHand(player, "CS2_162").Cost == 3,
            $"the chosen card keeps its reduced Cost in hand: {InHand(player, "CS2_162").Cost}");

        // 牌库只剩两张：两张都减，探底给两个选项。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TSC_940");
        DeckOfOnly(player, "CS2_120", "CS2_179");
        Play(game, player, "TSC_940");
        pending = SinglePending(game);
        offered = OfferedEntities(game, pending);
        Check(offered.Length == 2 && offered.Select(o => o.Cost).SequenceEqual(new[] { 1, 0 }),
            "with two cards in the deck both are discounted and both are offered: " + string.Join(",", offered.Select(o => o.Cost)));
        Answer(game, pending, offered[0].Id);
        Check(player.DeckZone.TopCard.Card.Id == "CS2_179" && player.DeckZone.Count == 2, "the chosen CS2_179 is on top of the two-card deck");
    }

    // ------------------------------------------------------------------ 自助大餐

    // 自助大餐（VAC_528）：抽三张不同类型的随从牌；没有符合的就停，不吃疲劳。
    private static void AllYouCanEat()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "VAC_528");
        // 牌库里有：火球、2 个元素（熔岩暴怒者）、2 个野兽（石牙野猪）、2 个鱼人（鱼人袭击者）。
        // 抽是随机的（DrawWhere 在符合的牌里随机挑），所以只钉结果里的牌，不钉顺序。
        DeckOfOnly(player, "CS2_029", "CS2_118", "CS2_118", "CS2_171", "CS2_171", "CS2_168", "CS2_168");
        int health = player.Hero.Health;
        Play(game, player, "VAC_528");
        Check(HandIds(player).OrderBy(id => id).SequenceEqual(new[] { "CS2_118", "CS2_168", "CS2_171" }),
            "three minions of three different types come into the hand, one Elemental, one Murloc, one Beast: "
            + string.Join(",", HandIds(player)));
        Check(player.DeckZone.Count == 4 && player.DeckZone.Select(c => c.Card.Id).OrderBy(id => id)
                .SequenceEqual(Sorted("CS2_029", "CS2_118", "CS2_168", "CS2_171")),
            "the deck keeps one minion of each type and the spell: " + string.Join(",", player.DeckZone.Select(c => c.Card.Id)));
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0, "no draw hit fatigue");

        // 只有一种类型：只抽一张。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "VAC_528");
        DeckOfOnly(player, "CS2_171", "CS2_171", "CS2_172", "CS2_029");
        health = player.Hero.Health;
        Play(game, player, "VAC_528");
        Check(HandIds(player).Length == 1 && HandIds(player)[0] != "CS2_029" && player.DeckZone.Count == 3,
            "with only Beasts in the deck one minion is drawn: " + string.Join(",", HandIds(player)));
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0, "no draw hit fatigue");

        // 没有随从：一张也不抽。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "VAC_528");
        DeckOfOnly(player, "CS2_029");
        health = player.Hero.Health;
        Play(game, player, "VAC_528");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 1, "with no minion in the deck nothing is drawn");
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0, "no draw hit fatigue");

        // 双种族的随从：两个种族都算。牌库里三张两两有共同类型的双种族随从：火成熔岩吞食者（元素、野兽）、
        // 钢铁掠夺者 BOT_603（机械、元素）、强化大象 BOT_559（野兽、机械）。先抽到哪张，另外两张都和它有共同类型，
        // 所以只抽一张，另外两张留在牌库里；只算第一个种族的话三张的种族各不相同，会抽三张。
        // 抽是随机的（DrawWhere 在符合的牌里随机挑），三种开头结果一样。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "VAC_528");
        DeckOfOnly(player, "TID_714", "BOT_603", "BOT_559");
        Check(Cards.FromId("TID_714").Races.Count == 2 && Cards.FromId("BOT_603").Races.Count == 2
                && Cards.FromId("BOT_559").Races.Count == 2, "the three cards each have two types");
        Play(game, player, "VAC_528");
        Check(HandIds(player).Length == 1 && player.DeckZone.Count == 2,
            "both types count: with three minions that share one type with each other, one is drawn and two stay: "
            + string.Join(",", HandIds(player)) + " / " + string.Join(",", player.DeckZone.Select(c => c.Card.Id)));
    }

    // ------------------------------------------------------------------ 质量保证

    // 质量保证（TOY_605）：抽两张嘲讽随从牌；没有带嘲讽的随从了就停，不吃疲劳。
    private static void QualityAssurance()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TOY_605");
        // 牌库从上往下：火球、鱼人袭击者（没有嘲讽）、冰霜狼 grunt（嘲讽）、石牙野猪（没有嘲讽）、Sen'jin（嘲讽）、银背族长（嘲讽）。
        DeckOfOnly(player, "CS2_029", "CS2_168", "CS2_121", "CS2_171", "CS2_179", "CS2_127");
        int health = player.Hero.Health;
        Play(game, player, "TOY_605");
        var hand = HandIds(player);
        var taunts = new[] { "CS2_121", "CS2_127", "CS2_179" };
        Check(hand.Length == 2 && hand.All(taunts.Contains) && hand.Distinct().Count() == 2,
            "two Taunt minions come into the hand: " + string.Join(",", hand));
        Check(player.DeckZone.Count == 4 && player.DeckZone.Select(c => c.Card.Id).OrderBy(id => id)
                .SequenceEqual(Sorted("CS2_029", "CS2_168", "CS2_171", taunts.First(id => !hand.Contains(id)))),
            "the deck keeps the non-Taunt minions, the spell and the Taunt minion not drawn: "
            + string.Join(",", player.DeckZone.Select(c => c.Card.Id)));
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0, "no draw hit fatigue");

        // 只有一张带嘲讽的随从：只抽这一张。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TOY_605");
        DeckOfOnly(player, "CS2_179", "CS2_168", "CS2_029");
        health = player.Hero.Health;
        Play(game, player, "TOY_605");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_179" }) && player.DeckZone.Count == 2, "with one Taunt minion in the deck only that one is drawn");
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0, "no draw hit fatigue");

        // 没有带嘲讽的随从：一张也不抽。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TOY_605");
        DeckOfOnly(player, "CS2_168", "CS2_029");
        health = player.Hero.Health;
        Play(game, player, "TOY_605");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 2, "with no Taunt minion in the deck nothing is drawn");
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0, "no draw hit fatigue");
    }

    // ------------------------------------------------------------------ 深岩矿工布莱恩

    // 深岩矿工布莱恩（DEEP_020）：套牌里没有相同的牌时，本局对战的剩余时间内战吼触发两次。
    private static void DeepminerBrann()
    {
        // 牌表里有相同的牌：不触发，之后的战吼只结算一次。
        var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10), hand1: new[] { "DEEP_020", "CS2_226" });
        var player = game.Player1;
        Play(game, player, "DEEP_020");
        var brann = player.BoardZone.Single(m => m.Card.Id == "DEEP_020");
        Check(brann.AttackDamage == 2 && brann.Health == 4, "Deepminer Brann is a 2/4");
        Check(Enchantments(player, "DEEP_020e") == 0, "a deck that started with duplicates attaches no Deepmining");
        Play(game, player, "CS2_226");
        var warlord = player.BoardZone.Single(m => m.Card.Id == "CS2_226");
        Check(warlord.AttackDamage == 5 && warlord.Health == 5,
            $"Frostwolf Warlord's Battlecry resolves once beside Brann, 4/4 + 1/1: {warlord.AttackDamage}/{warlord.Health}");

        // 牌表里没有相同的牌：战吼触发两次，布莱恩离场、换了回合都不变。
        var distinct = new[] { "CS2_120", "CS2_121", "CS2_122", "CS2_124", "CS2_125", "CS2_127", "CS2_131", "CS2_141",
            "CS2_142", "CS2_147", "CS2_162", "CS2_171" }.Select(Cards.FromId).ToList();
        game = NewGame(distinct, Copies("CS2_168", 10), hand1: new[] { "DEEP_020", "CS2_226", "EX1_015", "EX1_015" });
        player = game.Player1;
        Play(game, player, "DEEP_020");
        Check(Enchantments(player, "DEEP_020e") == 1, "a deck that started with no duplicates attaches Deepmining to the player");
        Play(game, player, "CS2_226");
        warlord = player.BoardZone.Single(m => m.Card.Id == "CS2_226");
        Check(warlord.AttackDamage == 6 && warlord.Health == 6,
            $"Frostwolf Warlord's Battlecry now resolves twice, 4/4 + 1/1 + 1/1: {warlord.AttackDamage}/{warlord.Health}");
        brann = player.BoardZone.Single(m => m.Card.Id == "DEEP_020");
        brann.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(brann.Zone.Type == Zone.GRAVEYARD && Enchantments(player, "DEEP_020e") == 1,
            "Deepmining stays attached after Brann leaves the board");
        int deck = player.DeckZone.Count, hand = player.HandZone.Count;
        Play(game, player, "EX1_015");
        Check(player.DeckZone.Count == deck - 2 && player.HandZone.Count == hand - 1 + 2,
            $"Novice Engineer's Battlecry draws 2 without Brann on board: deck {deck} -> {player.DeckZone.Count}");
        Pass(game, player);
        Pass(game, game.Player2);
        deck = player.DeckZone.Count; hand = player.HandZone.Count;
        Play(game, player, "EX1_015");
        Check(player.DeckZone.Count == deck - 2 && player.HandZone.Count == hand - 1 + 2,
            $"next turn the Battlecry still draws 2: deck {deck} -> {player.DeckZone.Count}");
    }

    // ------------------------------------------------------------------ 饥饿食客哈姆

    // 饥饿食客哈姆（VAC_340）：嘲讽；自己的回合结束时吃掉敌方牌库中的一个随从，获得 +2/+2。
    private static void HammTheHungry()
    {
        var game = NewGame(Copies("CS2_168", 12), Copies("CS2_029", 14));
        var player = game.Player1;
        var opponent = game.Player2;
        PutAtBottom(opponent, "CS2_179", "CS2_168", "CS2_168");     // 对方牌库底三张是随从，其余都是火球
        var ham = Summon(player, "VAC_340");
        Check(ham.AttackDamage == 3 && ham.Health == 3 && ham.HasTaunt, "Hamm is a 3/3 with Taunt");
        Check(MinionsInGraveyard(opponent) == 0, "the enemy graveyard starts without minions");

        int deck = opponent.DeckZone.Count;
        Pass(game, player);                                         // 回合 1 结束；接着对方回合开始抽一张
        Check(ham.AttackDamage == 5 && ham.Health == 5, $"the first end of turn gives +2/+2: {ham.AttackDamage}/{ham.Health}");
        Check(opponent.DeckZone.Count == deck - 1 - 1 && MinionsInGraveyard(opponent) == 1
            && opponent.GraveyardZone.All(c => c.Card.Id != "CS2_029"),
            "one minion leaves the enemy deck into its graveyard, the spells stay, and the enemy drew one: "
            + string.Join(",", GraveyardIds(opponent)));

        Pass(game, game.Player2);                                   // 对方的回合结束：不吃
        Check(ham.AttackDamage == 5 && ham.Health == 5 && MinionsInGraveyard(opponent) == 1,
            "the enemy's end of turn does not feed Hamm");

        Pass(game, player);                                         // 回合 3 结束
        Check(ham.AttackDamage == 7 && ham.Health == 7 && MinionsInGraveyard(opponent) == 2,
            $"the second end of turn eats another minion: {ham.AttackDamage}/{ham.Health}, {MinionsInGraveyard(opponent)} eaten");
        Pass(game, game.Player2);
        Pass(game, player);                                         // 回合 5 结束
        Check(ham.AttackDamage == 9 && ham.Health == 9 && MinionsInGraveyard(opponent) == 3,
            $"the third end of turn eats the last minion: {ham.AttackDamage}/{ham.Health}, {MinionsInGraveyard(opponent)} eaten");
        Pass(game, game.Player2);
        deck = opponent.DeckZone.Count;
        Pass(game, player);                                         // 回合 7 结束：对方牌库里没有随从了，对方回合开始再抽一张
        Check(ham.AttackDamage == 9 && ham.Health == 9 && MinionsInGraveyard(opponent) == 3 && opponent.DeckZone.Count == deck - 1,
            "with no minion left in the enemy deck nothing is eaten and Hamm does not grow: "
            + $"{opponent.DeckZone.Count} cards left of {deck}, only the turn's draw is gone");

        // 哈姆不在场上：不吃。
        ham.Destroy();
        game.DeathProcessingAndAuraUpdate();
        PutAtBottom(opponent, "CS2_179");
        Pass(game, game.Player2);
        Pass(game, player);
        Check(ham.Zone.Type == Zone.GRAVEYARD && MinionsInGraveyard(opponent) == 3, "Hamm no longer on board does not eat");
    }

    // ------------------------------------------------------------------ 岩肤护甲商

    // 岩肤护甲商（TTN_469）：本回合护甲变过则抽 2。
    private static void StoneskinArmorer()
    {
        // 本回合护甲没变：不抽。
        var game = NewGame(hand1: new[] { "TTN_469" });
        var player = game.Player1;
        int deck = player.DeckZone.Count, hand = player.HandZone.Count;
        Play(game, player, "TTN_469");
        Check(player.DeckZone.Count == deck && player.HandZone.Count == hand - 1, "no Armor change this turn draws nothing");

        // 本回合得了护甲（打出安全护目镜，+6）：抽 2。
        game = NewGame(hand1: new[] { "TOY_907", "TTN_469" });
        player = game.Player1;
        Play(game, player, "TOY_907");
        Check(player.Hero.Armor == 6, "Safety Goggles gave 6 Armor");
        deck = player.DeckZone.Count; hand = player.HandZone.Count;
        Play(game, player, "TTN_469");
        Check(player.DeckZone.Count == deck - 2 && player.HandZone.Count == hand - 1 + 2,
            $"Armor gained this turn draws 2: deck {deck} -> {player.DeckZone.Count}");

        // 护甲是上个回合得的，本回合没变：不抽。
        game = NewGame(hand1: new[] { "TTN_469" });
        player = game.Player1;
        GainArmor(game, player, 5);
        Pass(game, player);
        Pass(game, game.Player2);
        Check(player.Hero.Armor == 5, "the Armor from last turn is still there");
        deck = player.DeckZone.Count; hand = player.HandZone.Count;
        Play(game, player, "TTN_469");
        Check(player.DeckZone.Count == deck && player.HandZone.Count == hand - 1, "Armor unchanged this turn draws nothing");

        // 本回合护甲被伤害吃掉：变过，抽 2。
        game = NewGame(hand1: new[] { "TTN_469" });
        player = game.Player1;
        GainArmor(game, player, 5);
        Pass(game, player);
        Pass(game, game.Player2);
        Generic.DamageCharFunc(game.Player2.Hero, player.Hero, 3, false);
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Armor == 2 && player.Hero.Health == 30, $"3 damage is absorbed by Armor: {player.Hero.Armor} left, hero at {player.Hero.Health}");
        deck = player.DeckZone.Count; hand = player.HandZone.Count;
        Play(game, player, "TTN_469");
        Check(player.DeckZone.Count == deck - 2 && player.HandZone.Count == hand - 1 + 2,
            $"Armor lost this turn draws 2: deck {deck} -> {player.DeckZone.Count}");

        // 变的是对面的护甲：不抽。
        game = NewGame(hand1: new[] { "TTN_469" });
        player = game.Player1;
        GainArmor(game, player, 4, opponent: true);
        Check(game.Player2.Hero.Armor == 4 && player.Hero.Armor == 0, "only the enemy gained Armor");
        deck = player.DeckZone.Count; hand = player.HandZone.Count;
        Play(game, player, "TTN_469");
        Check(player.DeckZone.Count == deck && player.HandZone.Count == hand - 1, "the enemy's Armor changing draws nothing");
    }

    // ------------------------------------------------------------------ 冰血要塞

    // 冰血要塞（AV_660）：自己的回合结束时对所有随从造成 1 点，持续 3 回合。
    private static void IcebloodGarrison()
    {
        var game = NewGame(hand1: new[] { "AV_660" });
        var player = game.Player1;
        var ogre = Summon(player, "CS2_200");                       // 6/7
        var grunt = Summon(player, "CS2_121");                      // 2/2
        var theirs = Summon(game.Player2, "CS2_200");               // 6/7
        int health = player.Hero.Health, theirHealth = game.Player2.Hero.Health;
        Play(game, player, "AV_660");
        Check(player.UsedMana == 2, $"Iceblood Garrison costs 2: {player.UsedMana} used");
        Check(ogre.Health == 7 && grunt.Health == 2 && theirs.Health == 7, "casting it deals no damage by itself");
        int timers = Enchantments(player, "AV_660");
        Check(timers == 1, $"casting it attaches one 3-turn timer to its controller: {timers}");

        Pass(game, player);                                         // 回合 1 结束：第一次
        Check(ogre.Health == 6 && grunt.Health == 1 && theirs.Health == 6,
            $"the first end of turn deals 1 to all minions: {ogre.Health}, {grunt.Health}, {theirs.Health}");
        Pass(game, game.Player2);
        Check(ogre.Health == 6 && grunt.Health == 1 && theirs.Health == 6, "the enemy's end of turn deals nothing");
        Pass(game, player);                                         // 回合 3 结束：第二次
        Check(ogre.Health == 5 && grunt.Zone.Type == Zone.GRAVEYARD && theirs.Health == 5,
            "the second end of turn deals 1 again; the 2/2 dies");
        Pass(game, game.Player2);
        Check(ogre.Health == 5 && theirs.Health == 5, "the enemy's end of turn still deals nothing");
        Pass(game, player);                                         // 回合 5 结束：第三次
        Check(ogre.Health == 4 && theirs.Health == 4, $"the third end of turn deals 1 a third time: {ogre.Health}, {theirs.Health}");
        Check(Enchantments(player, "AV_660") == 0, "the timer is gone after three end of turn");
        Pass(game, game.Player2);
        Pass(game, player);                                         // 回合 7 结束：已过期
        Check(ogre.Health == 4 && theirs.Health == 4, "after three turns nothing more is dealt");
        Check(player.Hero.Health == health && game.Player2.Hero.Health == theirHealth, "heroes take no damage");

        // 法强 +1：每次 2 点。
        game = NewGame(hand1: new[] { "AV_660" });
        player = game.Player1;
        var kobold = Summon(player, "CS2_142");                     // 2/2，法强 +1
        var big = Summon(player, "CS2_200");                        // 6/7
        var enemy = Summon(game.Player2, "CS2_200");                // 6/7
        Play(game, player, "AV_660");
        Pass(game, player);
        // 地卜师自己也是 2/2：吃 2 点就死了，所以看它进没进墓地；伤害是同时结算的，它死掉不影响这一次的 2 点。
        Check(kobold.Zone.Type == Zone.GRAVEYARD && big.Health == 5 && enemy.Health == 5,
            $"with Spell Damage +1 the end of turn deals 2: the 2/2 Kobold is in the graveyard {kobold.Zone.Type == Zone.GRAVEYARD},"
            + $" the 6/7s are at {big.Health} and {enemy.Health}");
    }

    // ------------------------------------------------------------------ 剑刃风暴

    // 剑刃风暴（BT_117）：对所有随从造成 1 点，重复直到有随从死亡。
    private static void Bladestorm()
    {
        // 场上有 1 血的随从：只来一遍。
        var game = NewGame(hand1: new[] { "BT_117" });
        var player = game.Player1;
        var senjin = Summon(player, "CS2_179");                     // 3/5
        var raider = Summon(game.Player2, "CS2_168");               // 2/1
        var ogre = Summon(game.Player2, "CS2_200");                 // 6/7
        Play(game, player, "BT_117");
        Check(player.UsedMana == 2, $"Bladestorm costs 2: {player.UsedMana} used");
        game.DeathProcessingAndAuraUpdate();
        Check(raider.Zone.Type == Zone.GRAVEYARD, "the 1-Health Murloc Raider dies on the first pass");
        Check(senjin.Zone == player.BoardZone && senjin.Health == 4 && senjin.AttackDamage == 3 && ogre.Health == 6,
            $"everyone else took exactly 1: the 3/5 is at {senjin.Health}, the 6/7 at {ogre.Health}");

        // 最脆的是 2 血：来两遍。
        game = NewGame(hand1: new[] { "BT_117" });
        player = game.Player1;
        var grunt = Summon(player, "CS2_121");                      // 2/2
        senjin = Summon(player, "CS2_179");                         // 3/5
        var theirSenjin = Summon(game.Player2, "CS2_179");          // 3/5
        Play(game, player, "BT_117");
        game.DeathProcessingAndAuraUpdate();
        Check(grunt.Zone.Type == Zone.GRAVEYARD, "the 2/2 dies on the second pass");
        Check(senjin.Zone == player.BoardZone && senjin.Health == 3 && senjin.AttackDamage == 3 && theirSenjin.Health == 3,
            $"the others took 2: both 3/5 Sen'jins are at {senjin.Health} and {theirSenjin.Health}");

        // 空场：什么也不发生，对局照常。
        game = NewGame(hand1: new[] { "BT_117" });
        player = game.Player1;
        Play(game, player, "BT_117");
        Check(player.Hero.Health == 30 && game.Player2.Hero.Health == 30 && game.State == State.RUNNING,
            "an empty board is left alone and the game goes on");

        // 都是圣盾：第一遍只破盾，之后 3、2、1，第四遍才死。
        game = NewGame(hand1: new[] { "BT_117" });
        player = game.Player1;
        var guardian = Summon(player, "EX1_023");                   // 3/3 圣盾
        var otherGuardian = Summon(game.Player2, "EX1_023");        // 3/3 圣盾
        Play(game, player, "BT_117");
        game.DeathProcessingAndAuraUpdate();
        Check(guardian.Zone.Type == Zone.GRAVEYARD && otherGuardian.Zone.Type == Zone.GRAVEYARD,
            "Divine Shields only postpone it: four passes kill both 3/3s");

        // 法强 +1：每遍 2 点，2 血的随从第一遍就死。
        game = NewGame(hand1: new[] { "BT_117" });
        player = game.Player1;
        var kobold = Summon(player, "CS2_142");                     // 2/2，法强 +1
        var theirOgre = Summon(game.Player2, "CS2_200");            // 6/7
        Play(game, player, "BT_117");
        game.DeathProcessingAndAuraUpdate();
        Check(kobold.Zone.Type == Zone.GRAVEYARD && theirOgre.Health == 5,
            $"with Spell Damage +1 one pass deals 2, killing the 2/2 and leaving the 6/7 at {theirOgre.Health}");
    }

    // ------------------------------------------------------------------ 埃辛诺斯壁垒

    // 埃辛诺斯壁垒（BT_781）：英雄将受到伤害时，改为武器失去 1 点耐久度。
    private static void BulwarkOfAzzinoth()
    {
        var game = NewGame(hand1: new[] { "BT_781" });
        var player = game.Player1;
        Play(game, player, "BT_781");
        var weapon = player.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "BT_781" && weapon.AttackDamage == 1 && weapon.Durability == 4 && player.UsedMana == 3,
            "Bulwark of Azzinoth is a 1/4 weapon for 3");
        Generic.DamageCharFunc(game.Player2.Hero, player.Hero, 5, false);
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Health == 30 && player.Hero.Weapon?.Durability == 3,
            $"a 5-damage hit costs 1 Durability and no Health: durability {player.Hero.Weapon?.Durability}, hero {player.Hero.Health}");
        for (int left = 2; left >= 0; left--)
        {
            Generic.DamageCharFunc(game.Player2.Hero, player.Hero, 1, false);
            game.DeathProcessingAndAuraUpdate();
            Check(player.Hero.Health == 30 && (left > 0 ? player.Hero.Weapon?.Durability == left : player.Hero.Weapon == null),
                $"the next hit costs 1 Durability: {player.Hero.Weapon?.Durability ?? 0} left, hero {player.Hero.Health}");
        }
        Check(player.Hero.Health == 30 && player.Hero.Weapon == null, "after four hits the weapon is gone and the hero is untouched");
        Generic.DamageCharFunc(game.Player2.Hero, player.Hero, 3, false);
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Health == 27, $"without the weapon the hero takes the damage: {player.Hero.Health}");

        // 有护甲时：伤害被耐久度换掉，护甲也不掉。
        game = NewGame(hand1: new[] { "BT_781" });
        player = game.Player1;
        GainArmor(game, player, 5);
        Play(game, player, "BT_781");
        Generic.DamageCharFunc(game.Player2.Hero, player.Hero, 3, false);
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Armor == 5 && player.Hero.Health == 30 && player.Hero.Weapon?.Durability == 3,
            $"Armor is not spent either: {player.Hero.Armor} Armor, {player.Hero.Weapon?.Durability} Durability, hero {player.Hero.Health}");

        // 英雄攻击随从：攻击本身掉 1 点耐久，随从反击的伤害再换成 1 点耐久。
        game = NewGame(hand1: new[] { "BT_781" });
        player = game.Player1;
        var defender = Summon(game.Player2, "CS2_179");             // 3/5 嘲讽
        Play(game, player, "BT_781");
        var attack = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == defender.Id);
        Check(attack != null, "the hero can attack the Sen'jin with the weapon");
        Check(game.Process(attack), "the attack is accepted");
        game.DeathProcessingAndAuraUpdate();
        Check(defender.Health == 4 && player.Hero.Health == 30 && player.Hero.Weapon?.Durability == 2,
            $"attacking a 3/5: the minion takes 1, the hero's 3 incoming damage becomes 1 Durability and the attack costs another: {player.Hero.Weapon?.Durability} left, hero {player.Hero.Health}");
    }

    // ------------------------------------------------------------------ 安全护目镜

    // 安全护目镜（TOY_907）：获得 6 点护甲；没有护甲时费用为 0。
    private static void SafetyGoggles()
    {
        var game = NewGame(hand1: new[] { "TOY_907", "TOY_907" });
        var player = game.Player1;
        Check(Cards.FromId("TOY_907").Cost == 2 && InHand(player, "TOY_907").Cost == 0, "Safety Goggles costs 0 without Armor");
        Play(game, player, "TOY_907");
        Check(player.Hero.Armor == 6 && player.UsedMana == 0, $"it gains 6 Armor and was played for 0: {player.Hero.Armor} Armor, {player.UsedMana} used");
        Check(InHand(player, "TOY_907").Cost == 2, "the other copy costs 2 now that there is Armor");

        // 1 点护甲也是“有护甲值”。
        game = NewGame(hand1: new[] { "TOY_907" });
        player = game.Player1;
        GainArmor(game, player, 1);
        Check(InHand(player, "TOY_907").Cost == 2, "with 1 Armor it costs 2");
        Play(game, player, "TOY_907");
        Check(player.Hero.Armor == 7 && player.UsedMana == 2, $"1 + 6 Armor, played for 2: {player.Hero.Armor} Armor, {player.UsedMana} used");

        // 护甲又没了：回到 0 费。
        game = NewGame(hand1: new[] { "TOY_907" });
        player = game.Player1;
        GainArmor(game, player, 2);
        Check(InHand(player, "TOY_907").Cost == 2, "with 2 Armor it costs 2");
        Generic.DamageCharFunc(game.Player2.Hero, player.Hero, 2, false);
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Armor == 0 && InHand(player, "TOY_907").Cost == 0, "Armor gone, it costs 0 again");
    }

    // ------------------------------------------------------------------ 加尔鲁什的礼物

    // 加尔鲁什的礼物（GIFT_07）：发现一张临时的斩杀、盾牌格挡或绝命乱斗。
    private static void GarroshsGift()
    {
        foreach (string id in new[] { "CS2_108", "EX1_606", "EX1_407" })
            Check(Cards.FromId(id).Implemented, id + " has a behaviour to be discovered");

        var game = NewGame(hand1: new[] { "GIFT_07" });
        var player = game.Player1;
        int hand = player.HandZone.Count;                         // 开局照常发牌：手里还有开局和第一回合抽的牌
        Play(game, player, "GIFT_07");
        Check(player.UsedMana == 1, "Garrosh's Gift costs 1");
        Check(player.Choice != null && player.Choice.ChoiceType == ChoiceType.GENERAL, "a general choice is pending");
        var offeredIds = player.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id).OrderBy(id => id).ToArray();
        Check(offeredIds.SequenceEqual(new[] { "CS2_108", "EX1_407", "EX1_606" }),
            "the offers are Execute, Shield Block and Brawl: " + string.Join(",", offeredIds));
        // 卡面说「发现」：选完发「在你发现一张牌后」，带着选中的那张（开选择在卡自己的任务里，
        // 标记是 EffectContext.Discover 那条路——league-discover-event 的扫描把这一路单列，事件在这里钉）。
        var listener = new MechanicProof.DiscoverListener(player);
        var discovered = Pick(player, "EX1_606");
        listener.Remove();
        Check(listener.Raised == 1 && listener.LastSenderId == discovered.Id,
            $"the pick raises the after-Discover event once with the picked card: {listener.Raised}, sender {listener.LastSenderId}");
        // 打出一张、发现进手一张：手里的张数和打出前一样，其中正好一张是盾牌格挡。
        Check(HandIds(player).Count(id => id == "EX1_606") == 1 && player.HandZone.Count == hand,
            $"the hand holds the one discovered Shield Block beside the dealt cards: " + string.Join(",", HandIds(player)));
        Check(TemporaryRules.IsTemporary(discovered), "the discovered card is Temporary");
        Check(discovered.Cost == 2, $"it is the league Shield Block and costs 2: {discovered.Cost}");
        // 回合结束：临时的牌被弃掉。
        Pass(game, player);
        Check(discovered.Zone.Type == Zone.GRAVEYARD && player.HandZone.All(c => c.Id != discovered.Id),
            "the Temporary card is discarded at the end of the turn");

        // 当回合就打出去：是一张能用的盾牌格挡（+5 护甲，抽一张）。
        game = NewGame(hand1: new[] { "GIFT_07" });
        player = game.Player1;
        Play(game, player, "GIFT_07");
        discovered = Pick(player, "EX1_606");
        int deck = player.DeckZone.Count;
        Play(game, player, "EX1_606");
        Check(player.Hero.Armor == 5 && player.DeckZone.Count == deck - 1,
            $"played the same turn, the Temporary Shield Block gains 5 Armor and draws a card: {player.Hero.Armor} Armor, deck {deck} -> {player.DeckZone.Count}");
    }

    // 从挂着的一般选择里挑一张卡牌 ID 为 id 的选项，照玩家那样答。
    private static IPlayable Pick(Controller player, string id)
    {
        var game = player.Game;
        int chosen = player.Choice.Choices.Single(entity => game.IdEntityDic[entity].Card.Id == id);
        var task = player.Options().OfType<ChooseTask>().SingleOrDefault(t => t.Choices[0] == chosen);
        Check(task != null, "picking " + id + " shows as a ChooseTask in Options()");
        Check(game.Process(task), "picking " + id + " is accepted");
        return game.IdEntityDic[chosen];
    }

    // ------------------------------------------------------------------ 冒进的艇长

    // 冒进的艇长（YOD_022）：在使用一张随从牌后，对所有随从造成 1 点伤害。
    private static void RiskySkipper()
    {
        var game = NewGame(hand1: new[] { "YOD_022", "CS2_120", "GAME_005" }, hand2: new[] { "CS2_120" });
        var player = game.Player1;
        var croc = Summon(player, "CS2_120");                       // 2/3
        var grunt = Summon(game.Player2, "CS2_121");                // 2/2
        Play(game, player, "YOD_022");
        var skipper = player.BoardZone.Single(m => m.Card.Id == "YOD_022");
        Check(skipper.AttackDamage == 1 && skipper.Health == 3 && player.UsedMana == 1, "Risky Skipper is a 1/3 for 1");
        Check(croc.Health == 3 && grunt.Health == 2 && skipper.Health == 3, "playing Risky Skipper itself deals no damage");

        Play(game, player, "CS2_120");                               // 再打出一张随从
        var crocs = player.BoardZone.Where(m => m.Card.Id == "CS2_120").ToArray();
        Check(crocs.Length == 2 && crocs.All(m => m.Health == 2) && skipper.Health == 2 && grunt.Zone == game.Player2.BoardZone && grunt.Health == 1,
            $"after a minion is played all minions take 1: both 2/3s at {string.Join("/", crocs.Select(m => m.Health))}, the Skipper at {skipper.Health}, the enemy 2/2 at {grunt.Health}");

        Play(game, player, "GAME_005");                              // 打出的是法术
        Check(crocs.All(m => m.Health == 2) && skipper.Health == 2 && grunt.Health == 1, "playing a spell deals nothing");

        Pass(game, player);
        Play(game, game.Player2, "CS2_120");                         // 对方打出随从
        Check(game.Player2.BoardZone.Any(m => m.Card.Id == "CS2_120" && m.Health == 3) && grunt.Health == 1
            && skipper.Health == 2 && crocs.All(m => m.Health == 2),
            "the enemy playing a minion deals nothing");
    }

    // ------------------------------------------------------------------ 爆破工头索格伦

    // 爆破工头索格伦（WW_372）：战吼把 3 张 TNT 洗进对方牌库；TNT（WW_372t）抽到时销毁手牌、牌库、战场各一张。
    private static void BoombossThogrun()
    {
        var game = NewGame(Copies("CS2_168", 12), Copies("CS2_029", 12), hand1: new[] { "WW_372" });
        var player = game.Player1;
        var opponent = game.Player2;
        int deck = opponent.DeckZone.Count, fireballs = opponent.DeckZone.Count(c => c.Card.Id == "CS2_029");
        Play(game, player, "WW_372");
        var boomboss = player.BoardZone.Single(m => m.Card.Id == "WW_372");
        Check(boomboss.AttackDamage == 7 && boomboss.Health == 7 && player.UsedMana == 8, "Boomboss Tho'grun is a 7/7 for 8");
        Check(opponent.DeckZone.Count == deck + 3 && opponent.DeckZone.Count(c => c.Card.Id == "WW_372t") == 3
            && opponent.DeckZone.Count(c => c.Card.Id == "CS2_029") == fireballs,
            $"three T.N.T. are shuffled into the enemy deck and its own cards stay: {deck} -> {opponent.DeckZone.Count}");

        // 抽到 TNT：手牌、牌库、战场各销毁一张，这张炸药进墓地，再抽一张补上。
        game = NewGame(Copies("CS2_168", 12), Copies("CS2_029", 12));
        opponent = game.Player2;
        LeagueCardsProof.SetHand(game, opponent, "CS2_168");                 // 手里 1 张
        DeckOfOnly(opponent, "WW_372t", "CS2_120", "CS2_121");               // 顶上是 TNT，下面两张
        var victim = Summon(opponent, "CS2_200");
        Generic.Draw(opponent);
        game.DeathProcessingAndAuraUpdate();
        Check(victim.Zone.Type == Zone.GRAVEYARD && opponent.BoardZone.IsEmpty, "the minion on the board is destroyed");
        string[] rest = HandIds(opponent);
        Check(rest.Length == 1 && (rest[0] == "CS2_120" || rest[0] == "CS2_121"),
            "the hand card is destroyed and the replacement draw brings the deck card that was not destroyed: " + string.Join(",", rest));
        Check(opponent.DeckZone.IsEmpty, "one deck card is destroyed and the other is drawn to replace the T.N.T.");
        Check(rest.Length == 1 && GraveyardIds(opponent).OrderBy(id => id)
                .SequenceEqual(new[] { "CS2_168", "CS2_200", "WW_372t", rest[0] == "CS2_120" ? "CS2_121" : "CS2_120" }.OrderBy(id => id)),
            "the graveyard holds the destroyed hand card, deck card and minion, and the T.N.T. itself: " + string.Join(",", GraveyardIds(opponent)));
        Check(opponent.Hero.Health == 30 && opponent.Hero.Fatigue == 0, "no fatigue");

        // 牌库里只有 TNT：炸药不炸炸药，一张接一张连锁，最后补抽时牌库空了。
        game = NewGame(Copies("CS2_168", 12), Copies("CS2_029", 12));
        opponent = game.Player2;
        LeagueCardsProof.SetHand(game, opponent, "CS2_168");
        DeckOfOnly(opponent, "WW_372t", "WW_372t", "WW_372t");
        Generic.Draw(opponent);
        game.DeathProcessingAndAuraUpdate();
        Check(opponent.HandZone.IsEmpty && opponent.DeckZone.IsEmpty, "all three T.N.T. go off one after another and nothing is left to draw");
        Check(GraveyardIds(opponent).OrderBy(id => id).SequenceEqual(new[] { "CS2_168", "WW_372t", "WW_372t", "WW_372t" }),
            "the hand card and the three T.N.T. are in the graveyard; no T.N.T. destroyed another: " + string.Join(",", GraveyardIds(opponent)));
        Check(opponent.Hero.Health == 29 && opponent.Hero.Fatigue == 1,
            $"the last replacement draw hits fatigue once: hero {opponent.Hero.Health}, fatigue {opponent.Hero.Fatigue}");

        // 抽到时手牌已满：被烧掉，不结算，也不补抽。
        game = NewGame(Copies("CS2_168", 12), Copies("CS2_029", 12));
        opponent = game.Player2;
        LeagueCardsProof.SetHand(game, opponent, Enumerable.Repeat("CS2_168", 10).ToArray());
        DeckOfOnly(opponent, "WW_372t", "CS2_120");
        Generic.Draw(opponent);
        game.DeathProcessingAndAuraUpdate();
        Check(opponent.HandZone.Count == 10 && opponent.DeckZone.Count == 1 && opponent.DeckZone.TopCard.Card.Id == "CS2_120",
            "a T.N.T. drawn into a full hand is burnt: the hand stays at 10 and the next card is not drawn");
        Check(GraveyardIds(opponent).SequenceEqual(new[] { "WW_372t" }), "only the burnt T.N.T. is in the graveyard: " + string.Join(",", GraveyardIds(opponent)));
    }

    // ------------------------------------------------------------------ 冒烟局

    // 冒烟局：双方同一副 30 张的牌表，贪心对贪心，固定种子，先手轮流，每一步之后查不变量；
    // 每局都要打完、有一边赢（或者平局）。打两副牌表：
    // · 有重名的：这一批 16 张各 1 张、安全护目镜多 1 张，加 13 张白板填充牌（野兽、鱼人、元素、嘲讽随从和两个 6/7）。
    //   牌表里有重名的牌，深岩矿工布莱恩的条件不成立。这一副要求这一批每张牌至少被打出一次。
    // · 没有重名的：这一批 16 张各 1 张，加 14 张各不相同的白板填充牌。布莱恩打出后战吼都触发两次
    //   （探底答两次、岩肤护甲商抽 4 张、索格伦洗 6 张炸药），要求对局里真的走到。
    private static void Smoke()
    {
        var withDuplicates = new List<string>(Batch) { "TOY_907" };
        withDuplicates.AddRange(new[] { "CS2_120", "CS2_120", "CS2_179", "CS2_179", "CS2_168", "CS2_168",
            "CS2_118", "CS2_118", "CS2_121", "CS2_121", "CS2_200", "CS2_200", "CS2_171" });
        Check(withDuplicates.Count == 30, $"the smoke deck lists 30 cards: {withDuplicates.Count}");
        var played = SmokeGames("with duplicates", withDuplicates, 40, null);
        var never = Batch.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in 40 smoke games with duplicates: {string.Join(", ", never)}");
        Console.WriteLine("  every card of the batch was played: " + string.Join(", ", Batch.Select(id => $"{id} {played[id]}")));

        var distinct = new List<string>(Batch);
        distinct.AddRange(new[] { "CS2_120", "CS2_179", "CS2_168", "CS2_118", "CS2_121", "CS2_200", "CS2_171",
            "CS2_172", "CS2_119", "CS2_162", "CS2_125", "CS2_127", "CS2_124", "CS2_131" });
        Check(distinct.Count == 30 && distinct.Distinct().Count() == 30, $"the other smoke deck lists 30 different cards: {distinct.Count}");
        int deepmined = 0, doubled = 0;
        SmokeGames("without duplicates", distinct, 40, (game, task) => {
            // 打出一张牌之后：布莱恩的附魔在它主人的身上，说明它的条件成立；之后再打出的带战吼的随从战吼结算两次。
            if (task.PlayerTaskType != PlayerTaskType.PLAY_CARD || Enchantments(task.Controller, "DEEP_020e") == 0) return;
            if (task.Source.Card.Id == "DEEP_020") deepmined++;
            else if (task.Source.Card[GameTag.BATTLECRY] != 0) doubled++;
        });
        Check(deepmined > 0, $"Deepminer Brann was played in a deck without duplicates and attached Deepmining: {deepmined} times");
        Check(doubled > 0, $"Battlecry minions were played with Deepmining attached: {doubled} times");
        Console.WriteLine($"  without duplicates: Deepminer Brann attached Deepmining {deepmined} times, then {doubled} Battlecry minions were played");
    }

    // 双方用同一副牌表打 games 局：种子 1 起算，先手轮流，贪心对贪心，每一步之后查不变量。
    // 返回每张牌被打出的次数。after 在每一步之后调用。
    private static Dictionary<string, int> SmokeGames(string name, List<string> list, int games, Action<Game, PlayerTask> after)
    {
        var deckList = new Deck {
            HeroDbfId = Cards.FromId("HERO_01").AssetId, Format = FormatType.FT_WILD,
            CardDbfIds = list.GroupBy(id => id).ToDictionary(group => Cards.FromId(group.Key).AssetId, group => group.Count())
        };
        var deck = DeckList.FromCode(DeckSerializer.Serialize(deckList, false), "warrior-1-smoke", "warrior-1-smoke");
        Check(deck.Cards.Count == 30 && Batch.All(id => deck.Cards.Any(card => card.Id == id)),
            $"the smoke deck enters the simulator with 30 cards and every card of the batch");

        var played = new Dictionary<string, int>();
        var clock = Stopwatch.StartNew();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        for (int seed = 1; seed <= games; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                    after?.Invoke(game, task);
                },
                check: true);
            Check(result.Finished, $"warrior-1 smoke ({name}), seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                $"warrior-1 smoke ({name}), seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  warrior-1 smoke ({name}), {games} greedy games in {clock.Elapsed.TotalSeconds:F1} s:"
            + $" player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}");
        return played;
    }
}
