using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// 刀锋女王凯瑞甘（SC_004，引擎文件 Sets/League/SC_004.cs）：7 费 30 血 5 甲的多职业传说英雄牌（异虫），
// 「战吼：召唤两个2/5的巢群虫后。对所有敌人造成3点伤害。」衍生牌：巢群虫后 SC_003、幼虫 SC_003t、变形幼虫 SC_003te、
// 英雄技能毁灭跳击 SC_004hp，都在同一个卡文件里。
// 一张牌一组断言：卡表数值、打出后的英雄（职业不变、巢群虫后先召唤后伤害、爆炸绵羊那一条）、毁灭跳击的分配伤害（0/1/2 只
// 异虫、非异虫不加）、巢群虫后的回合结束（对手的回合不给、满手不进）、幼虫的手里变身（对手回合不变、接着变、打出去）、
// 雷纳索尔王子 40 血的一局里打出来还是 40 血基线、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class KerriganQueenOfBladesProof
{
    private const string Id = "SC_004", Queen = "SC_003", Larva = "SC_003t", Shifting = "SC_003te", Ravage = "SC_004hp";
    private const string Zergling = "SC_010";   // 1 费 1/1 异虫，今天幼虫变身池里唯一的一张
    private const string Sheep = "GVG_076";     // 爆炸绵羊：2 费 1/1 机械，亡语「对所有随从造成 2 点伤害」

    [GroupProof("card-SC_004")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Queen, Larva, Shifting, Ravage);
        Numbers();
        PlayedAsHero();
        CheckGrantedLedger();
        SummonsHiveQueensBeforeTheDamage();
        RavageSplitsAmongAllEnemies();
        HiveQueenGivesLarvae();
        LarvaTransformsInHand();
        XLStillStartsAtForty();
        Smoke();
    }

    private static void CheckGrantedLedger()
    {
        var game = ProofScaffold.NewGame(CardClass.MAGE);
        var owner = game.Player1;
        MechanicProof.SetHand(owner, Id, "EDR_813");
        MechanicProof.Mana(owner, 10);
        MechanicProof.Play(owner, MechanicProof.InHand(owner, Id));
        var victim = owner.BoardZone[0];
        bool Damage(PlayCardTask t) => t.Source.Card.Id == "EDR_813" && t.ActionTarget == victim;
        CorpseRules.Gain(owner, 1);
        Check(!owner.Options().OfType<PlayCardTask>().Any(Damage), "one corpse cannot fund the damage branch");
        CorpseRules.Gain(owner, 1);
        var cast = owner.Options().OfType<PlayCardTask>().FirstOrDefault(Damage);
        Check(cast != null, "a hero-granted ledger funds the targeted branch without a global switch");
        int health = victim.Health;
        game.Process(cast);
        Check(victim.Health == health - 4 && CorpseRules.Available(owner) == 0,
            "the chosen branch spends two corpses and deals four damage");
    }

    private static void Numbers()
    {
        var kerrigan = Cards.FromId(Id);
        Check(kerrigan.Type == CardType.HERO && kerrigan.Cost == 7 && kerrigan[GameTag.HEALTH] == 30 && kerrigan[GameTag.ARMOR] == 5
            && kerrigan.Rarity == Rarity.LEGENDARY && kerrigan.Class == CardClass.INVALID && kerrigan[GameTag.MULTIPLE_CLASSES] == 8453
            && kerrigan[GameTag.BATTLECRY] == 1,
            $"Kerrigan is a 7 mana multi-class legend hero card with 30 Health and 5 Armor: {kerrigan.Cost} mana, {kerrigan[GameTag.HEALTH]} Health, {kerrigan[GameTag.ARMOR]} Armor, group {kerrigan[GameTag.MULTIPLE_CLASSES]}");
        Check(Cards.GetHeroPower(kerrigan[GameTag.HERO_POWER]).Id == Ravage, "her Hero Power tag names Ravage");
        Check(FamilyRules.Is(kerrigan, CardFamily.Zerg), "Kerrigan is Zerg");
        string text = System.Text.RegularExpressions.Regex.Replace(kerrigan.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(text.Contains("Battlecry: Summon two 2/5 Hive Queens.") && text.Contains("Deal 3 damage to all enemies."),
            $"her text: {text}");

        var queen = Cards.FromId(Queen);
        Check(queen.Type == CardType.MINION && queen.Cost == 3 && queen[GameTag.ATK] == 2 && queen[GameTag.HEALTH] == 5
            && queen.Rarity == Rarity.COMMON && queen[GameTag.COLLECTIBLE] == 1 && queen[GameTag.MULTIPLE_CLASSES] == 8453
            && FamilyRules.Is(queen, CardFamily.Zerg),
            $"the Hive Queen is a 3 mana 2/5 collectible multi-class common Zerg: {queen.Cost} mana, {queen[GameTag.ATK]}/{queen[GameTag.HEALTH]}");
        string queenText = System.Text.RegularExpressions.Regex.Replace(queen.Text.Replace("[x]", ""), @"\s+", " ");
        Check(queenText.Contains("At the end of your turn, get a Larva") && queenText.Contains("random Zerg minions."),
            $"her text: {queenText}");

        var larva = Cards.FromId(Larva);
        Check(larva.Type == CardType.MINION && larva.Cost == 1 && larva[GameTag.ATK] == 1 && larva[GameTag.HEALTH] == 1
            && larva[GameTag.COLLECTIBLE] == 0 && FamilyRules.Is(larva, CardFamily.Zerg),
            $"the Larva is a 1 mana 1/1 uncollectible Zerg minion: {larva.Cost} mana, {larva[GameTag.ATK]}/{larva[GameTag.HEALTH]}, collectible {larva[GameTag.COLLECTIBLE]}");
        string larvaText = System.Text.RegularExpressions.Regex.Replace(larva.Text.Replace("[x]", ""), @"\s+", " ");
        Check(larvaText.Contains("Each turn this is in your hand") && larvaText.Contains("random Zerg minion."),
            $"its text: {larvaText}");

        var shifting = Cards.FromId(Shifting);
        Check(shifting.Type == CardType.ENCHANTMENT && shifting.Text.Contains("Transforming into random Zerg minions."),
            $"Transforming Larva is the enchantment: {shifting.Type}, {shifting.Text}");

        var ravage = Cards.FromId(Ravage);
        Check(ravage.Type == CardType.HERO_POWER && ravage.Cost == 2 && ravage[GameTag.MULTIPLE_CLASSES] == 8453,
            $"Ravage is a 2 mana multi-class Hero Power: {ravage.Type}, {ravage.Cost} mana");
        string ravageText = System.Text.RegularExpressions.Regex.Replace(ravage.Text.Replace("[x]", ""), @"\s+", " ");
        Check(ravageText.Contains("Deal $3 damage randomly split among all enemies.") && ravageText.Contains("Improved by Zerg minions you control!"),
            $"its text: {ravageText}");
    }

    // 打出凯瑞甘：英雄换成她、30 血 5 甲、技能换成毁灭跳击、职业不变；召唤两只 2/5 巢群虫后，敌方英雄吃了战吼的 3 点。
    private static void PlayedAsHero()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var heroClass = player.HeroClass;
        MechanicProof.SetHand(player, Id, MechanicProof.Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Card.Id == Id && player.Hero.Health == 30 && player.Hero.Damage == 0 && player.Hero.Armor == 5,
            $"Kerrigan is the hero: {player.Hero.Health} Health, {player.Hero.Armor} Armor");
        Check(player.HeroClass == heroClass, "playing the multi-class hero card keeps the player's class");
        Check(player.Hero.HeroPower.Card.Id == Ravage && player.RemainingMana == 3,
            $"Ravage is her Hero Power and the play cost 7 Mana: {player.RemainingMana} left");
        var queens = player.BoardZone.ToList();
        Check(queens.Count == 2 && queens.All(m => m.Card.Id == Queen && m.AttackDamage == 2 && m.Health == 5),
            $"two 2/5 Hive Queens were summoned: {string.Join(", ", queens.Select(m => $"{m.Card.Id} {m.AttackDamage}/{m.Health}"))}");
        Check(game.Player2.Hero.Damage == 3, "the enemy hero took the battlecry's 3 damage: " + game.Player2.Hero.Damage);
        Check(player.HandZone.Single().Card.Id == MechanicProof.Raptor, "the rest of the hand stays");
    }

    // 战吼的先后（负责人 2026-12-10 一局的顺序）：先召唤巢群虫后，再对全部敌人各造成 3 点。敌方场上一只 1 血的爆炸绵羊
    // 被打死，它的亡语（对所有随从 2 点）把刚进场的两只巢群虫后打成 2/3——正常的结算顺序。
    // 先后的证据：第一只巢群虫后进场的时刻，绵羊还站着满血（战吼的 3 点还没落到它身上）。
    private static void SummonsHiveQueensBeforeTheDamage()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var sheep = LeagueCardsProof.Summon(enemy, Sheep);
        int sheepHealthAtSummon = -1;
        var watcher = Entity.FromCard(enemy, Cards.FromId(MechanicProof.Wisp));
        var listener = new Trigger(TriggerType.AFTER_SUMMON) { TriggerSource = TriggerSource.ENEMY,
            SingleTask = new CustomTask((g, c, s, t, k) => sheepHealthAtSummon = sheep.Health) }.Activate(watcher);

        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        listener?.Remove();
        game.DeathProcessingAndAuraUpdate();
        Check(sheepHealthAtSummon == 1,
            $"the Hive Queens arrived before the battlecry damage: the Sheep still stood at {sheepHealthAtSummon} Health when the first one entered");
        Check(sheep.Zone == enemy.GraveyardZone, "the 1 Health Exploding Sheep died to the battlecry's 3 damage");
        var queens = player.BoardZone.Where(m => m.Card.Id == Queen).ToList();
        Check(queens.Count == 2 && queens.All(m => m.AttackDamage == 2 && m.Health == 3),
            $"the Sheep's Deathrattle left the fresh Queens at 2/3: {string.Join(", ", queens.Select(m => $"{m.AttackDamage}/{m.Health}"))}");
        Check(game.Player2.Hero.Damage == 3, "the enemy hero took 3: " + game.Player2.Hero.Damage);
    }

    // 毁灭跳击：总伤害 = 3 + 你控制的异虫随从数，随机分到所有敌人身上（随机分法不断言，打不死的靶子不结算死亡）；
    // 非异虫的随从不加。负责人那一局里的四次数值 5、3、3、4，对应的异虫数是 2、0、0、1。技能一回合一次，四次用
    // 之间各过一轮。
    private static void RavageSplitsAmongAllEnemies()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.HeroPower(player, Ravage);
        var ogre1 = LeagueCardsProof.Summon(enemy, MechanicProof.Ogre);
        var ogre2 = LeagueCardsProof.Summon(enemy, MechanicProof.Ogre);
        int Total() => enemy.Hero.Damage + ogre1.Damage + ogre2.Damage;

        int before = Total();
        Use(game, player);
        Check(Total() - before == 3, $"with no Zerg minions the Ravage dealt 3 damage in all: {Total() - before}");

        var raptor = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        before = Total();
        NewTurn(game, player);
        Use(game, player);
        Check(Total() - before == 3, $"a non-Zerg minion does not improve it: {Total() - before} with a Raptor up");
        raptor.Destroy();
        game.DeathProcessingAndAuraUpdate();

        LeagueCardsProof.Summon(player, Zergling);
        var zerg2 = LeagueCardsProof.Summon(player, Zergling);
        before = Total();
        NewTurn(game, player);
        Use(game, player);
        Check(Total() - before == 5, $"two Zerg minions made it 5 damage in all: {Total() - before}");

        zerg2.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.CountInteractable(m => FamilyRules.Is(m, CardFamily.Zerg)) == 1, "one Zerg minion is left");
        before = Total();
        NewTurn(game, player);
        Use(game, player);
        Check(Total() - before == 4, $"one Zerg minion made it 4 damage in all: {Total() - before}");

        // 文本的 $3 是英雄技能伤害：法术伤害 +1 不加；野火的「英雄技能伤害 +1」多一跳，每一跳 1 点（不是每跳 2 点）。
        LeagueCardsProof.Summon(player, "CS2_142");
        Check(player.CurrentSpellPower == 1, "a Kobold Geomancer gives Spell Damage +1: " + player.CurrentSpellPower);
        before = Total();
        NewTurn(game, player);
        Use(game, player);
        Check(Total() - before == 4, $"Spell Damage does not change the Ravage: {Total() - before} with one Zerg minion and a Kobold");
        ogre1.Destroy();
        ogre2.Destroy();
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, "BAR_546");
        MechanicProof.Play(player, MechanicProof.InHand(player, "BAR_546"));
        Check(player.Hero.HeroPowerDamage == 1, "Wildfire gives the Hero Power +1 damage: " + player.Hero.HeroPowerDamage);
        int heroBefore = enemy.Hero.Damage;
        NewTurn(game, player);
        Use(game, player);
        Check(enemy.Hero.Damage - heroBefore == 5,
            $"with Wildfire the Ravage deals 3 + 1 Zerg + 1 = 5 to the lone enemy hero, one point a hit: {enemy.Hero.Damage - heroBefore}");
        Check(player.Hero.Damage == 0, "the Ravage hits the enemy side only: own hero untouched");
    }

    private static void NewTurn(Game game, Controller player)
    {
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(player.Opponent);
        Check(game.CurrentPlayer == player, "it is the player's turn again");
    }

    // 用一次毁灭跳击（技能位上的那张，每回合一次、2 费），然后结算一次再读数。
    private static void Use(Game game, Controller player)
    {
        MechanicProof.Mana(player, 2);
        var use = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER
            && ReferenceEquals(t.Source ?? player.Hero.HeroPower, player.Hero.HeroPower));
        Check(use != null, "Ravage is offered");
        Check(game.Process(use), "using Ravage is accepted");
        Check(player.RemainingMana == 0, "the use cost 2 Mana: " + player.RemainingMana + " left");
        game.DeathProcessingAndAuraUpdate();
    }

    // 巢群虫后：拥有者回合结束时每只各给一只幼虫，对手的回合结束不给；满手时幼虫在路上烧掉（另开一局）。
    private static void HiveQueenGivesLarvae()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player);
        LeagueCardsProof.Summon(player, Queen);
        LeagueCardsProof.Summon(player, Queen);
        MechanicProof.EndTurn(player);
        Check(MechanicProof.Hand(player).Count(id => id == Larva) == 2,
            $"each Hive Queen gave a Larva at the end of the owner's turn: [{string.Join(", ", MechanicProof.Hand(player))}]");
        Check(player.BoardZone.Count == 2 && player.BoardZone.All(m => m.Card.Id == Queen), "the queens are still in play");

        // 对手的回合结束不发这只触发：等它结束、回到拥有者回合时，手里只有变身掉的那两张（变身本身在下面那节钉），
        // 多一只幼虫都算对手的回合结束发过了。
        MechanicProof.EndTurn(game.Player2);
        var queue = player.HandZone.Where(c => c.Card.Id != MechanicProof.Wisp).ToList();
        Check(queue.Count == 2 && queue.All(c => c.Card.Id != Larva),
            "the opponent's turn end gave no Larva; the two transformed at the owner's next turn start");
        MechanicProof.EndTurn(player);
        Check(player.HandZone.Count(c => c.Card.Id == Larva) == 2,
            $"the owner's turn end gave two more Larvae: [{string.Join(", ", MechanicProof.Hand(player))}]");

        // 满手：幼虫在路上烧掉（另开一局，在拥有者自己的回合里把手填满）。
        var full = MechanicProof.NewGame();
        var owner = full.Player1;
        MechanicProof.SetHand(owner);
        LeagueCardsProof.Summon(owner, Queen);
        while (owner.HandZone.Count < 10) Generic.AddHandPhase(owner, Entity.FromCard(owner, Cards.FromId(MechanicProof.Wisp)));
        MechanicProof.EndTurn(owner);
        Check(owner.HandZone.Count == 10 && !MechanicProof.Hand(owner).Contains(Larva),
            "a full hand takes no Larva: " + owner.HandZone.Count);
    }

    // 幼虫：对手的回合里还是幼虫；拥有者回合开始变身成池子里的异虫随从（今天只有跳虫一张，印出来）；身上带着变身
    // 附魔，下个回合开始再变；打出去的是变身的异虫随从，附魔随打出摘掉。巢群虫后不在池子里。
    private static void LarvaTransformsInHand()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var pool = Cards.RandomPool(game, PoolDestination.Hand, null).All
            .Where(p => p.Type == CardType.MINION && FamilyRules.Is(p, CardFamily.Zerg) && p.Id != Queen).ToArray();
        Console.WriteLine($"  the Larva's pool today: {pool.Length} cards: {string.Join(", ", pool.Select(p => p.Id))}");
        Console.WriteLine($"  the Larva's pool today: {pool.Length} cards: {string.Join(", ", pool.Select(p => p.Id))} (the Zergling {Zergling} is one)");
        // 不断言池子今天有几张：多一张有行为的异虫随从，这个数就变。只断言池子里都是异虫随从、没有巢群虫后。
        Check(pool.Length > 0 && pool.All(InPool), $"the pool holds Zerg minions only, without the Hive Queen: {pool.Length} cards");

        MechanicProof.SetHand(player, Larva);
        MechanicProof.EndTurn(player);
        Check(MechanicProof.Hand(player).Single() == Larva, "the Larva stays a Larva during the opponent's turn");
        MechanicProof.EndTurn(game.Player2);
        var shifted = HandMinion(player);
        Check(InPool(shifted.Card), $"the Larva transformed at the start of the owner's turn into a pool member: {shifted.Card.Id}");
        Check(shifted.AppliedEnchantments != null && shifted.AppliedEnchantments.Any(e => e.Card.Id == Shifting),
            "the shifting enchantment rides on the transformed card");

        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        var again = HandMinion(player);
        Check(again.Id == shifted.Id && InPool(again.Card) && again.AppliedEnchantments.Count(e => e.Card.Id == Shifting) == 1,
            $"it transforms again at the next start of the owner's turn, with one fresh enchantment: {again.Card.Id}");

        // 法力给足（池子里今天有 2 费的脊针爬虫 SC_023）：断言的是「变身出的异虫打得出」，不是花多少钱。
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, again);
        // 按实体号认打出去的那只（池子里的牌有的自带进场效果，比如跳虫的战吼）。
        var played = player.BoardZone.Single(m => m.Id == again.Id);
        Check(played.Zone == player.BoardZone && InPool(played.Card),
            $"the transformed Zerg minion was played into the board: {played.Card.Id}");
        Check(played.AppliedEnchantments == null || !played.AppliedEnchantments.Any(e => e.Card.Id == Shifting),
            "the transformation ability is gone once played");
    }

    // 变身池的成员：有行为的异虫随从，不是巢群虫后。
    private static bool InPool(Card card) =>
        FamilyRules.Is(card, CardFamily.Zerg) && card.Type == CardType.MINION && card.Id != Queen;

    // 手里那张不是开局抽来充电小精灵的牌。
    private static IPlayable HandMinion(Controller player) =>
        player.HandZone.Single(c => c.Card.Id != MechanicProof.Wisp);

    // 雷纳索尔王子 40 血的一局（负责人那一局是对面 40 张的 XL）：打出凯瑞甘，新英雄仍是 40 血基线加 5 甲——引擎的
    // PlayHeroCore 沿用原英雄的生命上限，这里把它钉住。
    private static void XLStillStartsAtForty()
    {
        var game = SideboardProof.NewGame(DeckOf(DeckbuildingRules.Renathal, 40), Wisps(30));
        var player = game.Player1;
        Check(player.Hero.BaseHealth == 40 && player.Hero.Health == 40,
            "the Renathal deck starts at 40 Health: " + player.Hero.Health);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Card.Id == Id && player.Hero.BaseHealth == 40 && player.Hero.Health == 40 && player.Hero.Armor == 5,
            $"Kerrigan keeps the 40 Health baseline and gains her 5 Armor: {player.Hero.Health} Health, {player.Hero.Armor} Armor");
        Check(player.Hero.HeroPower.Card.Id == Ravage, "Ravage is her Hero Power here too");
    }

    private static List<Card> DeckOf(string card, int count) =>
        new List<Card> { Cards.FromId(card) }.Concat(Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), count - 1)).ToList();
    private static List<Card> Wisps(int count) => Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), count).ToList();

    private static void Smoke()
    {
        int ravage = 0;
        var run = MechanicProof.Smoke("kerrigan", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), (game, task, r) => {
            if (task.PlayerTaskType == PlayerTaskType.HERO_POWER
                && (task.Source ?? task.Controller.Hero.HeroPower)?.Card.Id == Ravage) ravage++;
        });
        Check(run.Played.GetValueOrDefault(Id) > 0, "Kerrigan was played in the smoke games");
        Console.WriteLine($"  Kerrigan was played {run.Played.GetValueOrDefault(Id)} times and Ravage was used {ravage} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
