using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 裂肤石像鬼（RLK_029，引擎文件 Sets/League/RLK_029.cs）：6 费 4/6 的中立普通随从，亡灵，
// 「嘲讽，亡语：随机对一个敌人造成4点伤害。」
// 一张牌一组断言：卡表数值、敌方只有英雄时这 4 点落在英雄身上、敌方有英雄和一个随从时只有其中一个掉 4 点血、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RLK_029Proof
{
    private const string Id = "RLK_029";

    [GroupProof("card-RLK_029")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        OnlyTheHeroIsATarget();
        OneOfTheEnemies();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.TAUNT] == 1,
            $"Shatterskin Gargoyle is a 6 mana 4/6 neutral common with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 打出裂肤石像鬼并让它死掉（6 点伤害）。
    private static void PlayAndKill(Game game)
    {
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var gargoyle = player.BoardZone[0];
        Check(gargoyle.Card.Id == Id && gargoyle.HasTaunt, "the Shatterskin Gargoyle itself has Taunt");
        MechanicProof.Damage(game, gargoyle, 6);
        Check(gargoyle.Zone == player.GraveyardZone && player.BoardZone.IsEmpty, "the Gargoyle is dead");
    }

    // 对方场上没有随从：这 4 点只能落在敌方英雄身上。
    private static void OnlyTheHeroIsATarget()
    {
        var game = MechanicProof.NewGame();
        PlayAndKill(game);
        Check(game.Player2.Hero.Damage == 4 && game.Player1.Hero.Damage == 0,
            $"the enemy hero takes 4: {game.Player2.Hero.Damage} damage, own hero {game.Player1.Hero.Damage}");
    }

    // 对方有英雄和一个 MechanicProof.Ogre：打中哪一个都只有那一个掉 4 点血，己方不掉血。
    private static void OneOfTheEnemies()
    {
        var game = MechanicProof.NewGame();
        var ogre = LeagueCardsProof.Summon(game.Player2, MechanicProof.Ogre);
        PlayAndKill(game);
        int total = game.Player2.Hero.Damage + ogre.Damage;
        Check(total == 4 && (game.Player2.Hero.Damage == 0 || ogre.Damage == 0) && ReferenceEquals(ogre.Zone, game.Player2.BoardZone)
            && game.Player1.Hero.Damage == 0,
            $"exactly one enemy lost 4 Health: enemy hero {game.Player2.Hero.Damage}, the 6/7 {ogre.Damage}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("shatterskin-gargoyle", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Shatterskin Gargoyle was played in the smoke games");
        Console.WriteLine("  Shatterskin Gargoyle was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
