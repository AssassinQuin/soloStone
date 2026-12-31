using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 孤胆游侠雷诺（WW_0700，引擎文件 Sets/League/WW_0700.cs）：8 费 30 血 5 甲的中立传说英雄牌。「每回合切换」的英雄技能的规则场景
// 在 SwappingHeroPowerProof，这里一张牌一组断言：英雄牌、手枪、七种子弹、神圣枪弹的附魔。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RenoLoneRangerProof
{
    private const string Id = "WW_0700", Handcannon = "WW_0700p", Arcane = "WW_0700p1", Frost = "WW_0700p2", Fire = "WW_0700p3",
        Holy = "WW_0700p4", HolyBuff = "WW_0700p4e1", Nature = "WW_0700p5", Shadow = "WW_0700p6", Fel = "WW_0700p7";
    private static readonly string[] Bullets = { Arcane, Frost, Fire, Holy, Nature, Shadow, Fel };

    [GroupProof("card-WW_0700")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Handcannon, HolyBuff);
        MechanicProof.Registered(Bullets);
        Numbers();
        PlayedWithDuplicates();
        PlayedWithoutDuplicates();
        DormantMinionKeepsItsCounter();
        ArcaneBullet();
        FrostBullet();
        FireBullet();
        HolyBullet();
        NatureBullet();
        ShadowBullet();
        FelBullet();
        RefreshedInTheSameTurn();
        HandcannonLeftInPlace();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.HERO && card.Cost == 8 && card[GameTag.HEALTH] == 30 && card[GameTag.ARMOR] == 5
            && card[GameTag.BATTLECRY] == 1 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY,
            "Reno, Lone Ranger is an 8 mana 30 Health 5 Armor neutral legend with a Battlecry");
        Check(Cards.GetHeroPower(card[GameTag.HERO_POWER]).Id == Handcannon, "his Hero Power tag names Reno's Handcannon");
        Check(Cards.FromId(Handcannon).Type == CardType.HERO_POWER && Cards.FromId(Handcannon).Cost == 2, "Reno's Handcannon is a 2 mana Hero Power");
        foreach (string bullet in Bullets)
            Check(Cards.FromId(bullet).Type == CardType.HERO_POWER && Cards.FromId(bullet).Cost == 2, bullet + " is a 2 mana Hero Power");
        Check(Cards.FromId(HolyBuff).Type == CardType.ENCHANTMENT, "Holy Bullet Buff is an enchantment");
    }

    // 牌表里有重复的牌（雷诺加二十九张小精灵）：战吼不生效；英雄牌本身照常换英雄、加护甲、上子弹。
    private static void PlayedWithDuplicates()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Id), MechanicProof.Deck());
        var player = game.Player1;
        var raptor = LeagueCardsProof.Summon(game.Player2, MechanicProof.Raptor);
        var classBefore = player.HeroClass;
        MechanicProof.Damage(game, player.Hero, 4);
        MechanicProof.Armor(player, 2);
        Play(player);
        string bullet = player.Hero.HeroPower.Card.Id;
        Check(player.Hero.Card.Id == Id && player.RemainingMana == 0, "played for his 8 mana, he is the hero now");
        Check(player.HeroClass == classBefore, "a neutral hero card leaves the player's class alone");
        Check(player.Hero.BaseHealth == 30 && player.Hero.Damage == 4 && player.Hero[GameTag.ARMOR] == 7,
            $"the new hero keeps the damage taken and adds his 5 Armor to what was there: health {player.Hero.BaseHealth}, damage {player.Hero.Damage}, armor {player.Hero[GameTag.ARMOR]}");
        Check(Bullets.Contains(bullet), $"this turn's bullet is loaded at once, got {bullet}");
        Check(game.Player2.BoardZone.Count == 1 && raptor.Zone.Type == Zone.PLAY,
            "with duplicates in the starting deck the Battlecry removes nothing");
        MechanicProof.EndTurn(player);
        Check(player.Hero.HeroPower.Card.Id != bullet && Bullets.Contains(player.Hero.HeroPower.Card.Id),
            "at the end of the turn the bullet is swapped for another one");
    }

    // 牌表开局时没有重复的牌：敌方随从全部移出对局（不在墓地，不算死亡），自己的随从不动。
    private static void PlayedWithoutDuplicates()
    {
        var game = MechanicProof.NewGame(NoDuplicates(), MechanicProof.Deck());
        var player = game.Player1;
        Check(player.DeckCards.Count == 30 && player.DeckCards.Select(c => c.Identity).Distinct().Count() == 30,
            "the starting deck holds thirty different cards");
        var raptor = LeagueCardsProof.Summon(game.Player2, MechanicProof.Raptor);
        var ogre = LeagueCardsProof.Summon(game.Player2, MechanicProof.Ogre);
        var mine = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        Play(player);
        Check(game.Player2.BoardZone.Count == 0 && player.BoardZone.Count == 1 && mine.Zone.Type == Zone.PLAY,
            $"every enemy minion left the game and the friendly one stays: enemy board {game.Player2.BoardZone.Count}, own board {player.BoardZone.Count}");
        Check(raptor[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME && ogre[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME
            && game.Player2.GraveyardZone.Count == 0, "they are removed from the game, not destroyed");
    }

    private static void DormantMinionKeepsItsCounter()
    {
        var game = MechanicProof.NewGame(NoDuplicates(), MechanicProof.Deck());
        var foe = game.Player2;
        MechanicProof.Damage(game, LeagueCardsProof.Summon(foe, "SW_323"), 99);
        var sleeper = foe.BoardZone.Single();
        void KillWisp() => MechanicProof.Damage(game, LeagueCardsProof.Summon(foe, MechanicProof.Wisp), 99);
        for (int i = 0; i < 4; i++) KillWisp();
        Check(sleeper.IsDormant, "four friendly deaths leave the Rat King dormant");
        var awake = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        Play(game.Player1);
        Check(awake[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME && foe.BoardZone.Single() == sleeper
            && sleeper.IsDormant, "Reno removes the awake minion without counting it as a death");
        KillWisp();
        Check(!sleeper.IsDormant && !sleeper.Untouchable, "the fifth death after Reno wakes the same Rat King");
    }

    private static void ArcaneBullet()
    {
        var (player, foe) = Shoot(Arcane);
        Check(foe.Hero.Damage == 2, "Arcane Bullet deals 2 to the target");
        Check(player.RemainingMana == 10, $"Arcane Bullet refreshes the 2 Mana Crystals it spent: {player.RemainingMana} left");
    }

    private static void FrostBullet()
    {
        var (player, foe) = Shoot(Frost);
        Check(foe.Hero.Damage == 2, "Frost Bullet deals 2 to the target");
        Check(player.Hero[GameTag.ARMOR] == 4, $"Frost Bullet gives 4 Armor: {player.Hero[GameTag.ARMOR]}");
    }

    private static void FireBullet()
    {
        Minion raptor = null, taunt = null;
        var (player, foe) = Shoot(Fire, (p, f) => {
            raptor = LeagueCardsProof.Summon(f, MechanicProof.Raptor);
            taunt = LeagueCardsProof.Summon(f, MechanicProof.Taunt);
        }, () => taunt);
        // 目标自己也是敌方随从：2 点之后那 1 点也落到它身上，3/5 变 3/2。
        Check(taunt.AttackDamage == 3 && taunt.Health == 2, $"Fire Bullet deals 2 to the target, then 1 to it with the others: a 3/5 is at {taunt.AttackDamage}/{taunt.Health}");
        Check(raptor.Health == 1 && raptor.Zone.Type == Zone.PLAY, $"then 1 to all enemy minions: a 3/2 is at {raptor.AttackDamage}/{raptor.Health}");
        Check(foe.Hero.Damage == 0, "the enemy hero is not hit");
    }

    private static void HolyBullet()
    {
        Minion raptor = null, ogre = null;
        Shoot(Holy, (p, f) => {
            raptor = LeagueCardsProof.Summon(p, MechanicProof.Raptor);
            ogre = LeagueCardsProof.Summon(p, MechanicProof.Ogre);
        });
        var buffed = new[] { raptor, ogre }.Where(m => m.AttackDamage - m.Card[GameTag.ATK] == 2).ToArray();
        Check(buffed.Length == 1, $"Holy Bullet buffs exactly one friendly minion: {buffed.Length} of 2");
        var only = buffed[0];
        var other = only == raptor ? ogre : raptor;
        Check(only.Health - only.Card[GameTag.HEALTH] == 2 && other.AttackDamage == other.Card[GameTag.ATK],
            $"the buff is +2/+2: {only.AttackDamage}/{only.Health}; the other is {other.AttackDamage}/{other.Health}");
        // 场上没有友方随从：只有伤害，不报错。
        var (player, foe) = Shoot(Holy);
        Check(foe.Hero.Damage == 2 && player.BoardZone.Count == 0, "with no friendly minion Holy Bullet only deals its damage");
    }

    private static void NatureBullet()
    {
        var (player, foe) = Shoot(Nature);
        var game = player.Game;
        Check(foe.Hero.Damage == 2, "Nature Bullet deals 2 to the target");
        Check(MechanicProof.PendingOptions(game, player) == 3, $"Nature Bullet offers a Discover of three spells: {MechanicProof.PendingOptions(game, player)}");
        var pick = MechanicProof.Answer(game, player);
        Check(pick.Card.Type == CardType.SPELL && pick.Zone.Type == Zone.HAND, $"the discovered card is a spell in hand: {pick.Card.Id}");
    }

    private static void ShadowBullet()
    {
        var (player, foe) = Shoot(Shadow);
        Check(foe.Hero.Damage == 2, "Shadow Bullet deals 2 to the target");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Cost == 3,
            $"Shadow Bullet summons a random 3-Cost minion: {player.BoardZone.Count} summoned, costs {player.BoardZone[0]?.Card.Cost}");
    }

    private static void FelBullet()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.HeroPower(player, Fel);
        MechanicProof.Mana(player, 10);
        int hand = player.HandZone.Count, deck = player.DeckZone.Count;
        var foe = Use(player).Foe;
        Check(foe.Hero.Damage == 2, "Fel Bullet deals 2 to the target");
        Check(player.HandZone.Count == hand + 1 && player.DeckZone.Count == deck - 1,
            $"Fel Bullet draws a card: hand {hand} to {player.HandZone.Count}, deck {deck} to {player.DeckZone.Count}");
    }

    // 一回合里用两次：第二次是因为技能被刷新（「刷新你的英雄技能」那类效果把用过的技能重新点亮，这里照引擎里的做法直接点亮），
    // 不是换了一颗子弹。同一个回合里始终是同一颗，回合结束才换。刷新的来源（猎人任务线的塔维什 SW_322t4「本局中你每施放一个
    // 法术就刷新你的英雄技能」）不在对手池里，引擎里也没有它的行为，所以这里只钉「刷新之后」的样子。
    private static void RefreshedInTheSameTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.HeroPower(player, Frost);
        MechanicProof.Mana(player, 10);
        var foe = Use(player).Foe;
        string fired = player.Hero.HeroPower.Card.Id;
        Check(fired == Frost && !player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER),
            "after one use the bullet is spent for the turn");
        player.Hero.HeroPower.IsExhausted = false;
        MechanicProof.Mana(player, 10);
        Use(player);
        Check(foe.Hero.Damage == 4 && player.Hero[GameTag.ARMOR] == 8, $"the refreshed bullet fires again: damage {foe.Hero.Damage}, armor {player.Hero[GameTag.ARMOR]}");
        Check(player.Hero.HeroPower.Card.Id == Frost, "it is still the same bullet: a refresh does not swap");
        MechanicProof.EndTurn(player);
        Check(player.Hero.HeroPower.Card.Id != Frost && Bullets.Contains(player.Hero.HeroPower.Card.Id),
            "the swap comes at the end of the turn");
    }

    // 手枪自己没有效果可点；留在技能位上过了一回合，回合结束时换上一颗子弹。
    private static void HandcannonLeftInPlace()
    {
        var player = MechanicProof.NewGame().Player1;
        MechanicProof.HeroPower(player, Handcannon);
        Check(player.Hero.HeroPower.Card.Power.PowerTask == null, "Reno's Handcannon has no effect of its own");
        MechanicProof.EndTurn(player);
        Check(Bullets.Contains(player.Hero.HeroPower.Card.Id),
            "left in place over a turn, the Handcannon is swapped for a bullet at the turn's end");
    }

    private static void Smoke()
    {
        // 当前英雄技能的选项不带来源（Controller.Options 给它的编号是 0），用的时候从出动作的玩家身上取。
        var used = new Dictionary<string, int>();
        var run = MechanicProof.Smoke("reno", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), (game, task, r) => {
            if (task.PlayerTaskType != PlayerTaskType.HERO_POWER) return;
            var power = task.Source ?? task.Controller.Hero.HeroPower;
            used[power.Card.Id] = used.GetValueOrDefault(power.Card.Id) + 1;
        });
        Check(run.Played.GetValueOrDefault(Id) > 0, "Reno was played in the smoke games");
        Console.WriteLine("  hero powers used in the smoke games: "
            + string.Join(", ", used.OrderByDescending(p => p.Value).Select(p => p.Key + " " + p.Value)));
        Check(Bullets.Any(b => used.GetValueOrDefault(b) > 0), "bullets were fired in the smoke games");
    }

    // 雷诺加二十九张身份各不相同的经典可收集随从（按资产编号排）：开局时没有重复的牌。
    private static List<Card> NoDuplicates() => new[] { Cards.FromId(Id) }.Concat(Cards.All
            .Where(c => c.Collectible && c.Type == CardType.MINION && c.Set == CardSet.EXPERT1 && c.Id != Id)
            .DistinctBy(c => c.Identity).OrderBy(c => c.AssetId).Take(29)).ToList();

    private static void Play(Controller player)
    {
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
    }

    // 用 player 技能位上的子弹打 target（默认对方的英雄），返回 (player, foe)。
    private static (Controller Player, Controller Foe) Use(Controller player, ICharacter target = null)
    {
        var foe = player.Game.Player2;
        // 当前英雄技能的选项不带来源（Controller.Options 给它的编号是 0），按动作类型和目标找。
        var offered = player.Options().Where(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER).ToArray();
        Check(offered.Length > 0 && offered.All(t => t.Target != null), player.Hero.HeroPower.Card.Id + " is offered with a target only");
        var aim = target ?? foe.Hero;
        var task = offered.FirstOrDefault(t => t.Target?.Id == aim.Id);
        Check(task != null, "the chosen target is legal for " + player.Hero.HeroPower.Card.Id);
        Check(player.Game.Process(task), player.Hero.HeroPower.Card.Id + " is accepted");
        return (player, foe);
    }

    // 新开一局，给 player 装上 bullet、法力摆满（10 个）。target 为 null 时打对方的英雄。
    private static (Controller Player, Controller Foe) Shoot(string bullet, Action<Controller, Controller> arrange = null,
        Func<ICharacter> target = null)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.HeroPower(player, bullet);
        arrange?.Invoke(player, game.Player2);
        MechanicProof.Mana(player, 10);
        return Use(player, target?.Invoke());
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
