using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 罪奔者（REV_251，引擎文件 Sets/League/REV_251.cs）：5 费 6/5 的中立普通随从，野兽和亡灵，
// 「亡语：随机消灭一个敌方随从。」
// 一张牌一组断言：卡表数值、敌方只有一个随从时它被消灭、敌方没有随从时空转、敌方有两个随从时只死一个、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class REV_251Proof
{
    private const string Id = "REV_251";

    [GroupProof("card-REV_251")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        TheOnlyEnemyMinionDies();
        NoEnemyMinions();
        TwoEnemyMinionsLoseOne();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        // 2534 是亡灵这个第二种族的标签号（tools/gen_league_facts.py 的 EXTRA_RACE_TAG）。
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1
            && card[GameTag.CARDRACE] == 20 && card[(GameTag)2534] == 1,
            $"Sinrunner is a 5 mana 6/5 neutral common Beast and Undead with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 打出罪奔者并让它死掉（5 点伤害）。
    private static void PlayAndKill(Game game)
    {
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var runner = player.BoardZone[0];
        Check(runner.Card.Id == Id && runner.AttackDamage == 6 && runner.Health == 5, $"the Sinrunner is played as a 6/5: {runner.AttackDamage}/{runner.Health}");
        MechanicProof.Damage(game, runner, 5);
        Check(runner.Zone == player.GraveyardZone && player.BoardZone.IsEmpty, "the Sinrunner is dead");
    }

    // 对方场上只有一个随从：它被消灭，英雄不掉血。
    private static void TheOnlyEnemyMinionDies()
    {
        var game = MechanicProof.NewGame();
        var ogre = LeagueCardsProof.Summon(game.Player2, MechanicProof.Ogre);
        PlayAndKill(game);
        Check(ogre.Zone == game.Player2.GraveyardZone && game.Player2.BoardZone.IsEmpty && game.Player2.Hero.Damage == 0,
            "the only enemy minion is destroyed and the enemy hero is untouched");
    }

    // 敌方没有随从：亡语空转，英雄不掉血，对局照常往下走。
    private static void NoEnemyMinions()
    {
        var game = MechanicProof.NewGame();
        PlayAndKill(game);
        Check(game.Player2.BoardZone.IsEmpty && game.Player2.Hero.Damage == 0, "nothing happens with no enemy minion");
        MechanicProof.EndTurn(game.Player1);
        Check(ReferenceEquals(game.CurrentPlayer, game.Player2), "the turn passes to player 2 afterwards");
    }

    // 敌方有两个随从（MechanicProof.Ogre 和 MechanicProof.Golem）：只死一个。
    private static void TwoEnemyMinionsLoseOne()
    {
        var game = MechanicProof.NewGame();
        var ogre = LeagueCardsProof.Summon(game.Player2, MechanicProof.Ogre);
        var golem = LeagueCardsProof.Summon(game.Player2, MechanicProof.Golem);
        PlayAndKill(game);
        Check(game.Player2.BoardZone.Count == 1 && (ogre.Zone == game.Player2.GraveyardZone) != (golem.Zone == game.Player2.GraveyardZone)
            && game.Player2.Hero.Damage == 0,
            $"exactly one of the two enemy minions is destroyed: {string.Join(", ", game.Player2.BoardZone.Select(m => m.Card.Id))} left");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("sinrunner", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Sinrunner was played in the smoke games");
        Console.WriteLine("  Sinrunner was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
