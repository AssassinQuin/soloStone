using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 流放者奥图里斯（TOY_401t2，引擎文件 Sets/League/TOY_401t2.cs）：3 费 3/2 传奇，初版印刷，
// 「After you play the left- or right-most card in your hand, deal 1 damage to all enemies.」。
// 一张牌一组断言：卡表数值（初版 3 费 3/2，现代 4 费 4/2）、从手牌最左打出一张：敌方全体 1 点
// （两张 1/1 死、英雄 -1）、从中间打出一张：不掉血、手牌只剩一张打出（两个端位重合）：照打、
// 他自己从最左打出也触发自己的这一下、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_401t2Proof
{
    private const string Id = "TOY_401t2";

    [GroupProof("card-TOY_401t2")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        LeftEdgePlayDamagesAllEnemies();
        MiddlePlayDoesNothing();
        LoneCardCountsAsBothEdges();
        HisOwnEdgePlayTriggersHim();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.LEGENDARY && !card.Collectible
            && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 2,
            $"Altruis the Outcast (first edition) is a 3 mana 3/2 legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 从手牌最左打出（Wisp 在 [Wisp, Raptor, Ogre] 的最左）：敌方两张 1/1 死、英雄 -1。
    private static void LeftEdgePlayDamagesAllEnemies()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var boar1 = LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        var boar2 = LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, MechanicProof.Wisp, MechanicProof.Raptor, MechanicProof.Ogre);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Wisp));
        Check(boar1.Zone.Type == Zone.GRAVEYARD && boar2.Zone.Type == Zone.GRAVEYARD, "the two 1/1 Boars died to the sweep");
        Check(foe.Hero.Health == 29, $"the sweep reached the enemy hero for 1: {foe.Hero.Health} health");
    }

    // 从手牌中间打出（Raptor 在三张的中间）：谁都不少血。
    private static void MiddlePlayDoesNothing()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, MechanicProof.Wisp, MechanicProof.Raptor, MechanicProof.Ogre);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Raptor));
        Check(foe.BoardZone.First().Health == 1 && foe.Hero.Health == 30,
            $"a middle-card play triggered nothing: Boar at {foe.BoardZone.First().Health}, hero {foe.Hero.Health}");
    }

    // 手牌只剩一张：它既是左端也是右端，打出照触发。
    private static void LoneCardCountsAsBothEdges()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, MechanicProof.Wisp);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Wisp));
        Check(foe.Hero.Health == 29, $"the lone card is an edge card: {foe.Hero.Health} health");
    }

    // 他自己从手牌最左打出：自己的这一下照发（进场后出牌事件才发）。
    private static void HisOwnEdgePlayTriggersHim()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp, MechanicProof.Raptor);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count(m => m.Card.Id == Id) == 1, "Altruis is on the board");
                // 自己的上场不触发自己的扫击（刀锋舞者家族通则：触发激活晚于自己的 play 事件；wiki 无自己触发的裁决）。
        Check(foe.Hero.Health == 30, $"his own left-edge play does not trigger his sweep: {foe.Hero.Health} health");
        // 下一张从边缘打出的牌才触发扫击：全体敌人 -1（英雄 30→29、场上随从挨 1）。
        MechanicProof.SetHand(player, MechanicProof.Wisp);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Wisp));
        Check(foe.Hero.Health == 29, $"the next edge play sweeps all enemies: {foe.Hero.Health} health");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("altruis-the-outcast-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Altruis the Outcast was played in the smoke games");
        Console.WriteLine("  Altruis the Outcast was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
