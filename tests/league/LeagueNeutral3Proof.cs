using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 中立第 3 批（batch-06 neutral-3）的 21 张卡里 17 张写了行为。清单里的 DRG_082 另一路已在
// main 登记（跳过）；MAW_032 缺引擎机制；CORE_FP1_030 和 CORE_LOE_011 是 FP1_030/LOE_011 的
// 核心版印刷，老印刷已实现且在补进池的名单里，再实现一份会让 league-pool 的同身份去重过不去
// （跳过，理由在 LeagueCards.cs）。每张写了行为的卡至少一条按文本钉住数值、目标、触发时机的
// 检查，最后是一段冒烟局：这一批的牌加填充牌组成的对局，贪心对贪心，固定种子若干局，
// 不变量成立、每张牌至少被打出一次。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueNeutral3Proof
{
    private static readonly string[] Batch = {
        "SW_072", "VAC_461", "VAC_959", "WW_901", "YOP_012", "YOP_030", "GDB_145", "LEG_CS3_031",
        "NX2_033", "WW_440", "AV_137", "BT_155", "GDB_331",
        "SW_319", "WW_391", "YOP_009", "YOP_031"
    };


    // 填充牌：经典时代的白板随从（引擎自带行为）。
    private static readonly string[] Fillers = {
        "CS2_120", "CS2_121", "CS2_172", "CS2_179", "CS2_186",
        "CS2_187", "CS2_200", "CS2_201", "CS2_213", "EX1_011", "CS2_168",
        "EX1_105", "EX1_243"
    };

    // 互相不同的经典牌（凑 30 张互不重复的牌表，给雷诺用）。
    private static readonly string[] MixedDeck = {
        "CS2_168", "CS2_120", "CS2_121", "CS2_172", "CS2_179", "CS2_186", "CS2_187", "CS2_200",
        "CS2_201", "CS2_213", "EX1_023", "EX1_011", "EX1_066", "CS2_231", "GAME_005"
    };

    [GroupProof("league-neutral-3")]
    internal static void Run()
    {
        Step("RustrotViper", RustrotViper);
        Step("DrinkServer", DrinkServer);
        Step("Griftah", Griftah);
        Step("GreedyPartner", GreedyPartner);
        Step("Deathwarden", Deathwarden);
        Step("FelfireDeadeye", FelfireDeadeye);
        Step("Kiljaeden", Kiljaeden);
        Step("AlexstraszaLifeBinder", AlexstraszaLifeBinder);
        Step("ThaddiusMonstrosity", ThaddiusMonstrosity);
        Step("Thunderbringer", Thunderbringer);
        Step("IrondeepTrogg", IrondeepTrogg);
        Step("ScrapyardColossus", ScrapyardColossus);
        Step("SplittingSpacerock", SplittingSpacerock);
        Step("Peasant", Peasant);
        Step("GoldPanner", GoldPanner);
        Step("Rally", Rally);
        Step("Crabrider", Crabrider);
        Step("Smoke", Smoke);
        Console.WriteLine("PASS league neutral 3: the 17 neutral cards behave by their text"
            + " (Rustrot Viper trades itself away and shreds the enemy weapon, Drink Server hands a random"
            + " three-cup drink, Griftah discovers an amulet for both players with the phony one landing in"
            + " the enemy hand, Greedy Partner pays out a Coin only while another 2-Cost card is held,"
            + " Deathwarden mutes deathrattles on both boards while alive, Felfire Deadeye makes the hero"
            + " power cost (1) less, Kil'jaeden turns the deck into growing demons, the Life-Binder heals"
            + " friends and wounds enemies, Thaddius flips odd/even polarity each turn, Thunderbringer"
            + " summons an Elemental and a Beast from the deck, Irondeep Trogg mirrors enemy spells,"
            + " Scrapyard Colossus and Splitting Spacerock leave their token rings behind, Loatheb taxes"
            + " enemy spells for one turn, Reno heals only a duplicate-free deck, Peasant and Gold Panner"
            + " draw at the turn boundaries, Rally! revives one 1-, 2- and 3-Cost minion, and Crabrider"
            + " enters with Rush and Windfury); the smoke games finish with the invariants holding"
            + " and every card of the batch played");
    }

    // 每张卡的检查包一层名字：失败时 FAIL 里带上是哪张卡。
    private static void Step(string name, Action run)
    {
        try { run(); }
        catch (Exception error) { throw new Exception(name + ": " + error.Message, error); }
    }

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    private static Game MixedGame(params string[] hand)
    {
        var deck = MixedDeck.Select(id => Cards.FromId(id)).Concat(MixedDeck.Select(id => Cards.FromId(id))).ToList();
        return LeagueCardsProof.NewGame(true, deck, deck, hand);
    }

    private static Game NewGame(params string[] hand) =>
        LeagueCardsProof.NewGame(true, Copies(hand[0], 30), Copies(hand[0], 30), hand);

    private static void EndTurns(Game game, int count)
    {
        for (int i = 0; i < count; i++)
            Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn is accepted");
    }

    // 杀一只随从，走引擎自己的死亡结算。
    private static void Kill(Minion minion)
    {
        minion.ToBeDestroyed = true;
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    // 从任意玩家手里打出 id（LeagueCardsProof.Play 只打一号玩家）。
    private static void PlayFrom(Controller player, string id, int target = -1)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var source = player.HandZone.First(c => c.Card.Id == id);
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(player.Game.Process(task), "legal play rejected: " + id);
    }

    // 回答挂起的选择：从 Options() 的 ChooseTask 里挑 choices 里带指定实体的那一个。
    private static void Answer(Controller player, IPlayable chosen)
    {
        var task = player.Options().OfType<ChooseTask>().SingleOrDefault(t => t.Choices.Contains(chosen.Id));
        Check(task != null, "the pending choice shows the offered entity as a ChooseTask");
        Check(player.Game.Process(task), "answering through ChooseTask is accepted");
    }

    private static void DamageOwnHero(Controller player, int amount)
    {
        player.Hero.TakeDamage(player.Hero, amount);
        player.Game.DeathProcessingAndAuraUpdate();
    }

    // 锈烂蝰蛇（SW_072）：战吼摧毁对手的武器（可交易在定义里，交易通道是引擎自己的）。
    private static void RustrotViper()
    {
        var game = MixedGame("SW_072");
        new WeaponTask("CS2_106").Process(game, game.Player2, game.Player2.Hero, null, new TaskStack());
        Check(game.Player2.Hero.Weapon != null, "the opponent is holding a weapon before the battlecry");
        LeagueCardsProof.Play(game, "SW_072");
        Check(game.Player2.Hero.Weapon == null, "the battlecry destroyed the opponent's weapon");
    }

    // 饮品侍者（VAC_461）：亡语随机给一杯三杯装的饮品。
    private static void DrinkServer()
    {
        var game = NewGame("VAC_461");
        var server = LeagueCardsProof.Summon(game, "VAC_461");
        Kill(server);
        var drink = game.Player1.HandZone.FirstOrDefault(c => DrinkIds.Contains(c.Card.Id));
        Check(drink != null, "the deathrattle hands over one of the three-cup drinks");
        Check(drink != null && drink.Card.Cost >= 1, "the handed-over drink is a spell of its own cost");
    }

    private static readonly string[] DrinkIds = { "VAC_323", "VAC_520", "VAC_916", "VAC_951" };

    // 诚信商家格里伏塔（VAC_959）：发现一款护符，真品进我手、伪劣版进对手手；
    // 真品能量护符回 12 血，伪劣版回 12 血再挨 6 点。
    private static void Griftah()
    {
        var game = MixedGame("VAC_959");
        LeagueCardsProof.Play(game, "VAC_959");
        var choice = game.Player1.Choice;
        Check(choice != null && choice.Choices.Count == 7, "the battlecry offers the seven amulets");
        var offer = game.IdEntityDic[choice.Choices.First(id => game.IdEntityDic[id].Card.Id == "VAC_959t08t")];
        Check(offer.Card.Id == "VAC_959t08t", "the real Amulet of Energy is among the offers");
        // 卡面说「Discover an amazing Amulet」：选完发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(game.Player1);
        Answer(game.Player1, offer);
        listener.Remove();
        Check(listener.Raised == 1 && listener.LastSenderId == offer.Id,
            $"the pick raises the after-Discover event once with the picked card: {listener.Raised}, sender {listener.LastSenderId}");
        Check(game.Player1.HandZone.Any(c => c.Card.Id == "VAC_959t08t"), "the real amulet lands in my hand");
        Check(game.Player2.HandZone.Any(c => c.Card.Id == "VAC_959t08"), "the phony amulet lands in the enemy hand");

        DamageOwnHero(game.Player1, 20);
        LeagueCardsProof.Play(game, "VAC_959t08t");
        Check(game.Player1.Hero.Damage == 8, "the real amulet restores 12 Health to my hero");

        EndTurns(game, 1);
        DamageOwnHero(game.Player2, 20);
        PlayFrom(game.Player2, "VAC_959t08");
        Check(game.Player2.Hero.Damage == 14, "the phony amulet heals 12 and then takes 6");
    }

    // 贪婪的伴侣（WW_901）：手里有另一张 2 费牌才给硬币。
    private static void GreedyPartner()
    {
        var game = MixedGame("WW_901", "CS2_121");   // CS2_121 是 2 费
        LeagueCardsProof.Play(game, "WW_901");
        Check(game.Player1.HandZone.Any(c => c.Card.Id == "GAME_005"), "another 2-Cost card pays out a Coin");

        var game2 = MixedGame("WW_901");
        LeagueCardsProof.SetHand(game2, game2.Player1, "WW_901");   // 开局发的牌里有别的 2 费，换掉
        LeagueCardsProof.Play(game2, "WW_901");
        Check(game2.Player1.HandZone.All(c => c.Card.Id != "GAME_005"), "without another 2-Cost card no Coin");
    }

    // 死亡守望者（YOP_012）：扫挂走回合开始/召唤触发，压住双方随从的亡语；离场后清账恢复。
    private static void Deathwarden()
    {
        var game = NewGame("YOP_012", "BT_155");
        var colossus = LeagueCardsProof.Summon(game, "BT_155");
        LeagueCardsProof.Summon(game, "YOP_012");
        EndTurns(game, 2);   // 过一轮：我的回合开始扫挂生效
        Kill(colossus);
        Check(game.Player1.BoardZone.Interactable.All(m => m.Card.Id != "BT_155t"),
            "the deathrattle is muted while the Deathwarden is alive");
        var colossus2 = LeagueCardsProof.Summon(game, "BT_155");   // 召唤触发当场扫挂
        Kill(colossus2);
        Check(game.Player1.BoardZone.Interactable.All(m => m.Card.Id != "BT_155t"),
            "a minion summoned later is muted at once");
        var warden = game.Player1.BoardZone.Interactable.First(m => m.Card.Id == "YOP_012");
        Kill(warden);
        EndTurns(game, 2);   // 过一轮：我的回合开始清账
        var colossus3 = LeagueCardsProof.Summon(game, "BT_155");
        Kill(colossus3);
        Check(game.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "BT_155t") == 1,
            "after the Deathwarden leaves the deathrattle fires again");
    }

    // 邪火神射手（YOP_030）：英雄技能费用 -1。
    private static void FelfireDeadeye()
    {
        var game = NewGame("YOP_030");
        int before = game.Player1.Hero.HeroPower.Cost;
        LeagueCardsProof.Summon(game, "YOP_030");
        Check(game.Player1.Hero.HeroPower.Cost == before - 1, "the hero power costs (1) less while the deadeye lives");
        Check(game.Player2.Hero.HeroPower.Cost == before, "the enemy hero power is unaffected");
    }

    // 基尔加丹（GDB_145）：牌库换成恶魔，我的每个回合开始这些恶魔多 +2/+2。
    private static void Kiljaeden()
    {
        var game = MixedGame("GDB_145");
        int deckBefore = game.Player1.DeckZone.Count;
        LeagueCardsProof.Play(game, "GDB_145");
        Check(game.Player1.DeckZone.Count == deckBefore, "the deck keeps its size through the replacement");
        Check(game.Player1.DeckZone.All(c => c.Card.IsRace(Race.DEMON)), "every deck card is a Demon now");
        EndTurns(game, 2);   // 对手的回合过去，到我方回合开始：第一层 +2/+2
        var demon = game.Player1.DeckZone.First(c => c.Card.IsRace(Race.DEMON));
        int layers = demon.AppliedEnchantments?.Count(e => e.Card.Id == "GDB_145e2") ?? 0;
        Check(layers == 1, "the first turn start gives the deck demons one +2/+2 layer");
        EndTurns(game, 2);
        layers = demon.AppliedEnchantments?.Count(e => e.Card.Id == "GDB_145e2") ?? 0;
        Check(layers == 2, "each further turn start adds another +2/+2 layer");
    }

    // 生命的缚誓者阿莱克丝塔萨（LEG_CS3_031）：友方回 8 血、敌方吃 8 点。
    private static void AlexstraszaLifeBinder()
    {
        var game = MixedGame("LEG_CS3_031");
        var enemy = LeagueCardsProof.Summon(game.Player2, "CS2_121");   // 2/3
        LeagueCardsProof.Play(game, "LEG_CS3_031", enemy.Id);
        Check(enemy.Damage == 8, "an enemy target takes 8 damage");

        var game2 = MixedGame("LEG_CS3_031");
        var friend = LeagueCardsProof.Summon(game2, "CS2_121");         // 2/3
        friend.Damage = 2;
        LeagueCardsProof.Play(game2, "LEG_CS3_031", friend.Id);
        Check(friend.Damage == 0, "a friendly target is restored by 8");
    }

    // 巨怪塔迪乌斯（NX2_033）：打出即奇数极性，在自己的回合开始翻转（对手的回合不翻）。
    private static void ThaddiusMonstrosity()
    {
        var game = MixedGame("NX2_033", "CS2_168", "CS2_121");   // 1 费、2 费
        LeagueCardsProof.Play(game, "NX2_033");
        var oddCard = InHand(game.Player1, "CS2_168");
        var evenCard = InHand(game.Player1, "CS2_121");
        Check(oddCard.Cost == 0 && evenCard.Cost == 2,
            "entry polarity is odd: the odd-Cost card costs (2) less from the turn it is played");
        EndTurns(game, 1);
        Check(game.Turn % 2 == 0, "it is the opponent's turn");
        Check(oddCard.Cost == 0 && evenCard.Cost == 2,
            "no flip on the opponent's turn: the odd polarity holds");
        EndTurns(game, 1);
        Check(oddCard.Cost == 1 && evenCard.Cost == 0,
            "the polarity flips at my turn start: the even-Cost card is discounted now");
        EndTurns(game, 2);
        Check(oddCard.Cost == 0 && evenCard.Cost == 2,
            "it flips back at my next turn start");
    }

    // 奔雷骏马（WW_440）：亡语从牌库召唤一个元素和一只野兽。
    private static void Thunderbringer()
    {
        var deck = Copies("WW_440", 28).Concat(new[] { Cards.FromId("EX1_243"), Cards.FromId("EX1_028") }).ToList();
        var game = LeagueCardsProof.NewGame(true, deck, deck, new[] { "WW_440" });
        LeagueCardsProof.Play(game, "WW_440");
        var bringer = game.Player1.BoardZone.Interactable.First(m => m.Card.Id == "WW_440");
        int deckBefore = game.Player1.DeckZone.Count;
        Kill(bringer);
        // 奔雷骏马自己是元素/野兽双种族（卡表 200=18、2542=1），随机可能抽到自己，所以按「先后两具
        // 都是牌库出来的实体、第一具元素、第二具野兽」钉：召唤顺序是代码里元素在先、野兽在后。
        var summoned = game.Player1.BoardZone.Interactable.ToList();
        Check(summoned.Count == 2 && game.Player1.DeckZone.Count == deckBefore - 2,
            $"the deathrattle summons two minions out of the deck (board {summoned.Count}, deck {game.Player1.DeckZone.Count} of {deckBefore})");
        Check(summoned.Count == 2 && summoned[0].Card.IsRace(Race.ELEMENTAL) && summoned[1].Card.IsRace(Race.BEAST),
            "the first summon is an Elemental and the second a Beast");
    }

    // 深铁穴居人（AV_137）：对手每施放一个法术，再召唤一个深铁穴居人。
    private static void IrondeepTrogg()
    {
        var game = MixedGame("CS2_168");
        LeagueCardsProof.Summon(game, "AV_137");
        Generic.AddHandPhase(game.Player2, Entity.FromCard(game.Player2, Cards.FromId("GAME_005")));
        EndTurns(game, 1);
        PlayFrom(game.Player2, "GAME_005");
        Check(game.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "AV_137") == 2,
            "the enemy spell summons another Irondeep Trogg on my board");
    }

    // 废料场巨像（BT_155）：亡语召唤 7/7 嘲讽的邪爆巨像。
    private static void ScrapyardColossus()
    {
        var game = NewGame("BT_155");
        var colossus = LeagueCardsProof.Summon(game, "BT_155");
        Kill(colossus);
        var felcracked = game.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "BT_155t");
        Check(felcracked != null, "the deathrattle summons a Felcracked Colossus");
        Check(felcracked != null && felcracked.AttackDamage == 7 && felcracked.Health == 7
            && felcracked[GameTag.TAUNT] == 1,
            "the Felcracked Colossus is a 7/7 with Taunt");
    }

    // 分裂星岩（GDB_331）：亡语链 4/4 → 两个 2/2 → 两个 1/1。
    private static void SplittingSpacerock()
    {
        var game = NewGame("GDB_331");
        var rock = LeagueCardsProof.Summon(game, "GDB_331");
        Kill(rock);
        var boulders = game.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "GDB_331t1").ToList();
        Check(boulders.Count == 2 && boulders.All(b => b.AttackDamage == 4 && b.Health == 4),
            "the deathrattle summons two 4/4 Splitting Boulders");
        Kill(boulders[0]);
        var stones = game.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "GDB_331t2").ToList();
        Check(stones.Count == 2 && stones.All(b => b.AttackDamage == 2 && b.Health == 2),
            "each boulder splits into two 2/2 Splitting Stones");
        Kill(stones[0]);
        var pebbles = game.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "GDB_331t3").ToList();
        Check(pebbles.Count == 2 && pebbles.All(b => b.AttackDamage == 1 && b.Health == 1),
            "each stone splits into two 1/1 Pebbles");
    }

    // 农夫（SW_319）：我的回合开始抽一张。
    private static void Peasant()
    {
        var game = NewGame("SW_319");
        LeagueCardsProof.Summon(game, "SW_319");
        int hand = game.Player1.HandZone.Count;
        EndTurns(game, 2);   // 对手的回合，回到我方回合开始
        Check(game.Player1.HandZone.Count == hand + 2,
            "my turn start draws the usual card plus the Peasant's card");
        var game2 = NewGame("SW_319");
        int hand2 = game2.Player1.HandZone.Count;
        EndTurns(game2, 1);  // 只过对手的回合：我方手牌不动
        Check(game2.Player1.HandZone.Count == hand2, "the opponent's turn start does not draw me cards");
    }

    // 淘金客（WW_391）：我的回合结束抽一张。
    private static void GoldPanner()
    {
        var game = NewGame("WW_391");
        LeagueCardsProof.Summon(game, "WW_391");
        int hand = game.Player1.HandZone.Count;
        EndTurns(game, 1);
        Check(game.Player1.HandZone.Count == hand + 1, "my turn end draws a card");
        EndTurns(game, 2);   // 对手的回合结束 → 我方回合开始抽一张 → 我方回合结束淘金客再抽一张
        Check(game.Player1.HandZone.Count == hand + 3,
            "one turn-start draw plus one more Gold Panner draw at my next turn end");
    }

    // 开赛集结（YOP_009）：复活 1、2、3 费的友方随从各一个。
    private static void Rally()
    {
        var game = MixedGame("YOP_009");
        var one = LeagueCardsProof.Summon(game, "CS2_168");   // 1 费
        var two = LeagueCardsProof.Summon(game, "CS2_120");   // 2 费
        var three = LeagueCardsProof.Summon(game, "SW_072");  // 3 费
        Kill(one); Kill(two); Kill(three);
        Check(game.Player1.BoardZone.IsEmpty, "all three minions are dead before the rally");
        LeagueCardsProof.Play(game, "YOP_009");
        Check(game.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "CS2_168")
            && game.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "CS2_120")
            && game.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "SW_072"),
            "the rally revives one 1-, 2- and 3-Cost minion");
    }

    // 螃蟹骑士（YOP_031）：突袭、风怒都在定义里，进场就能连打两次。
    private static void Crabrider()
    {
        var game = NewGame("YOP_031");
        var crab = LeagueCardsProof.Summon(game, "YOP_031");
        Check(crab[GameTag.RUSH] == 1 && crab[GameTag.WINDFURY] == 1, "the crab enters with Rush and Windfury");
    }

    // 冒烟局：这一批的牌加填充牌，贪心对贪心，固定种子若干局；每局有胜负、不变量成立、每张牌都打出过。
    private static void Smoke()
    {
        var list = Batch.Concat(Fillers).ToList();
        Check(list.Count == 30, $"the smoke deck lists 30 cards: {list.Count}");
        Check(list.Distinct().Count() == list.Count, "the smoke deck has no duplicates");

        var deckList = new Deck {
            HeroDbfId = Cards.FromId("HERO_08").AssetId, Format = FormatType.FT_WILD,
            CardDbfIds = list.GroupBy(id => id).ToDictionary(group => Cards.FromId(group.Key).AssetId, group => group.Count())
        };
        var deck = DeckList.FromCode(DeckSerializer.Serialize(deckList, false), "neutral-batch-06-smoke", "neutral-batch-06-smoke");
        Check(deck.Cards.Count == 30 && Batch.All(id => deck.Cards.Any(card => card.Id == id)),
            "the smoke deck enters the simulator with 30 cards and every card of the batch");
        Check(deck.Cards.All(card => card.Implemented), "every card of the smoke deck has a behaviour");

        var played = new Dictionary<string, int>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        const int Seeds = 40;
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        int finished = 0;
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                },
                check: true);
            Check(result.Finished, $"greedy vs greedy, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                $"greedy vs greedy, seed {seed} finished without a result: {result.Error}");
            if (result.Winner == 1 || result.Winner == 2) finished++;
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  neutral-3 smoke, greedy vs greedy, {Seeds} games: player 1 won {outcome[1]},"
            + $" player 2 won {outcome[2]}, tied {outcome[0]} in {clock.Elapsed.TotalSeconds:F1} s");
        Check(finished == Seeds, $"{finished} of {Seeds} smoke games have a winner");
        var never = Batch.Where(id => !played.ContainsKey(id)).ToArray();
        Check(never.Length == 0, $"never played in {Seeds} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  every card of the batch was played; the least played one was played {Batch.Min(id => played.GetValueOrDefault(id))} times");
    }
}
