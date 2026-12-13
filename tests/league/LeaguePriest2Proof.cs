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

// 牧师（第 2 批）16 张卡的行为（清单 batch-10）。登记在 Sets/League/LeagueCards.cs。
// 对局里双方都是牧师英雄（HERO_09），英雄技能费用 2。测试牌都取自基础卡表：
//   随从：CS2_168 鱼人袭击者（1 费 2/1）  CS2_172 血沼迅猛龙（2 费 3/2）  CS2_120 沼泽爬行者（2 费 2/3）
//         CS2_121 冰霜狼步兵（2 费 2/2 嘲讽）  CS2_179 森金持盾卫士（4 费 3/5 嘲讽）  CS2_182 雪人（4 费 4/5）
//         CS2_186 战争傀儡（7 费 7/7）
//   法术：CS2_063 堕落（1 费暗影）  CS2_004 真言术：盾（1 费）  CS2_023 奥术智慧（3 费奥术）  CS2_029 火球术（4 费火焰）
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeaguePriest2Proof
{
    // 这一批写了行为的 16 张卡（卡牌 ID）。
    private static readonly string[] BatchCards = {
        "DMF_187", "REV_011", "REV_246", "REV_253", "VAC_957", "REV_290", "VAC_512", "WON_065",
        "AV_324", "DED_513", "SCH_140", "TSC_209", "EX1_197", "JAM_025", "WW_394", "RLK_816"
    };

    private const int SmokeSeeds = 20;   // 冒烟局的局数：种子 1..SmokeSeeds，先手轮流

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-priest-2")]
    internal static void Run()
    {
        PalmReading();
        HarvesterOfEnvy();
        MysteriousVisitor();
        IdentityTheft();
        ChillinVoljin();
        CathedralOfAtonement();
        BrainMasseuse();
        ShipsChirurgeon();
        ShadowWordDevour();
        DefiasLeper();
        FleshGiant();
        Whirlpool();
        ShadowWordRuin();
        FunnelCake();
        PipThePotent();
        SisterSvalna();
        Smoke();
        Console.WriteLine("PASS league priest 2: Palm Reading discovers a spell and then takes 1 off every spell in hand,"
            + " the discovered one included; Harvester of Envy steals the opponent's original card into hand after a copied"
            + " card is played, from their hand or deck; Mysterious Visitor takes 2 off the cost of the hand's copies from"
            + " the opponent only; Identity Theft discovers one card of the opponent's hand and two of their deck as copies,"
            + " leaving the originals where they are; Chillin' Vol'jin swaps the stats of two chosen minions both ways;"
            + " Cathedral of Atonement gives a minion +2/+1 and draws; Brain Masseuse deals its own damage taken to its"
            + " owner's hero; Ship's Chirurgeon gives every summoned minion +1 Health but not itself;"
            + " Shadow Word: Devour has the chosen minion steal 1 Health from every other minion, killing the ones left at 0;"
            + " Defias Leper deals 2 to a random enemy only while a Shadow spell is held; Flesh Giant costs 1 less for each"
            + " hero Health change on its owner's turns; Whirlpool destroys every minion and every hand and deck copy of them;"
            + " Shadow Word: Ruin destroys the minions with 5 or more Attack; Funnel Cake heals a minion and its neighbours"
            + " and refreshes a mana crystal for each target healed past its max health, counting the full ones and the"
            + " ones missing less than 3 but not an exact fill; Pip the Potent copies each 1-Cost card in hand;"
            + " Sister Svalna adds a Vision of Darkness that discovers a Shadow spell and stays in hand after casting;"
            + " and the batch's cards finish greedy smoke games with every card played");
    }

    // ---- 帮助函数 ----

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static string[] BoardIds(Controller player) => player.BoardZone.Select(m => m.Card.Id).ToArray();

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    private static int CountIn(Controller player, string id, bool deck = false) => deck
        ? player.DeckZone.Count(c => c.Card.Id == id)
        : player.HandZone.Count(c => c.Card.Id == id);

    // 这一批的对局：固定种子、不洗牌、狂野联赛、跳过换牌，开到一号玩家第一回合的行动阶段；双方都是牧师英雄。
    // 牌表默认各是 10 张 CS2_168。要盯「牌表里有本批卡才打开复制标记」的场景，就把那张卡放进牌表。
    private static Game NewGame(IEnumerable<Card> deck1 = null, IEnumerable<Card> deck2 = null)
    {
        var deck = Copies("CS2_168", 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroClass = CardClass.PRIEST, Player2HeroClass = CardClass.PRIEST,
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

    // 从 player 的手里打出「指定的那张实体」（手里可能有同名的两张：复制测试里必须打复制的那张）。
    private static void PlayCopy(Controller player, IPlayable source)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && t.Target == null);
        Check(task != null, "legal play missing for the given entity: " + source.Card.Id);
        Check(player.Game.Process(task), "legal play rejected for the given entity: " + source.Card.Id);
    }

    // 回答挂起的选择：选项就是选项实体自己的编号（发现的选项是搁置区里的展示实体，选择的选项是原实体），
    // 一律走引擎的 TryAnswer（模拟器的 Runner.Act 也是这条路）。
    private static void Answer(Controller player, int offerId)
    {
        var game = player.Game;
        Check(player.Choice != null, "a choice is pending");
        var task = player.Options().OfType<ChooseTask>()
            .SingleOrDefault(t => t.Choices.Count == 1 && t.Choices[0] == offerId);
        Check(task != null, "the pending choice offers the expected option as a ChooseTask in Options()");
        var pending = game.GetPendingDecisions().Single(d => d.ControllerId == player.Id);
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, player.Id, task.Choices), out var error),
            "answering through TryAnswer is accepted: " + error);
    }

    // 挂起选择的选项实体（照选项顺序）。
    private static IPlayable[] Offers(Controller player) => player.Choice.Choices
        .Select(id => player.Game.IdEntityDic[id]).ToArray();

    // ---- 每张卡 ----

    // 解读手相（DMF_187）：发现一张法术牌，然后手里所有法术（含发现到手的那张）各减 1 费。
    private static void PalmReading()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "DMF_187", "CS2_029", "CS2_023", "CS2_186");
        Play(player, "DMF_187");
        var offers = Offers(player);
        Check(player.Choice != null && offers.Length >= 1 && offers.Length <= 3 && offers.All(p => p.Card.Type == CardType.SPELL),
            "Palm Reading discovers spells (up to three)");
        int chosenId = offers[0].Id;
        int chosenCost = offers[0].Card.Cost;
        Answer(player, chosenId);
        var chosen = player.HandZone.First(c => c.Card.Id == offers[0].Card.Id);
        Check(chosen.Id == chosenId, "the chosen offer entity entered hand");
        Check(InHand(player, "CS2_029").Cost == 3 && InHand(player, "CS2_023").Cost == 2
                && InHand(player, "CS2_186").Cost == 7 && chosen.Cost == chosenCost - 1,
            $"every spell in hand costs 1 less including the discovered one ({chosenCost} -> {chosen.Cost}), minions don't");
    }

    // 嫉妒收割者（REV_011）：打出对手的复制后把本体偷过来（手牌、牌库各一个场景）。
    private static void HarvesterOfEnvy()
    {
        // 牌表里有 REV_011 才打开复制标记（PayloadRules.CaptureTracking）。
        var game = NewGame(DeckOf("REV_011", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168"));
        var player = game.Player1;
        var opponent = game.Player2;
        SetHand(game, player, "REV_011", "CS2_172");
        SetHand(game, opponent, "CS2_172", "CS2_120");
        Summon(player, "REV_011");
        var original = InHand(opponent, "CS2_172");
        var copy = Generic.Copy(player, player.Hero, original, Zone.HAND);
        Check(PayloadRules.CopiedFromOpponent(copy), "the copy made from the opponent's card is marked as copied from the opponent");
        int originalId = original.Id;
        PlayCopy(player, copy);
        Check(player.HandZone.Any(c => c.Card.Id == "CS2_172" && c.Id == originalId),
            "after playing the copy the opponent's original card is stolen into hand");
        Check(CountIn(opponent, "CS2_172") == 0, "the opponent no longer holds the original");

        // 牌库里的本体：抽指定牌的共享办法把它偷上来（本体原实体进手牌）。
        var deckOriginal = opponent.DeckZone.First(c => c.Card.Id == "CS2_168");
        var deckCopy = Generic.Copy(player, player.Hero, deckOriginal, Zone.HAND);
        int deckOriginalId = deckOriginal.Id;
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == deckCopy.Id);
        Check(task != null && player.Game.Process(task), "playing the deck copy is accepted");
        Check(player.HandZone.Any(c => c.Card.Id == "CS2_168" && c.Id == deckOriginalId),
            "the original from the opponent's deck is stolen into hand as the same entity");
        Check(opponent.DeckZone.All(c => c.Id != deckOriginalId), "the opponent's deck lost the stolen original");
    }

    // 神秘访客（REV_246）：战吼给手里「从对手处复制的」卡各减 2 费，自己的牌不动。
    private static void MysteriousVisitor()
    {
        var game = NewGame(DeckOf("REV_246", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168"));
        var player = game.Player1;
        var opponent = game.Player2;
        SetHand(game, opponent, "CS2_172", "CS2_120", "CS2_186");
        SetHand(game, player, "REV_246", "CS2_179");
        var firstCopy = Generic.Copy(player, player.Hero, InHand(opponent, "CS2_172"), Zone.HAND);
        var secondCopy = Generic.Copy(player, player.Hero, InHand(opponent, "CS2_120"), Zone.HAND);
        Check(firstCopy.Cost == 2 && secondCopy.Cost == 2 && InHand(player, "CS2_179").Cost == 4,
            "the copies and the own card start at their printed costs");
        Play(player, "REV_246");
        Check(firstCopy.Cost == 0 && secondCopy.Cost == 0, "the cards copied from the opponent cost 2 less (floor 0)");
        Check(InHand(player, "CS2_179").Cost == 4, "the own card keeps its printed cost");
    }

    // 盗用身份（REV_253）：发现对手的一张手牌 + 两张牌库的复制，本体不动。
    private static void IdentityTheft()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        SetHand(game, player, "REV_253");
        SetHand(game, opponent, "CS2_186");
        DeckOfOnly(opponent, "CS2_172", "CS2_120");
        Play(player, "REV_253");
        var offers = Offers(player);
        Check(player.Choice != null && offers.Length == 3
                && offers.Count(p => p.Card.Id == "CS2_186") == 1 && offers.Count(p => p.Card.Id == "CS2_172") == 1
                && offers.Count(p => p.Card.Id == "CS2_120") == 1,
            "the discover offers one card of the opponent's hand and two of their deck");
        var opponentsCopy = InHand(opponent, "CS2_186");
        // 卡面说「发现」：选完发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(player);
        Answer(player, offers.Single(p => p.Card.Id == "CS2_186").Id);
        listener.Remove();
        Check(listener.Raised == 1 && listener.LastSenderId == offers.Single(p => p.Card.Id == "CS2_186").Id,
            $"the pick raises the after-Discover event once with the picked card: {listener.Raised}, sender {listener.LastSenderId}");
        var stolen = player.HandZone.Single(c => c.Card.Id == "CS2_186");
        Check(stolen.Id != opponentsCopy.Id && stolen.Cost == 7, "the chosen card entered hand as a fresh copy at its printed cost");
        Check(InHand(opponent, "CS2_186").Id == opponentsCopy.Id, "the opponent's original card stayed in their hand");
        Check(CountIn(opponent, "CS2_172", deck: true) >= 1 && CountIn(opponent, "CS2_120", deck: true) >= 1,
            "the opponent's deck kept both offered cards");
    }

    // 惬意的沃金（VAC_957）：选 2 个随从，属性互换（各自挂一张交换附魔）。
    private static void ChillinVoljin()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var mine = Summon(player, "CS2_172");          // 3/2
        var theirs = Summon(opponent, "CS2_120");      // 2/3
        SetHand(game, player, "VAC_957");
        Play(player, "VAC_957", mine.Id);
        var offers = Offers(player);
        Check(player.Choice != null && offers.Length == 2 && offers.Any(p => p.Id == theirs.Id),
            "the second choice offers the other board minions (Vol'jin's own body included)");
        Answer(player, theirs.Id);
        Check(mine.AttackDamage == 2 && mine.Health == 3 && theirs.AttackDamage == 3 && theirs.Health == 2,
            $"the two chosen minions swapped stats: mine {mine.AttackDamage}/{mine.Health}, theirs {theirs.AttackDamage}/{theirs.Health}");
        Check(mine.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_957e") == true
                && theirs.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_957e") == true,
            "both minions carry the swap enchantment");
    }

    // 赎罪教堂（REV_290）：地标激活给一个随从 +2/+1 并抽一张牌。
    private static void CathedralOfAtonement()
    {
        var game = NewGame();
        var player = game.Player1;
        var minion = Summon(player, "CS2_120");        // 2/3
        SetHand(game, player, "REV_290", "CS2_168");
        Play(player, "REV_290");
        var location = player.BoardZone.GetLocations().Single(l => l.Card.Id == "REV_290");
        int handBefore = player.HandZone.Count;
        Check(game.Process(new ActivateLocationTask(player, location, minion)), "activating the location is accepted");
        Check(minion.AttackDamage == 4 && minion.Health == 4, $"the target minion gained +2/+1: {minion.AttackDamage}/{minion.Health}");
        Check(player.HandZone.Count == handBefore + 1, "activating drew a card");
        Check(location.Durability == 2, $"the location spent one durability: {location.Durability}");
    }

    // 心灵按摩师（VAC_512）：本随从每受一次伤害，等量的伤害打在自己的英雄上。
    private static void BrainMasseuse()
    {
        var game = NewGame();
        var player = game.Player1;
        var masseuse = Summon(player, "VAC_512");      // 2/3
        Check(player.Hero.Health == 30 && game.Player2.Hero.Health == 30, "both heroes start at 30");
        masseuse.TakeDamage(player.Hero, 2);
        Check(player.Hero.Health == 28, $"2 damage taken dealt 2 to its owner's hero: {player.Hero.Health}");
        Check(game.Player2.Hero.Health == 30, "the enemy hero takes nothing");
        masseuse.TakeDamage(player.Hero, 1);
        Check(player.Hero.Health == 27 && masseuse.Health == 0, "1 damage taken dealt 1 and killed the masseuse");
    }

    // 随船外科医师（WON_065）：召唤的随从各得 +1 生命，它自己不加。
    private static void ShipsChirurgeon()
    {
        var game = NewGame();
        var player = game.Player1;
        var surgeon = Summon(player, "WON_065");       // 1/2
        var minion = Summon(player, "CS2_172");        // 3/2
        Check(minion.Health == 3, "a minion summoned after the surgeon gains +1 Health");
        Check(surgeon.AttackDamage == 1 && surgeon.Health == 2, "the surgeon itself is not buffed");
        var enemy = Summon(game.Player2, "CS2_120");   // 2/3
        Check(enemy.Health == 3, "the enemy's summons are not buffed");
    }

    // 暗言术：噬（AV_324）：选中的随从从所有其他随从处各偷 1 点生命；被偷到 0 的当场死亡。
    private static void ShadowWordDevour()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var chosen = Summon(player, "CS2_186");        // 7/7
        var friendly = Summon(player, "CS2_172");      // 3/2
        var enemyOne = Summon(opponent, "CS2_168");    // 2/1
        var enemyTwo = Summon(opponent, "CS2_179");    // 3/5
        SetHand(game, player, "AV_324");
        Play(player, "AV_324", chosen.Id);
        Check(chosen.Health == 10, $"the chosen minion stole 3 Health total: {chosen.Health}");
        Check(friendly.Health == 1 && enemyTwo.Health == 4, $"the other minions each lost 1 Health: {friendly.Health}, {enemyTwo.Health}");
        Check(enemyOne.Zone.Type == Zone.GRAVEYARD, "the minion stolen to 0 Health died");
    }

    // 迪菲亚麻风侏儒（DED_513）：手里有暗影法术才打 2 点（随机敌方角色），没有就不打。
    private static void DefiasLeper()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var enemyMinion = Summon(opponent, "CS2_120");  // 2/3
        SetHand(game, player, "DED_513", "CS2_063");    // CS2_063 堕落是暗影法术
        Play(player, "DED_513");
        int damageDealt = opponent.Hero.Damage + enemyMinion.Damage;
        Check(damageDealt == 2 && (enemyMinion.Damage == 2 || opponent.Hero.Damage == 2),
            $"2 damage went to one random enemy character (hero {opponent.Hero.Damage}, minion {enemyMinion.Damage})");
        Check(player.HandZone.Count(c => c.Card.Id == "CS2_063") == 1, "the Shadow spell stayed in hand");

        // 手里没有暗影法术：什么都不打。
        var game2 = NewGame();
        SetHand(game2, game2.Player1, "DED_513", "CS2_023");
        Play(game2.Player1, "DED_513");
        Check(game2.Player2.Hero.Damage == 0, "without a held Shadow spell nothing is dealt");
    }

    // 血肉巨人（SCH_140）：你的英雄在你的回合里生命每变化一次，费用减 1。
    private static void FleshGiant()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "SCH_140", "CS2_029");
        Check(InHand(player, "SCH_140").Cost == 10, "the Flesh Giant starts at its printed cost");
        player.Hero.TakeDamage(player.Hero, 4);
        game.AuraUpdate();   // 费用在光环更新的边界重算（真实对局里每次行动结算完都会走这一步）。
        Check(InHand(player, "SCH_140").Cost == 9, $"4 damage to the hero made it cost 9: {InHand(player, "SCH_140").Cost}");
        HealingRules.Heal(InHand(player, "CS2_029"), new[] { (ICharacter)player.Hero }, 2);
        game.AuraUpdate();
        Check(InHand(player, "SCH_140").Cost == 8, $"healing 2 (a change too) made it cost 8: {InHand(player, "SCH_140").Cost}");
        game.Player2.Hero.TakeDamage(player.Hero, 5);
        game.AuraUpdate();
        Check(InHand(player, "SCH_140").Cost == 8, "the enemy hero's Health changes don't count");
    }

    // 湍流旋涡（TSC_209）：消灭所有随从，以及它们在双方手牌和牌库里的所有复制。
    private static void Whirlpool()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        Summon(player, "CS2_172");
        Summon(player, "CS2_120");
        Summon(opponent, "CS2_179");
        SetHand(game, player, "TSC_209", "CS2_172");               // 手里一张复制
        LeagueCardsProof.PutOnTop(player, "CS2_120");              // 牌库一张复制
        LeagueCardsProof.PutOnTop(opponent, "CS2_179");            // 对面牌库一张复制
        int playerDeck = player.DeckZone.Count, opponentDeck = opponent.DeckZone.Count;
        Play(player, "TSC_209");
        Check(player.BoardZone.Count == 0 && opponent.BoardZone.Count == 0, "every minion on both boards died");
        Check(CountIn(player, "CS2_172") == 0 && CountIn(player, "CS2_120", deck: true) == 0
                && CountIn(opponent, "CS2_179", deck: true) == 0,
            "every hand and deck copy of the destroyed minions is destroyed too");
        Check(player.DeckZone.Count == playerDeck - 1 && opponent.DeckZone.Count == opponentDeck - 1,
            "the destroyed deck copies are gone from the deck");
    }

    // 暗言术：毁（EX1_197）：消灭攻击力大于等于 5 的随从，小的活着。
    private static void ShadowWordRuin()
    {
        var game = NewGame();
        var player = game.Player1;
        var big = Summon(player, "CS2_186");        // 7/7
        var big2 = Summon(player, "CS2_200");       // 6/7
        var mid = Summon(player, "CS2_179");        // 3/5
        var small = Summon(player, "CS2_120");      // 2/3
        SetHand(game, player, "EX1_197");
        Play(player, "EX1_197");
        Check(big.Zone.Type == Zone.GRAVEYARD && big2.Zone.Type == Zone.GRAVEYARD
                && mid.Zone.Type == Zone.PLAY && small.Zone.Type == Zone.PLAY,
            "the minions with 5 or more Attack died, the 3 and 2 Attack ones survived");
    }

    // 漏斗蛋糕（JAM_025）：为一个随从及其相邻随从各恢复 3 点；每有一个过量治疗，本回合复原 1 个法力水晶。
    // 「过量治疗」照游戏关键词的规则算：治疗量超过所缺生命的（治完会超过上限）就算——满血的（缺 0）和
    // 缺 1、2 点的都算，正好补满的（缺 3）不算（hearthstone.wiki.gg 的 Overheal 词条：healed past max health，
    // 满血的也触发，上限 3→5 时要治过 5 才算）。
    private static void FunnelCake()
    {
        var game = NewGame();
        var player = game.Player1;
        var left = Summon(player, "CS2_186");       // 7/7
        var middle = Summon(player, "CS2_172");     // 3/2
        var right = Summon(player, "CS2_120");      // 2/3
        left.TakeDamage(player.Hero, 3);            // 缺 3 点：3 点治疗正好补满，不算过量
        middle.TakeDamage(player.Hero, 1);          // 缺 1 点：治 3 超出所缺，算过量
        SetHand(game, player, "JAM_025", "CS2_029");
        Play(player, "JAM_025", middle.Id);
        Check(left.Health == 7, "the neighbour missing exactly 3 was filled up exactly (no overheal)");
        Check(middle.Health == 2 && right.Health == 3, "the minion missing 1 was overhealed, the full one stays full");
        Check(player.TemporaryMana == 2,
            $"the full neighbour and the one missing 1 count as overhealed, the exact fill doesn't: {player.TemporaryMana}");
    }

    // 皮普，强力水霸（WW_394）：战吼复制手里每张 1 费的牌。
    private static void PipThePotent()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "WW_394", "CS2_063", "CS2_004", "CS2_023", "CS2_029");
        Play(player, "WW_394");
        Check(CountIn(player, "CS2_063") == 2 && CountIn(player, "CS2_004") == 2
                && CountIn(player, "CS2_023") == 1 && CountIn(player, "CS2_029") == 1,
            "each 1-Cost card in hand was copied, the others weren't");
    }

    // 女武神席瓦娜（RLK_816）+ 黑暗幻象（RLK_816t3）：战吼置入一张幻象；幻象发现暗影法术，施放后回到手牌。
    private static void SisterSvalna()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "RLK_816");
        Play(player, "RLK_816");
        var vision = InHand(player, "RLK_816t3");
        Check(vision.Cost == 3, "the Vision of Darkness was added to hand at cost 3");
        Play(player, "RLK_816t3");
        var offers = Offers(player);
        Check(player.Choice != null && offers.Length >= 1
                && offers.All(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 6),
            $"casting the Vision discovers {offers.Length} Shadow spells");
        Answer(player, offers[0].Id);
        Check(CountIn(player, "RLK_816t3") == 1 && InHand(player, "RLK_816t3").Cost == 3,
            "the Vision stayed in hand after casting, still at cost 3");
        Check(CountIn(player, offers[0].Card.Id) == 1, "the discovered Shadow spell entered hand");
    }

    // ---- 冒烟局 ----

    // 冒烟局：两副牌表都由这一批能打出的牌加填充牌组成（填充牌是 CS2_172 血沼迅猛龙和 CS2_182 雪人），
    // 牧师英雄，贪心对贪心、固定种子，先手轮流。照 LeaguePriest1Proof 的做法：每一步之后查不变量，
    // 每局都要打完、有一边赢（或平局），这一批每张牌至少被打出过一次。
    private static void Smoke()
    {
        var all = SmokeDeck("priest-2 all",
            ("DMF_187", 2), ("REV_011", 2), ("REV_246", 2), ("REV_253", 2), ("VAC_957", 2), ("REV_290", 2),
            ("VAC_512", 2), ("WON_065", 2), ("AV_324", 2), ("DED_513", 2), ("JAM_025", 2), ("WW_394", 2),
            ("TSC_209", 2), ("SCH_140", 1), ("EX1_197", 1), ("RLK_816", 1), ("CS2_172", 1));
        var copies = SmokeDeck("priest-2 copies",
            ("DMF_187", 2), ("REV_011", 2), ("REV_246", 2), ("REV_253", 2), ("VAC_957", 2), ("REV_290", 2),
            ("VAC_512", 2), ("WON_065", 2), ("AV_324", 2), ("DED_513", 2), ("JAM_025", 2), ("WW_394", 2),
            ("CS2_172", 3), ("CS2_182", 3));
        foreach (var deck in new[] { all, copies })
            Check(deck.Cards.Count == 30 && deck.Cards.All(card => card.Implemented),
                $"the deck list {deck.Id} holds 30 cards, each with a behaviour: {deck.Cards.Count} cards");

        var played = new Dictionary<string, int>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        for (int seed = 1; seed <= SmokeSeeds; seed++)
        {
            var spec = new GameSpec(all, copies, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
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
        Console.WriteLine($"  {SmokeSeeds} smoke games (all cards vs the copy half) in {clock.Elapsed.TotalSeconds:F1} s:"
            + $" player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}");
        var never = BatchCards.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in {SmokeSeeds} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  every card of the batch was played; the least played one was played {BatchCards.Min(id => played[id])} times");
    }

    // 用引擎自带的 DeckSerializer 拼一副牌表字符串（和游戏里复制出来的一样），再照模拟器的入口读回 DeckList。
    private static LeagueSim.DeckList SmokeDeck(string id, params (string Card, int Count)[] cards)
    {
        var deck = new Deck { HeroDbfId = Cards.FromId("HERO_09").AssetId, Format = FormatType.FT_WILD };
        foreach (var (card, count) in cards) deck.CardDbfIds[Cards.FromId(card).AssetId] = count;
        return LeagueSim.DeckList.FromCode(DeckSerializer.Serialize(deck, false), id, id);
    }
}
