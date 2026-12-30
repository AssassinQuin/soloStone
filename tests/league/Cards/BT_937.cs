// 流放者奥图里斯（BT_937，引擎文件 Sets/League/BT_937.cs）的逐卡证明：卡表数值（现代印制版 4 费 4/2）、
// 卡面文本、从手牌最左打出一张：敌方全体 1 点（两张 1/1 死、英雄 -1）、从中间打出一张：不掉血、
// 手牌只剩一张打出（两个端位重合）：照打、他自己从最左打出的那一下不触发自己（下一张边缘牌照发）、末尾冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

internal static class AltruistheOutcastProof
{
    private const string Id = "BT_937";

    [GroupProof("card-BT_937")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        LeftEdgePlayDamagesAllEnemies();
        MiddlePlayDoesNothing();
        LoneCardCountsAsBothEdges();
        HisOwnEdgePlayDoesNotTriggerHim();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 2
            && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.LEGENDARY,
            $"Altruis the Outcast is a 4 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} demonhunter legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card.Collectible, "the modern print is collectible (TOY_401t2, the first edition, is a token)");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("After you play the left- or right-most card in your hand, de"), $"its text: {text}");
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
        Check(boar1.Zone.Type == Zone.GRAVEYARD && boar2.Zone.Type == Zone.GRAVEYARD,
            "the two 1/1 Boars died to the sweep");
        Check(foe.Hero.Health == 29, $"the sweep reached the enemy hero for 1: {foe.Hero.Health} health");
    }

    // 从手牌中间打出（Raptor 在三张的中间）：谁都不少血。
    private static void MiddlePlayDoesNothing()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var boar = LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, MechanicProof.Wisp, MechanicProof.Raptor, MechanicProof.Ogre);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Raptor));
        Check(boar.Zone == foe.BoardZone && boar.Health == 1 && foe.Hero.Health == 30,
            $"a middle-card play triggered nothing: Boar at {boar.Health}, hero {foe.Hero.Health}");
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

    // 他自己从手牌最左打出的那一下不触发自己（触发激活晚于自己的 play 事件）；之后从边缘打出的下一张照发。
    private static void HisOwnEdgePlayDoesNotTriggerHim()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp, MechanicProof.Raptor);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count(m => m.Card.Id == Id) == 1, "Altruis is on the board");
        Check(foe.Hero.Health == 30, $"his own left-edge play does not trigger his sweep: {foe.Hero.Health} health");
        MechanicProof.SetHand(player, MechanicProof.Wisp);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Wisp));
        Check(foe.Hero.Health == 29, $"the next edge play sweeps all enemies: {foe.Hero.Health} health");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("altruis-the-outcast", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Altruis the Outcast was played in the smoke games");
        Console.WriteLine("  Altruis the Outcast was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
