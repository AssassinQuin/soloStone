using System;
using System.Collections.Generic;
using System.Diagnostics;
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

// 战士（第 2 批）14 张联赛新卡的行为，登记在 Sets/League/LeagueCards.cs。
// 每张卡按文本钉住数值、目标和触发时机；最后是一段冒烟局：双方用“这一批加填充牌”的牌表贪心对贪心打若干局。
// 帮助函数借用 LeagueCardsProof 和第 1 批 proof 的（SetHand、Summon），对局两边都是战士英雄（HERO_01）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueWarrior2Proof
{
    // 这一批的 14 张卡（登记过的行为）。DRG_024（空中悍匪）在另一批已经做过，不重复；
    // DED_527（铁匠锤）做不了：引擎的交易动作（TradeCardTask）不发任何触发、不进任何卡的行为，
    // “在你交易此牌后”没有挂点，需要引擎级的交易触发才能写，按本轮的规矩跳过。
    private static readonly string[] Batch = {
        "CS3_008", "ETC_372", "BT_124", "MAW_027", "AV_322", "REV_332", "SW_023",
        "AV_109", "SW_029", "TTN_811", "JAM_014", "JAM_013", "BAR_847", "ETC_417"
    };

    private static readonly string[] Enchants = {
        "CS3_008e", "BT_124e", "REV_332e", "TTN_811e", "JAM_013e", "BAR_847e", "ETC_417e"
    };

    [GroupProof("league-warrior-2")]
    internal static void Run()
    {
        Registered();
        BloodsailDeckhand();
        RoaringApplause();
        CorsairCache();
        CallToTheStand();
        SnowedIn();
        AnimaExtractor();
        Provoke();
        FrozenBuckler();
        HarborScamp();
        OdynPrimeDesignate();
        BackstageBouncer();
        JamSession();
        Rokara();
        BlackrockNRoll();
        Smoke();
        Console.WriteLine("PASS league warrior 2: Bloodsail Deckhand makes the next weapon cost 1 less and only that"
            + " weapon; Roaring Applause draws once per distinct minion type you control plus one; Corsair Cache"
            + " draws a weapon and gives it +1/+1; Call to the Stand summons a random minion from the enemy hand;"
            + " Snowed In destroys a damaged minion and freezes all other minions; Anima Extractor gives a random"
            + " hand minion +1/+1 whenever a friendly minion takes damage; Provoke makes every enemy minion that"
            + " can attack hit the chosen friendly minion; Frozen Buckler gains 10 Armor and loses 5 at the start"
            + " of the next turn; Harbor Scamp draws a Pirate; Odyn turns every Armor gain into that much Attack"
            + " for that turn for the rest of the game, the weapon never leaking into the hero base attack; Backstage Bouncer transforms a friendly minion into a"
            + " fresh copy of itself; Jam Session gives +3/+3 and deals 1 (spell boosted) to all other minions"
            + " with Overload 1; Rokara gives the attacker +1/+1 after it attacks and survives; Blackrock 'n'"
            + " Roll gives deck minions Attack and Health equal to their Cost;"
            + " smoke games with the batch finish with the invariants holding and every card played");
    }

    // ------------------------------------------------------------------ 帮助函数

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    // entity 身上挂着的卡牌 ID 为 id 的附魔张数。身上一个附魔都没有时 AppliedEnchantments 是空的引用（null）。
    private static int Enchantments(IEntity entity, string id) =>
        entity.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    // 两边都是战士英雄（HERO_01）的联赛对局，其余同 LeagueCardsProof.NewGame：固定种子、不洗牌、跳过换牌，
    // 到一号玩家第一回合（game.Turn 为 1）的行动阶段。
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

    // 从 player 的手里打出 id；target 是目标实体的编号，-1 表示无目标。法力顶满 10。
    private static void Play(Game game, Controller player, string id, int target = -1)
    {
        var source = InHand(player, id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    // 打出 id 时引擎必须给不出这个目标（或整张牌打不出）。
    private static void PlayMissing(Game game, Controller player, string id, int target)
    {
        var source = InHand(player, id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && t.Target?.Id == target);
        Check(task == null, "play with this target must not be legal: " + id);
    }

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    private static void Pass(Game game, Controller player) =>
        Check(game.Process(EndTurnTask.Any(player)), "end turn is accepted");

    // 给 player 的英雄加 amount 点护甲（ArmorTask），随后照引擎的流程刷新一次光环。
    private static void GainArmor(Game game, Controller player, int amount, bool opponent = false)
    {
        new ArmorTask(amount, opponent).Process(game, player, player.Hero, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
    }

    // 造成 amount 点伤害（不毒），随后照引擎的流程结算一次死亡。
    private static void Damage(Game game, ICharacter target, int amount)
    {
        Generic.DamageCharFunc(target.Controller.Opponent.Hero, target, amount, false);
        game.DeathProcessingAndAuraUpdate();
    }

    // 让 attacker 攻击 defender（走 Options 里的合法攻击任务）。
    private static void Attack(Game game, Minion attacker, ICharacter defender)
    {
        var task = attacker.Controller.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == attacker.Id && t.Target?.Id == defender.Id);
        Check(task != null, "legal attack missing: " + attacker.Card.Id);
        Check(game.Process(task), "legal attack rejected: " + attacker.Card.Id);
        game.DeathProcessingAndAuraUpdate();
    }

    // 牌库只剩给的那几张（从上往下）：原来的牌挪到搁置区，再把这几张放到牌库底。
    private static void DeckOfOnly(Controller player, params string[] idsUpperToBottom)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        foreach (var id in idsUpperToBottom)
            player.DeckZone.Add(Entity.FromCard(player, Cards.FromId(id)), 0);
    }

    // ------------------------------------------------------------------ 登记

    private static void Registered()
    {
        foreach (string id in Batch)
            Check(Cards.FromId(id).Implemented, id + " has a behaviour");
        // 衍生：八个只当附魔/触发载体用的。
        foreach (string id in Enchants)
            Check(Cards.FromId(id) != null && Cards.FromId(id).Implemented, id + " has a definition and a behaviour");
        Check(Cards.FromId("SW_023")[GameTag.TRADEABLE] == 1, "Provoke is Tradeable by its card data");
        Check(Cards.FromId("JAM_013")[GameTag.OVERLOAD] == 1, "Jam Session has Overload (1) in its card data");
    }

    // ------------------------------------------------------------------ 血帆桨手

    // 血帆桨手（CS3_008）：战吼让下一张武器牌费用减 1，打出武器后不再减。
    private static void BloodsailDeckhand()
    {
        var game = NewGame(hand1: new[] { "CS3_008", "CS2_106", "CS2_120" });
        var player = game.Player1;
        // 引擎里的炽炎战斧（CS2_106，削弱前的奥金斧）按削弱后的 3 费 3/2 记；牌库再放一把，用来验证便宜只给一张。
        DeckOfOnly(player, "CS2_106");
        Check(InHand(player, "CS2_106").Cost == 3, "Fiery War Axe costs 3 before the Battlecry");
        Play(game, player, "CS3_008");
        Check(InHand(player, "CS2_106").Cost == 2, $"the weapon costs 2 now: {InHand(player, "CS2_106").Cost}");
        Check(InHand(player, "CS2_120").Cost == 2, "the minion in hand keeps its Cost");
        int mana = player.RemainingMana;
        Play(game, player, "CS2_106");
        Check(player.UsedMana == 2, $"the discounted weapon was played for 2: {player.UsedMana} used");
        Check(player.Hero.Weapon != null && player.Hero.Weapon.AttackDamage == 3 && player.Hero.Weapon.Durability == 2,
            "the weapon itself is a normal 3/2");
        // 便宜只给一张武器：打出之后，再抽上来的武器照常是全价。
        var drawn = Generic.Draw(player);
        game.DeathProcessingAndAuraUpdate();
        Check(drawn != null && drawn.Card.Id == "CS2_106" && drawn.Cost == 3,
            $"a weapon drawn afterwards costs full price: {drawn?.Card.Id} {drawn?.Cost}");

        // 手里没有武器时战吼也没事：之后抽上来的武器是减过的。
        game = NewGame(hand1: new[] { "CS3_008" });
        player = game.Player1;
        DeckOfOnly(player, "CS2_106");
        Play(game, player, "CS3_008");
        drawn = Generic.Draw(player);
        game.DeathProcessingAndAuraUpdate();
        Check(drawn.Card.Id == "CS2_106" && drawn.Cost == 2,
            $"a weapon drawn after the Battlecry keeps the discount: {drawn.Cost}");
    }

    // ------------------------------------------------------------------ 掌声雷动

    // 掌声雷动（ETC_372）：先抽一张，再每控制一种不同类型的随从多抽一张。
    private static void RoaringApplause()
    {
        // 野兽 + 鱼人：两种类型，抽 3 张。
        var game = NewGame(hand1: new[] { "ETC_372" });
        var player = game.Player1;
        var beast = Summon(player, "CS2_171");
        var murloc = Summon(player, "CS2_168");
        LeagueCardsProof.SetHand(game, player, "ETC_372");
        DeckOfOnly(player, "CS2_029", "CS2_120", "CS2_179");
        int health = player.Hero.Health;
        Play(game, player, "ETC_372");
        Check(player.HandZone.Count == 3 && player.DeckZone.IsEmpty,
            $"one Beast plus one Murloc means 3 draws and an empty deck: hand {player.HandZone.Count}");
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0, "no fatigue hit with 3 cards in the deck");

        // 两只野兽：一种类型，抽 2 张。
        game = NewGame(hand1: new[] { "ETC_372" });
        player = game.Player1;
        Summon(player, "CS2_171");
        Summon(player, "CS2_171");
        LeagueCardsProof.SetHand(game, player, "ETC_372");
        DeckOfOnly(player, "CS2_029", "CS2_120");
        Play(game, player, "ETC_372");
        Check(player.HandZone.Count == 2 && player.DeckZone.IsEmpty,
            $"two Beasts of one type mean 2 draws: hand {player.HandZone.Count}");

        // 空场：只抽 1 张。
        game = NewGame(hand1: new[] { "ETC_372" });
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "ETC_372");
        DeckOfOnly(player, "CS2_029");
        Play(game, player, "ETC_372");
        Check(player.HandZone.Count == 1 && player.DeckZone.IsEmpty,
            $"an empty board means 1 draw: hand {player.HandZone.Count}");
    }

    // ------------------------------------------------------------------ 海盗藏品

    // 海盗藏品（BT_124）：抽一张武器并给它 +1/+1（攻击和耐久都加 1）。
    private static void CorsairCache()
    {
        var game = NewGame(hand1: new[] { "BT_124" });
        var player = game.Player1;
        // 牌库底从上往下：火球、奥金斧（CS2_106 是 3/2 武器）、冰霜狼 grunt。武器夹在中间也可以被找到。
        DeckOfOnly(player, "CS2_029", "CS2_106", "CS2_121");
        int health = player.Hero.Health;
        Play(game, player, "BT_124");
        var weapon = (Weapon)InHand(player, "CS2_106");
        Check(weapon != null, "the weapon came into the hand");
        // 附魔 +1/+1 之后是 4/3（奥金斧 3/2）。
        Check(weapon.AttackDamage == 4 && weapon.Durability == 3,
            $"the drawn weapon is a buffed 4/3: {weapon.AttackDamage}/{weapon.Durability}");
        Check(Enchantments(weapon, "BT_124e") == 1, "the buff sits on the weapon as BT_124e");
        Check(player.DeckZone.Count == 2 && player.Hero.Health == health && player.Hero.Fatigue == 0,
            "one card left the deck, no fatigue");

        // 牌库里没有武器：什么都不抽，不吃疲劳。
        game = NewGame(hand1: new[] { "BT_124" });
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "BT_124");
        DeckOfOnly(player, "CS2_029", "CS2_120");
        health = player.Hero.Health;
        Play(game, player, "BT_124");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 2 && player.Hero.Health == health
            && player.Hero.Fatigue == 0, "no weapon in the deck draws nothing and no fatigue");
    }

    // ------------------------------------------------------------------ 传唤出庭

    // 传唤出庭（MAW_027）：对手从手牌里随机召唤一个随从。
    // 对手的牌库全是火球：开局补牌不会带进别的随从，随机的召唤结果可钉。
    private static void CallToTheStand()
    {
        var fireballs = Copies("CS2_029", 12);
        var game = NewGame(Copies("CS2_168", 10), fireballs, hand2: new[] { "CS2_179", "CS2_029" },
            hand1: new[] { "MAW_027" });
        var player = game.Player1;
        var opponent = game.Player2;
        Check(opponent.BoardZone.IsEmpty && opponent.HandZone.Any(c => c.Card.Id == "CS2_179"),
            "the opponent starts with the Sen'jin in hand");
        Play(game, player, "MAW_027");
        Check(!opponent.HandZone.Any(c => c.Card.Id == "CS2_179"),
            "the Sen'jin left the opponent's hand");
        var summoned = opponent.BoardZone.Single();
        Check(summoned.Card.Id == "CS2_179" && summoned.Health == 5,
            $"the Sen'jin was summoned onto the opponent's board: {summoned.AttackDamage}/{summoned.Health}");

        // 对手战场满了：留在手里，不召唤。
        game = NewGame(Copies("CS2_168", 10), fireballs, hand2: new[] { "CS2_179", "CS2_029" },
            hand1: new[] { "MAW_027" });
        player = game.Player1;
        opponent = game.Player2;
        for (int i = 0; i < 7; i++)
            Summon(opponent, "CS2_121");
        Check(opponent.BoardZone.IsFull, "the enemy board is full");
        Play(game, player, "MAW_027");
        Check(opponent.BoardZone.Count == 7 && opponent.HandZone.Any(c => c.Card.Id == "CS2_179"),
            "a full enemy board leaves the minion in hand");

        // 对手手里没有随从：什么都不发生。
        game = NewGame(Copies("CS2_168", 10), fireballs, hand2: new[] { "CS2_029" }, hand1: new[] { "MAW_027" });
        player = game.Player1;
        opponent = game.Player2;
        Play(game, player, "MAW_027");
        // 对手后手还有一张幸运币（法术）：手牌里没有随从牌即可。
        Check(opponent.BoardZone.IsEmpty && opponent.HandZone.All(c => c.Card.Type != CardType.MINION),
            "no minion in the enemy hand summons nothing");
    }

    // ------------------------------------------------------------------ 冰雪围困

    // 冰雪围困（AV_322）：消灭一个受伤的随从，冻结所有其他随从。
    private static void SnowedIn()
    {
        var game = NewGame(hand1: new[] { "AV_322" });
        var player = game.Player1;
        var senjin = Summon(player, "CS2_179");                     // 3/5，先打伤它
        var grunt = Summon(player, "CS2_121");                      // 2/2，满血
        var theirs = Summon(game.Player2, "CS2_200");               // 6/7，满血
        Damage(game, senjin, 2);
        Check(senjin.Health == 3 && !senjin.IsFrozen && !grunt.IsFrozen, "setup: the target is damaged, nobody frozen");
        PlayMissing(game, player, "AV_322", grunt.Id);
        Play(game, player, "AV_322", senjin.Id);
        Check(senjin.Zone.Type == Zone.GRAVEYARD, "the damaged minion was destroyed");
        Check(grunt.IsFrozen && theirs.IsFrozen, $"all other minions are frozen: own {grunt.IsFrozen}, enemy {theirs.IsFrozen}");
    }

    // ------------------------------------------------------------------ 心能提取者

    // 心能提取者（REV_332）：每当一个友方随从受到伤害，随机给手牌里的一张随从牌 +1/+1。
    private static void AnimaExtractor()
    {
        var game = NewGame(hand1: new[] { "REV_332", "CS2_171" });
        var player = game.Player1;
        var extractor = Summon(player, "REV_332");                  // 1/4
        LeagueCardsProof.SetHand(game, player, "CS2_171");          // 手里只剩野猪，随机的目标可钉
        DeckOfOnly(player);
        var croc = InHand(player, "CS2_171");                       // 手里唯一的随从牌
        Check(extractor.AttackDamage == 1 && extractor.Health == 4, "Anima Extractor is a 1/4");
        Damage(game, extractor, 1);
        Check(croc[GameTag.ATK] == 2 && croc[GameTag.HEALTH] == 2,
            $"the first hit buffed the hand minion to 2/2: {croc[GameTag.ATK]}/{croc[GameTag.HEALTH]}");
        // 受伤的是英雄：不触发。
        Damage(game, player.Hero, 1);
        Check(croc[GameTag.ATK] == 2 && croc[GameTag.HEALTH] == 2, "the hero taking damage does not buff");
        // 再两次事件：每次事件正好给一张手牌随从牌 +1/+1（落在哪张随机）；加第一次的一共三张增益。
        Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId("CS2_168")));
        var murloc = InHand(player, "CS2_168");
        Damage(game, extractor, 1);
        Damage(game, extractor, 1);
        Check(Enchantments(croc, "REV_332e") + Enchantments(murloc, "REV_332e") == 3,
            "three damage events buffed hand minions exactly three times");
    }

    // ------------------------------------------------------------------ 挑衅

    // 挑衅（SW_023）：所有能攻击的敌方随从攻击选中的友方随从。
    private static void Provoke()
    {
        var game = NewGame(hand1: new[] { "SW_023" });
        var player = game.Player1;
        var opponent = game.Player2;
        var senjin = Summon(player, "CS2_179");                     // 3/5，目标
        var awake = Summon(opponent, "CS2_200");                    // 6/7，摆成能攻击
        awake.IsExhausted = false;
        var asleep = Summon(opponent, "CS2_121");                   // 2/2，装作刚下场：疲劳中
        asleep.IsExhausted = true;
        var frozen = Summon(opponent, "CS2_118");                   // 5/1，冻结不能攻击
        frozen.IsFrozen = true;
        int heroHealth = player.Hero.Health;
        Play(game, player, "SW_023", senjin.Id);
        Check(senjin.Zone.Type == Zone.GRAVEYARD,
            "the awake 6/7 attacked the target down (3/5 took 6)");
        // 引擎的强制攻击不打掉攻击次数（IsForced 的惯例），这里只钉它真的攻击了：挨了反击、目标死了。
        Check(awake.Health == 4,
            $"the attacker survived at {awake.Health} (it took the ogre's counterattack)");
        Check(asleep.Health == 2 && frozen.Health == 1,
            "the sleeping and the frozen minion did not attack");
        Check(player.Hero.Health == heroHealth, "the hero was not hit");

        // 手里那张挑衅是可交易的：照引擎的可交易规则，牌库有牌时交易是合法决定。
        game = NewGame(hand1: new[] { "SW_023" });
        player = game.Player1;
        var provoke = InHand(player, "SW_023");
        var trade = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.TRADE_CARD
            && t.Source?.Id == provoke.Id);
        Check(trade != null, "trading Provoke shows up as a legal decision");
    }

    // ------------------------------------------------------------------ 凝冰护盾

    // 凝冰护盾（AV_109）：获得 10 点护甲；下个回合开始时失去 5 点（护甲不足就到 0）。
    private static void FrozenBuckler()
    {
        var game = NewGame(hand1: new[] { "AV_109" });
        var player = game.Player1;
        Play(game, player, "AV_109");
        Check(player.Hero.Armor == 10, $"it gains 10 Armor: {player.Hero.Armor}");
        Pass(game, player);
        Pass(game, game.Player2);
        Check(game.CurrentPlayer == player && player.Hero.Armor == 5,
            $"at the start of the next turn 5 Armor is lost: {player.Hero.Armor}");
        Pass(game, player);
        Pass(game, game.Player2);
        Check(player.Hero.Armor == 5, "the loss happens only once");

        // 护甲不足 5：掉到 0，不为负。
        game = NewGame(hand1: new[] { "AV_109" });
        player = game.Player1;
        Play(game, player, "AV_109");
        Damage(game, player.Hero, 8);                               // 吃掉 8 点护甲，剩 2
        Check(player.Hero.Armor == 2, $"8 damage eats through 8 Armor: {player.Hero.Armor} left");
        Pass(game, player);
        Pass(game, game.Player2);
        Check(player.Hero.Armor == 0, $"with 2 Armor left it drops to 0, not below: {player.Hero.Armor}");
    }

    // ------------------------------------------------------------------ 港口匪徒

    // 港口匪徒（SW_029）：战吼抽一张海盗牌。
    private static void HarborScamp()
    {
        var game = NewGame(hand1: new[] { "SW_029" });
        var player = game.Player1;
        DeckOfOnly(player, "CS2_029", "NEW1_018", "CS2_120");       // 火球、海盗（血帆袭击者 2/3）、野兽
        int health = player.Hero.Health;
        Play(game, player, "SW_029");
        var scamp = player.BoardZone.Single(m => m.Card.Id == "SW_029");
        Check(scamp.AttackDamage == 2 && scamp.Health == 2, "Harbor Scamp is a 2/2");
        Check(player.BoardZone.Any(m => m.Card.Id == "SW_029") && InHand(player, "NEW1_018") != null
            && player.DeckZone.Count == 2,
            "playing the Scamp draws the Pirate: it is in the hand, the deck keeps two cards");
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0, "no fatigue");

        // 牌库里没有海盗：不抽。
        game = NewGame(hand1: new[] { "SW_029" });
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "SW_029");           // 手里只留匪徒（开局补的抽牌挪回牌库）
        DeckOfOnly(player, "CS2_029", "CS2_120");
        health = player.Hero.Health;
        Play(game, player, "SW_029");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 2 && player.Hero.Health == health
            && player.Hero.Fatigue == 0, "no Pirate in the deck draws nothing and no fatigue");
    }

    // ------------------------------------------------------------------ 首席管理官奥丁

    // 首席管理官奥丁（TTN_811）：本局对战的剩余时间内，英雄每次获得护甲，当回合获得等量攻击力。
    private static void OdynPrimeDesignate()
    {
        var game = NewGame(hand1: new[] { "TTN_811" });
        var player = game.Player1;
        Play(game, player, "TTN_811");
        var odyn = player.BoardZone.Single(m => m.Card.Id == "TTN_811");
        Check(odyn.AttackDamage == 8 && odyn.Health == 8 && player.UsedMana == 8, "Odyn is an 8/8 for 8");
        Check(player.Hero.AttackDamage == 0, "no Armor gained yet, no Attack");
        GainArmor(game, player, 5);
        Check(player.Hero.AttackDamage == 5, $"5 Armor gained means 5 Attack this turn: {player.Hero.AttackDamage}");
        GainArmor(game, player, 3);
        Check(player.Hero.AttackDamage == 8, $"another 3 Armor stacks to 8 Attack: {player.Hero.AttackDamage}");
        // 对面得护甲：自己的英雄不加攻击。
        GainArmor(game, player, 4, opponent: true);
        Check(game.Player2.Hero.Armor == 4 && player.Hero.AttackDamage == 8,
            "the enemy hero gaining Armor adds nothing to mine");
        // 回合结束：攻击力清掉（当回合）。
        Pass(game, player);
        Check(player.Hero.AttackDamage == 0, $"the Attack expires at the end of the turn: {player.Hero.AttackDamage}");
        Pass(game, game.Player2);
        // 奥丁离场也还在：本局对战的剩余时间内。
        odyn.Destroy();
        game.DeathProcessingAndAuraUpdate();
        GainArmor(game, player, 2);
        Check(player.Hero.AttackDamage == 2,
            $"Odyn gone, Armor still turns into Attack: {player.Hero.AttackDamage}");
        // 失去护甲不算获得。
        Damage(game, player.Hero, 1);
        Check(player.Hero.Armor == 9 && player.Hero.AttackDamage == 2,
            $"losing Armor does not add Attack: {player.Hero.Armor} Armor, {player.Hero.AttackDamage} Attack");

        // 带武器（奥金斧 3 攻）：武器那份在获得和清掉时都从基础攻击里摘出去，不写进基础值。
        game = NewGame(hand1: new[] { "TTN_811", "CS2_106" });
        player = game.Player1;
        Play(game, player, "TTN_811");
        Play(game, player, "CS2_106");
        GainArmor(game, player, 5);
        Check(player.Hero.AttackDamage == 8,
            $"with the 3-attack weapon, 5 Armor turns into 5+3 = 8: {player.Hero.AttackDamage}");
        Pass(game, player);
        Check(player.Hero.AttackDamage == 0,
            $"after the turn the base attack is clean again (the weapon shows only on its owner's turn): {player.Hero.AttackDamage}");
        Pass(game, game.Player2);
        GainArmor(game, player, 2);
        Check(player.Hero.AttackDamage == 5,
            $"next turn 2 Armor gives 2+3 with no drift from last turn: {player.Hero.AttackDamage}");
    }

    // ------------------------------------------------------------------ 后台保镖

    // 后台保镖（JAM_014）：嘲讽；战吼把一个友方随从变形成本随从的复制（4/5 嘲讽）。
    private static void BackstageBouncer()
    {
        var game = NewGame(hand1: new[] { "JAM_014" });
        var player = game.Player1;
        var senjin = Summon(player, "CS2_179");                     // 3/5，将被变形
        int position = senjin.ZonePosition;
        Play(game, player, "JAM_014", senjin.Id);
        var bouncers = player.BoardZone.Where(m => m.Card.Id == "JAM_014").ToArray();
        Check(bouncers.Length == 2, "the board now holds the played Bouncer and the copy");
        var copy = player.BoardZone.Single(m => m.ZonePosition == position);
        Check(copy.AttackDamage == 4 && copy.Health == 5 && copy.HasTaunt,
            $"the copy is a fresh 4/5 Taunt Bouncer: {copy.AttackDamage}/{copy.Health}, taunt {copy.HasTaunt}");
        Check(player.BoardZone.All(m => m.HasTaunt), "both are Taunt minions");

        // 场上没有友方随从：打不出去。
        game = NewGame(hand1: new[] { "JAM_014" });
        player = game.Player1;
        player.BaseMana = 10; player.UsedMana = 0;
        var bouncer = InHand(player, "JAM_014");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == bouncer.Id),
            "with no friendly minion on the board the Battlecry cannot be played");
    }

    // ------------------------------------------------------------------ 即兴演奏

    // 即兴演奏（JAM_013）：友方随从 +3/+3，对所有其他随从造成 1 点（吃法强）伤害，过载（1）。
    private static void JamSession()
    {
        var game = NewGame(hand1: new[] { "JAM_013" });
        var player = game.Player1;
        var kobold = Summon(player, "CS2_142");                     // 2/2，法强 +1
        var grunt = Summon(player, "CS2_121");                      // 2/2，目标
        var theirs = Summon(game.Player2, "CS2_179");               // 3/5
        int theirHealth = game.Player2.Hero.Health;
        Play(game, player, "JAM_013", grunt.Id);
        Check(grunt.AttackDamage == 5 && grunt.Health == 5,
            $"the target is a buffed 5/5: {grunt.AttackDamage}/{grunt.Health}");
        // 法强 +1：其他随从吃 2 点，地卜师自己 2/2 直接死。
        Check(kobold.Zone.Type == Zone.GRAVEYARD, "the 2/2 Kobold (Spell Damage +1) dies to the 2 damage");
        Check(theirs.Health == 3, $"the enemy 3/5 takes 2 and is at {theirs.Health}");
        Check(game.Player2.Hero.Health == theirHealth, "heroes take no damage");
        Check(player.OverloadOwed == 1, $"Overload (1) is owed: {player.OverloadOwed}");
        Pass(game, player);
        Pass(game, game.Player2);
        // 引擎在回合开始时把欠的过载转成本回合锁住的水晶。
        Check(player.OverloadOwed == 0 && player.OverloadLocked == 1,
            $"the next turn starts with the crystal locked: owed {player.OverloadOwed}, locked {player.OverloadLocked}");
    }

    // ------------------------------------------------------------------ 洛卡拉

    // 洛卡拉（BAR_847）：突袭；友方随从攻击并存活下来后，攻击者获得 +1/+1。
    private static void Rokara()
    {
        var game = NewGame(hand1: new[] { "BAR_847" });
        var player = game.Player1;
        var rokara = Summon(player, "BAR_847");                     // 2/3 突袭
        Check(rokara.AttackDamage == 2 && rokara.Health == 3, "Rokara is a 2/3");
        var grunt = Summon(game.Player2, "CS2_121");                // 2/2
        // 洛卡拉自己也是友方随从：她攻击并存活，自己长 +1/+1。
        Attack(game, rokara, grunt);
        Check(grunt.Zone.Type == Zone.GRAVEYARD, "the 2/2 dies to the attack");
        Check(rokara.AttackDamage == 3 && rokara.Health == 2,
            $"she survived and grew to 3/2 (2 damage taken): {rokara.AttackDamage}/{rokara.Health}");
        Check(Enchantments(rokara, "BAR_847e") == 1, "the growth sits on her as BAR_847e");

        // 友方随从攻击但死了：不长。
        var croc = Summon(player, "CS2_120");                       // 2/3，摆成能攻击
        croc.IsExhausted = false;
        var ogre = Summon(game.Player2, "CS2_200");                 // 6/7
        Attack(game, croc, ogre);
        Check(croc.Zone.Type == Zone.GRAVEYARD, "the 2/3 dies into the 6/7");
        Check(rokara.AttackDamage == 3 && rokara.Health == 2 && Enchantments(rokara, "BAR_847e") == 1,
            "a friendly minion that died attacking grows nothing");

        // 对面的随从攻击（打在友方随从身上）：攻击者不是友方，不长。
        // 对方不是当前玩家，走不了 Options，直接用和引擎强制攻击同一个块。
        var theirGrunt = Summon(game.Player2, "CS2_121");           // 2/2，摆成能攻击
        theirGrunt.IsExhausted = false;
        var mySenjin = Summon(player, "CS2_179");                   // 3/5，接这一下
        int enchantTotal = player.BoardZone.Concat(game.Player2.BoardZone)
            .Sum(m => Enchantments(m, "BAR_847e"));
        new AttackTask(EntityType.SOURCE, EntityType.TARGET)
            .Process(game, theirGrunt.Controller, theirGrunt, mySenjin, null);
        game.DeathProcessingAndAuraUpdate();
        Check(mySenjin.Health == 3 && theirGrunt.Zone.Type == Zone.GRAVEYARD,
            $"the enemy 2/2 died attacking: my Sen'jin at {mySenjin.Health}");
        Check(player.BoardZone.Concat(game.Player2.BoardZone)
                .Sum(m => Enchantments(m, "BAR_847e")) == enchantTotal,
            "an enemy attack grows nothing");
    }

    // ------------------------------------------------------------------ 黑石摇滚

    // 黑石摇滚（ETC_417）：牌库里所有随从牌获得等同于其费用的攻击力和生命值。
    private static void BlackrockNRoll()
    {
        var game = NewGame(hand1: new[] { "ETC_417" });
        var player = game.Player1;
        DeckOfOnly(player, "CS2_120", "CS2_179", "CS2_029");        // 2 费 2/3、4 费 3/5、火球
        Play(game, player, "ETC_417");
        var croc = player.DeckZone.First(p => p.Card.Id == "CS2_120");
        var senjin = player.DeckZone.First(p => p.Card.Id == "CS2_179");
        Check(croc[GameTag.ATK] == 4 && croc[GameTag.HEALTH] == 5,
            $"the 2-Cost minion is a buffed 4/5: {croc[GameTag.ATK]}/{croc[GameTag.HEALTH]}");
        Check(senjin[GameTag.ATK] == 7 && senjin[GameTag.HEALTH] == 9,
            $"the 4-Cost minion is a buffed 7/9: {senjin[GameTag.ATK]}/{senjin[GameTag.HEALTH]}");
        Check(Enchantments(croc, "ETC_417e") == 1 && Enchantments(senjin, "ETC_417e") == 1,
            "each deck minion carries its Blackrock enchantment");
        // 抽上来打出去，增益跟着走。
        var drawn = Generic.Draw(player);
        Check(drawn.Card.Id == "CS2_120" && drawn[GameTag.ATK] == 4, "the drawn minion keeps its buff in hand");
        player.BaseMana = 10; player.UsedMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == drawn.Id);
        Check(task != null && game.Process(task), "the buffed minion can be played");
        var board = player.BoardZone.Single(m => m.Card.Id == "CS2_120");
        Check(board.AttackDamage == 4 && board.Health == 5, $"it enters play as a 4/5: {board.AttackDamage}/{board.Health}");

        // 牌库里没有随从：什么都不发生。
        game = NewGame(hand1: new[] { "ETC_417" });
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "ETC_417");
        DeckOfOnly(player, "CS2_029");
        Play(game, player, "ETC_417");
        Check(player.DeckZone.Count == 1 && player.HandZone.IsEmpty, "no minions in the deck leaves everything as it is");
    }

    // ------------------------------------------------------------------ 冒烟局

    // 冒烟局：双方同一副 30 张的牌表，贪心对贪心，固定种子，先手轮流，每一步之后查不变量；
    // 每局都要打完、有一边赢（或者平局），这一批每张牌至少被打出一次。
    // 牌表：这一批 14 张各 1 张，加两把武器（血帆桨手、海盗藏品要武器）、两张海盗（港口匪徒要抽海盗），
    // 再加野兽、鱼人、元素、嘲讽随从和两个大家伙当填充。
    private static void Smoke()
    {
        var list = new List<string>(Batch) {
            "CS2_106", "CS2_106", "NEW1_018", "NEW1_018",
            "CS2_120", "CS2_120", "CS2_121", "CS2_121", "CS2_168", "CS2_168",
            "CS2_118", "CS2_118", "CS2_171", "CS2_179", "CS2_179", "CS2_200"
        };
        Check(list.Count == 30, $"the smoke deck lists 30 cards: {list.Count}");
        Check(list.Distinct().Count() == 23, $"it has duplicates as real decks do: {list.Distinct().Count()} distinct");

        var deckList = new Deck {
            HeroDbfId = Cards.FromId("HERO_01").AssetId, Format = FormatType.FT_WILD,
            CardDbfIds = list.GroupBy(id => id).ToDictionary(group => Cards.FromId(group.Key).AssetId, group => group.Count())
        };
        var deck = DeckList.FromCode(DeckSerializer.Serialize(deckList, false), "warrior-2-smoke", "warrior-2-smoke");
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
            Check(result.Finished, $"warrior-2 smoke, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                $"warrior-2 smoke, seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        var never = Batch.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in {games} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  warrior-2 smoke, {games} greedy games in {clock.Elapsed.TotalSeconds:F1} s:"
            + $" player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}");
        Console.WriteLine("  every card of the batch was played: "
            + string.Join(", ", Batch.Select(id => $"{id} {played.GetValueOrDefault(id)}")));
    }
}
