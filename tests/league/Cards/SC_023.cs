using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;

// 脊针爬虫（SC_023，引擎文件 Sets/League/SC_023.cs）：2 费 1/6 的术士随从，异虫，嘲讽，无法攻击，
// 「如果你控制着地标，则拥有+3攻击力。」
// 断言：卡表数值与嘲讽/无法攻击标签、没有地标时 1 点攻击且没有任何攻击动作、有地标（惊险悬崖 VAC_929）时
// 4 点攻击但仍不能攻击、地标烧完退场后攻击落回 1、冒烟。
internal static class SC_023Proof
{
    private const string Id = "SC_023";
    private const string Cliff = "VAC_929";   // 惊险悬崖：地标，耐久 3，英雄攻击后重新开启

    [GroupProof("card-SC_023")]
    internal static void Run()
    {
        Registered();
        Numbers();
        CannotAttackWithoutALocation();
        LocationGrantsAttackAndItLeavesWithTheLocation();
        Smoke();
    }

    private static void Registered() => MechanicProof.Registered(Id);

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 2 && card[GameTag.ATK] == 1
            && card[GameTag.HEALTH] == 6 && card.Class == CardClass.WARLOCK && card[GameTag.TAUNT] == 1
            && card[GameTag.CANT_ATTACK] == 1,
            $"Spine Crawler is a 2 mana 1/6 Warlock with Taunt and Can't attack: {card.Cost}, "
            + $"{card[GameTag.ATK]}/{card[GameTag.HEALTH]}, cant-attack {card[GameTag.CANT_ATTACK]}");
    }

    private static void CannotAttackWithoutALocation()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        var crawler = player.BoardZone[0];
        Check(crawler.AttackDamage == 1, $"no location, base Attack: {crawler.AttackDamage}");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == crawler.Id),
            "Can't attack: no attack action is offered");
    }

    private static void LocationGrantsAttackAndItLeavesWithTheLocation()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id, Cliff);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var crawler = player.BoardZone[0];
        Check(crawler.AttackDamage == 1, "still 1 Attack before a location enters");
        MechanicProof.Play(player, MechanicProof.InHand(player, Cliff));
        game.DeathProcessingAndAuraUpdate();
        Check(crawler.AttackDamage == 4, $"a location in play grants +3 Attack: {crawler.AttackDamage}");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == crawler.Id),
            "Can't attack holds at 4 Attack");

        // 三个回合各激活一次把耐久 3 烧完；每次激活进冷却，靠当回合的英雄攻击重新开启（地标自己的规则）。
        for (int round = 0; round < 3; round++)
        {
            if (round > 0)
            {
                MechanicProof.EndTurn(player);
                MechanicProof.EndTurn(opponent);
            }
            var cliff = player.BoardZone.GetLocations().Single(l => l.Card.Id == Cliff);
            var activation = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION
                && t.Source?.Id == cliff.Id);
            Check(activation != null, $"the location is ready for activation in round {round}");
            Check(game.Process(activation), $"the location activation is accepted in round {round}");
            HeroAttack(game, player);
            game.DeathProcessingAndAuraUpdate();
        }
        Check(player.BoardZone.GetLocations().Length == 0,
            $"the location broke after three activations ({player.BoardZone.GetLocations().Length} left)");
        Check(crawler.AttackDamage == 1, $"the +3 Attack goes with the location: {crawler.AttackDamage}");
    }

    private static void HeroAttack(Game game, Controller player)
    {
        player.Hero[GameTag.ATK] = 1;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK
                && t.Target?.Id == player.Opponent.Hero.Id)
            ?? player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
                && t.Source?.Id == player.Hero.Id && t.Target?.Id == player.Opponent.Hero.Id);
        Check(task != null, "legal hero attack missing");
        Check(game.Process(task), "legal hero attack rejected");
        game.DeathProcessingAndAuraUpdate();
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("spine-crawler", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Spine Crawler was played in the smoke games");
        Console.WriteLine("  Spine Crawler was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
