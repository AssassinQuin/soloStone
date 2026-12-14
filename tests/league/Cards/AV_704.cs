using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 巨型猫头鹰（AV_704，引擎文件 Sets/League/AV_704.cs）：7 费 8/4 的中立普通随从，野兽，
// 「亡语：随机对一个敌人造成8点伤害。」
// 一张牌一组断言：卡表数值、敌方只有英雄时这 8 点落在英雄身上、敌方有英雄和一个随从时只有其中一个挨这 8 点、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class AV_704Proof
{
    private const string Id = "AV_704";

    [GroupProof("card-AV_704")]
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
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 7 && card[GameTag.ATK] == 8 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1,
            $"Humongous Owl is a 7 mana 8/4 neutral common with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 打出巨型猫头鹰并让它死掉（4 点伤害）。
    private static void PlayAndKill(Game game)
    {
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var owl = player.BoardZone[0];
        Check(owl.Card.Id == Id && owl.AttackDamage == 8 && owl.Health == 4, $"the Humongous Owl is played as an 8/4: {owl.AttackDamage}/{owl.Health}");
        MechanicProof.Damage(game, owl, 4);
        Check(owl.Zone == player.GraveyardZone && player.BoardZone.IsEmpty, "the Owl is dead");
    }

    // 对方场上没有随从：这 8 点只能落在敌方英雄身上。
    private static void OnlyTheHeroIsATarget()
    {
        var game = MechanicProof.NewGame();
        PlayAndKill(game);
        Check(game.Player2.Hero.Damage == 8 && game.Player1.Hero.Damage == 0,
            $"the enemy hero takes 8: {game.Player2.Hero.Damage} damage, own hero {game.Player1.Hero.Damage}");
    }

    // 对方有英雄和一个 MechanicProof.Ogre（6/7）：打中英雄是英雄掉 8 点血，打中随从是它死掉；只有其中一个挨打，己方不掉血。
    private static void OneOfTheEnemies()
    {
        var game = MechanicProof.NewGame();
        var ogre = LeagueCardsProof.Summon(game.Player2, MechanicProof.Ogre);
        PlayAndKill(game);
        bool heroHit = game.Player2.Hero.Damage == 8, ogreHit = ogre.Zone == game.Player2.GraveyardZone;
        Check(heroHit != ogreHit && game.Player1.Hero.Damage == 0,
            $"the 8 damage goes to exactly one enemy: enemy hero {game.Player2.Hero.Damage}, the 6/7 is {(ogreHit ? "dead" : "untouched at " + ogre.Health)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("humongous-owl", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Humongous Owl was played in the smoke games");
        Console.WriteLine("  Humongous Owl was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
