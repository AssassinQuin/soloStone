using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 野兽追猎者塔维什（AV_113，引擎文件 Sets/League/AV_113.cs）：6 费 30 血 5 甲的猎人传说英雄牌，「战吼：发现并施放
// 两张强化的奥秘牌。」，技能召唤宠物（AV_113p）召唤一只动物伙伴；六张强化奥秘（t1、t2、t3、t7、t8、t9）、两张费用附魔
// （t2e、t9e）和蛇（t3t2）都在同一个引擎文件里。这里一张牌一组断言：卡表数值、战吼的两次发现、技能、六张奥秘各自的
// 场景、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BeaststalkerTavishProof
{
    private const string Id = "AV_113", Pet = "AV_113p";
    private const string T1 = "AV_113t1", T2 = "AV_113t2", T2e = "AV_113t2e", T3 = "AV_113t3", T3t = "AV_113t3t2";
    private const string T7 = "AV_113t7", T8 = "AV_113t8", T9 = "AV_113t9", T9e = "AV_113t9e";
    private const string ArcaneIntellect = "CS2_023";   // 3 费，抽两张，无目标

    [GroupProof("card-AV_113")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Pet, T1, T2, T2e, T3, T3t, T7, T8, T9, T9e);
        Numbers();
        Battlecry();
        SummonPet();
        ExplosiveTrap();
        FreezingTrap();
        SnakeTrap();
        PackTactics();
        OpenTheCages();
        IceTrap();
        Smoke();
    }

    private static void Numbers()
    {
        var hero = Cards.FromId(Id);
        Check(hero.Type == CardType.HERO && hero.Cost == 6 && hero[GameTag.HEALTH] == 30 && hero[GameTag.ARMOR] == 5
            && hero.Class == CardClass.HUNTER && hero.Rarity == Rarity.LEGENDARY && hero[GameTag.BATTLECRY] == 1,
            $"Beaststalker Tavish is a 6 mana Hunter legend hero card with 30 Health and 5 Armor: {hero.Cost} mana, {hero[GameTag.HEALTH]}, {hero[GameTag.ARMOR]}");
        Check(Cards.GetHeroPower(hero[GameTag.HERO_POWER]).Id == Pet, "his Hero Power tag names Summon Pet");
        string text = System.Text.RegularExpressions.Regex.Replace(hero.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Battlecry:") && text.Contains("and cast 2 Improved"), $"his text: {text}");

        var power = Cards.FromId(Pet);
        Check(power.Type == CardType.HERO_POWER && power.Cost == 2,
            $"Summon Pet is a 2 mana Hero Power: {power.Type}, {power.Cost} mana");
        Check(new[] { T1, T2, T3, T7, T8, T9 }.All(id =>
            {
                var secret = Cards.FromId(id);
                return secret.Type == CardType.SPELL && secret.Cost == 2 && secret.Class == CardClass.HUNTER
                    && secret[GameTag.SECRET] == 1;
            }), "all six Improved Secrets are 2 mana Hunter spells with the Secret tag");
        var snake = Cards.FromId(T3t);
        Check(snake.Type == CardType.MINION && snake.Cost == 2 && snake[GameTag.ATK] == 2 && snake[GameTag.HEALTH] == 2
            && snake.IsRace(Race.BEAST), $"the Snake is a 2 mana 2/2 Beast: {snake.Cost} mana, {snake[GameTag.ATK]}/{snake[GameTag.HEALTH]}, {snake.IsRace(Race.BEAST)}");
        Check(Cards.FromId(T2e).Type == CardType.ENCHANTMENT && Regex(Cards.FromId(T2e).Text).Contains("Costs (4) more."),
            $"the Freezing enchantment says Costs (4) more: {Regex(Cards.FromId(T2e).Text)}");
        Check(Cards.FromId(T9e).Type == CardType.ENCHANTMENT && Regex(Cards.FromId(T9e).Text).Contains("Costs (2) more."),
            $"the Ice Trap enchantment says Costs (2) more: {Regex(Cards.FromId(T9e).Text)}");
    }

    private static string Regex(string text) => System.Text.RegularExpressions.Regex.Replace(text.Replace("[x]", ""), @"\s+", " ");

    // 战吼：两次发现，每次选完立刻施放。先从手里挂一张强化奥秘，池里不该再有它；两次选择的选项里也都没有第一次那张。
    private static void Battlecry()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, T9, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, T9));
        Check(player.SecretZone.Count == 1 && player.SecretZone.Single().Card.Id == T9,
            "one Improved Secret is armed from the hand first");

        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Card.Id == Id && player.Hero.Health == 30 && player.Hero.Armor == 5
            && player.Hero.HeroPower.Card.Id == Pet,
            $"Tavish is the hero with Summon Pet: {player.Hero.Card.Id}, {player.Hero.HeroPower.Card.Id}");

        string[] firstOffers = OfferedIds(game, player);
        Check(firstOffers.Length == 3 && firstOffers.All(IsImproved) && !firstOffers.Contains(T9),
            $"the first Discover offers 3 Improved Secrets and none of the armed one: {string.Join(", ", firstOffers)}");
        var first = MechanicProof.Answer(game, player, playable => playable.Card.Id == firstOffers[0]);
        Check(player.SecretZone.Any(secret => secret.Id == first.Id),
            $"the first chosen Secret is cast at once: {first.Card.Id}");

        string[] secondOffers = OfferedIds(game, player);
        Check(secondOffers.Length == 3 && secondOffers.All(IsImproved)
            && !secondOffers.Contains(first.Card.Id) && !secondOffers.Contains(T9),
            $"the second Discover offers 3 Improved Secrets, without the first pick: {string.Join(", ", secondOffers)}");
        var second = MechanicProof.Answer(game, player, playable => playable.Card.Id == secondOffers[0]);
        Check(player.SecretZone.Any(secret => secret.Id == second.Id),
            $"the second chosen Secret is cast at once: {second.Card.Id}");
        Check(player.SecretZone.Count == 3 && MechanicProof.PendingOptions(game, player) == 0,
            $"three Secrets in the zone and no choice left open: {player.SecretZone.Count} secrets, {MechanicProof.PendingOptions(game, player)} pending");
    }

    // 当前挂着的发现选择的选项卡牌 ID（没有发现挂着时返回空的；MechanicProof.PendingOptions 数同一份）。
    private static string[] OfferedIds(Game game, Controller player)
    {
        var pending = game.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options);
        return pending?.Options.Select(o => game.IdEntityDic[o.EntityId].Card.Id).ToArray() ?? Array.Empty<string>();
    }

    private static bool IsImproved(string id) => id is T1 or T2 or T3 or T7 or T8 or T9;

    // 技能：用一次召唤一只动物伙伴（三个原生伙伴之一），花 2 费。
    private static void SummonPet()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.HeroPower(player, Pet);
        MechanicProof.Mana(player, 10);
        var use = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(use != null && game.Process(use), "Summon Pet is offered and used");
        game.DeathProcessingAndAuraUpdate();
        var summoned = player.BoardZone.Select(m => m.Card.Id).ToArray();
        Check(player.BoardZone.Count == 1 && (summoned[0] == "NEW1_032" || summoned[0] == "NEW1_033" || summoned[0] == "NEW1_034"),
            $"one Animal Companion is summoned: {string.Join(", ", summoned)}");
        Check(player.RemainingMana == 8, $"Summon Pet costs 2 Mana: {player.RemainingMana} left");
    }

    private static void ExplosiveTrap()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var attacker = LeagueCardsProof.Summon(opponent, MechanicProof.Wisp);
        ArmSecret(player, T1, 2);
        Check(player.SecretZone.Count == 1, "Improved Explosive Trap is armed");
        MechanicProof.EndTurn(player);
        Check(game.Process(MinionAttackTask.Any(opponent, attacker, player.Hero)), "the enemy minion attacks the hero");
        game.DeathProcessingAndAuraUpdate();
        Check(opponent.Hero.Damage == 3, $"3 damage to all enemies, the enemy hero included: {opponent.Hero.Damage}");
        Check(player.Hero.Damage == 0, $"the attacker died to the trap, so no combat damage reaches the hero: {player.Hero.Damage}");
        Check(attacker.Zone.Type == Zone.GRAVEYARD, "the enemy attacker is dead");
        Revealed(player, T1, "the trap leaves the secret zone");
    }

    private static void FreezingTrap()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var attacker = LeagueCardsProof.Summon(opponent, MechanicProof.Wisp);
        ArmSecret(player, T2, 2);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(opponent);   // 清空对手的手牌，回手的精灵一眼可数
        Check(game.Process(MinionAttackTask.Any(opponent, attacker, player.Hero)), "the enemy minion attacks the hero");
        game.DeathProcessingAndAuraUpdate();
        Check(opponent.HandZone.Count == 1 && ReferenceEquals(opponent.HandZone.Single(), attacker),
            $"the attacker is returned to its owner's hand: {string.Join(", ", MechanicProof.Hand(opponent))}");
        Check(opponent.HandZone.Single().Cost == 4, $"it costs (4) more in the hand: {opponent.HandZone.Single().Cost}");
        Check(player.Hero.Damage == 0, $"the attack was cancelled: {player.Hero.Damage}");
        Revealed(player, T2, "the trap leaves the secret zone");
    }

    private static void SnakeTrap()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var defender = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        var attacker = LeagueCardsProof.Summon(opponent, MechanicProof.Wisp);
        ArmSecret(player, T3, 2);
        MechanicProof.EndTurn(player);
        Check(game.Process(MinionAttackTask.Any(opponent, attacker, defender)), "the enemy minion attacks my minion");
        game.DeathProcessingAndAuraUpdate();
        var snakes = player.BoardZone.Where(m => m.Card.Id == T3t).ToArray();
        Check(snakes.Length == 3 && snakes.All(m => m.AttackDamage == 2 && m.Health == 2 && m.IsRace(Race.BEAST)),
            $"three 2/2 Beasts are summoned: {string.Join(", ", player.BoardZone.Select(m => m.Card.Id + " " + m.AttackDamage + "/" + m.Health))}");
        Revealed(player, T3, "the trap leaves the secret zone");
    }

    private static void PackTactics()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var defender = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        var attacker = LeagueCardsProof.Summon(opponent, MechanicProof.Wisp);
        ArmSecret(player, T7, 2);
        MechanicProof.EndTurn(player);
        Check(game.Process(MinionAttackTask.Any(opponent, attacker, defender)), "the enemy minion attacks my minion");
        game.DeathProcessingAndAuraUpdate();
        var copies = player.BoardZone.Where(m => m.Card.Id == MechanicProof.Raptor && !ReferenceEquals(m, defender)).ToArray();
        Check(copies.Length == 2 && copies.All(m => m.AttackDamage == 3 && m.Health == 3),
            $"two 3/3 copies of the attacked minion are summoned: {copies.Length} copies, "
            + string.Join(", ", copies.Select(m => m.AttackDamage + "/" + m.Health)));
        Revealed(player, T7, "the trap leaves the secret zone");
    }

    private static void OpenTheCages()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        ArmSecret(player, T8, 2);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        Check(player.BoardZone.Count == 1 && player.SecretZone.Count == 1,
            $"with one minion the turn starts without the secret going off: board {player.BoardZone.Count}, secret {player.SecretZone.Count}");

        LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        Check(player.BoardZone.Count == 2, "a second minion joins");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        var summoned = player.BoardZone.Select(m => m.Card.Id).ToArray();
        Check(player.BoardZone.Count == 4 && summoned.Count(id => id == "NEW1_032" || id == "NEW1_033" || id == "NEW1_034") == 2,
            $"two Animal Companions are summoned at the turn start with two minions up: {string.Join(", ", summoned)}");
        Revealed(player, T8, "the trap leaves the secret zone");
    }

    private static void IceTrap()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        ArmSecret(player, T9, 2);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(opponent, ArcaneIntellect);
        MechanicProof.Mana(opponent, 10);
        int handBefore = opponent.HandZone.Count;
        MechanicProof.Play(opponent, MechanicProof.InHand(opponent, ArcaneIntellect));
        game.DeathProcessingAndAuraUpdate();
        Check(opponent.HandZone.Count == handBefore && opponent.HandZone.Single().Card.Id == ArcaneIntellect,
            $"the spell is back in the caster's hand, neither resolved nor discarded: {string.Join(", ", MechanicProof.Hand(opponent))}");
        Check(opponent.HandZone.Single().Cost == 5, $"it costs (2) more in the hand: {opponent.HandZone.Single().Cost}");
        Revealed(player, T9, "the trap leaves the secret zone");
    }

    // 从手里挂一张奥秘（2 费），本回合的冒烟路子之外的真实出牌。
    private static void ArmSecret(Controller player, string id, int mana)
    {
        MechanicProof.SetHand(player, id);
        MechanicProof.Mana(player, mana);
        MechanicProof.Play(player, MechanicProof.InHand(player, id));
    }

    private static void Revealed(Controller player, string id, string message)
    {
        Check(player.SecretZone.Count == 0, message + ": " + player.SecretZone.Count + " left");
        Check(player.GraveyardZone.Any(c => c.Card.Id == id && c[GameTag.REVEALED] == 1), message + " and is revealed in the graveyard");
    }

    private static void Smoke()
    {
        int powerUsed = 0;
        var run = MechanicProof.Smoke("tavish", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), (game, task, r) =>
        {
            if (task.PlayerTaskType != PlayerTaskType.HERO_POWER) return;
            var power = task.Source ?? task.Controller.Hero.HeroPower;
            if (power.Card.Id == Pet) powerUsed++;
        });
        Check(run.Played.GetValueOrDefault(Id) > 0, "Beaststalker Tavish was played in the smoke games");
        Console.WriteLine($"  Tavish was played {run.Played.GetValueOrDefault(Id)} times and Summon Pet was used {powerUsed} times"
            + " in the smoke games");
        Check(powerUsed > 0, "the greedy policy used Summon Pet in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
