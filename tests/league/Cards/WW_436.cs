using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 列车难题（WW_436，引擎文件 Sets/League/WW_436.cs）：3 费的术士史诗法术，
// 「弃掉你法力值最低的法术牌。召唤两节3/3并具有突袭的矿车。快枪：无需弃牌。」矿车 WW_437t 是它的衍生。
// 一张牌一组断言：卡表数值（本体和矿车）、快枪的回合不弃牌、隔了回合弃费用最低的法术、
// 最低费并列时随机弃一张（两张里恰弃一张）、候选只算法术（更便宜的法术留着）、手里没有法术就不弃、
// 满场时召唤得下几节算几节、冒烟（局局打完）。
// SetHand 是这回合进的手牌，直接打出就是快枪；「隔了回合」的场景先过一轮再打出。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WW_436Proof
{
    private const string Id = "WW_436", Tram = "WW_437t";
    private const string Frostbolt = "CS2_024";                     // 2 费法术
    private const string ArcaneExplosion = "CS2_025";               // 2 费法术
    private const string Fireball = "CS2_029";                      // 4 费法术

    [GroupProof("card-WW_436")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Tram);
        Numbers();
        QuickdrawKeepsEveryCard();
        LaterPlayDiscardsTheLowestCostSpell();
        TieDiscardsExactlyOneOfTheTwo();
        CandidatesAreSpellsOnly();
        NoSpellDiscardsNothing();
        FullBoardSummonsWhatFits();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 3
            && card.Class == CardClass.WARLOCK && card.Rarity == Rarity.EPIC && card[(GameTag)2905] == 1,
            $"Trolley Problem is a 3 mana Warlock epic spell with Quickdraw: {card.Cost} mana, {card.Type}, class {card.Class}, rarity {card.Rarity}");
        var tram = Cards.FromId(Tram);
        Check(tram.Type == CardType.MINION && !tram.Collectible && tram.Cost == 3
            && tram[GameTag.ATK] == 3 && tram[GameTag.HEALTH] == 3 && tram[GameTag.RUSH] == 1,
            $"the Tram Car is a 3 mana 3/3 with Rush: {tram.Cost} mana, {tram[GameTag.ATK]}/{tram[GameTag.HEALTH]}, rush {tram[GameTag.RUSH]}");
    }

    private static Game PlayLaterTurn(Controller player, params string[] hand)
    {
        var game = player.Game;
        MechanicProof.SetHand(player, hand);
        MechanicProof.Mana(player, 10);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        return game;
    }

    // SetHand 后直接打出（快枪）：不弃牌，两节矿车照常召唤。
    private static void QuickdrawKeepsEveryCard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Frostbolt, Fireball, MechanicProof.Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count(c => c.Card.Id == Frostbolt) == 1 && player.HandZone.Count(c => c.Card.Id == Fireball) == 1
            && player.HandZone.Count(c => c.Card.Id == MechanicProof.Raptor) == 1,
            $"Quickdraw: nothing was discarded: [{string.Join(", ", MechanicProof.Hand(player))}]");
        Check(player.GraveyardZone.All(c => c.Card.Id != Frostbolt && c.Card.Id != Fireball), "no spell in the graveyard");
        CheckTrams(player, 2);
    }

    // 隔了回合打出：弃费用最低的法术（霜火箭 2 费），其余的留下，两节矿车召唤。
    private static void LaterPlayDiscardsTheLowestCostSpell()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        PlayLaterTurn(player, Id, Frostbolt, Fireball, MechanicProof.Raptor);
        Check(player.HandZone.Count(c => c.Card.Id == Frostbolt) == 0,
            $"the 2-cost Frostbolt was discarded: [{string.Join(", ", MechanicProof.Hand(player))}]");
        Check(player.HandZone.Count(c => c.Card.Id == Fireball) == 1 && player.HandZone.Count(c => c.Card.Id == MechanicProof.Raptor) == 1,
            "the 4-cost Fireball and the minion stay in the hand");
        Check(player.GraveyardZone.Count(c => c.Card.Id == Frostbolt) == 1, "the discarded Frostbolt is in the graveyard");
        CheckTrams(player, 2);
    }

    // 最低费并列：两张 2 费法术里随机弃一张——恰弃一张，另一张还在手里。
    private static void TieDiscardsExactlyOneOfTheTwo()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        PlayLaterTurn(player, Id, ArcaneExplosion, ArcaneExplosion, Fireball);
        Check(player.HandZone.Count(c => c.Card.Id == ArcaneExplosion) == 1
            && player.GraveyardZone.Count(c => c.Card.Id == ArcaneExplosion) == 1,
            $"one of the two tied 2-cost spells was discarded: hand [{string.Join(", ", MechanicProof.Hand(player))}], "
            + $"graveyard {player.GraveyardZone.Count(c => c.Card.Id == ArcaneExplosion)}");
        Check(player.HandZone.Count(c => c.Card.Id == Fireball) == 1, "the 4-cost Fireball stays");
        CheckTrams(player, 2);
    }

    // 候选只算法术：更便宜的随从（2 费的猛禽）不会被弃。
    private static void CandidatesAreSpellsOnly()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        PlayLaterTurn(player, Id, MechanicProof.Raptor, Fireball);
        Check(player.HandZone.Count(c => c.Card.Id == MechanicProof.Raptor) == 1,
            $"the 2-cost minion was not discarded: [{string.Join(", ", MechanicProof.Hand(player))}]");
        Check(player.GraveyardZone.Count(c => c.Card.Id == Fireball) == 1, "the 4-cost spell was discarded");
        CheckTrams(player, 2);
    }

    // 手里没有法术：什么都不弃，矿车照常召唤。
    private static void NoSpellDiscardsNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        PlayLaterTurn(player, Id, MechanicProof.Raptor, MechanicProof.Wisp);
        // 回合开始的抽牌会从默认牌库带牌进手（可能是法术）：断言的是两只随从没被弃——弃牌只挑法术，
        // 随从永远留在手里，矿车照常召唤（下一条 Check）。
        Check(player.HandZone.Any(c => c.Card.Id == MechanicProof.Raptor)
            && player.HandZone.Any(c => c.Card.Id == MechanicProof.Wisp),
            $"no spell, the minions stay in hand: [{string.Join(", ", MechanicProof.Hand(player))}]");
        CheckTrams(player, 2);
    }

    // 满场时召唤得下几节算几节：六个在场补满两节，七个在场只进一节。
    private static void FullBoardSummonsWhatFits()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        foreach (string filler in new[] { MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Ogre, MechanicProof.Golem })
            LeagueCardsProof.Summon(player, filler);
        PlayLaterTurn(player, Id, Fireball);
        Check(player.BoardZone.Count == 7, $"six minions up: only one Tram Car fits ({player.BoardZone.Count} on the board)");
        CheckTrams(player, 1);

        var game2 = MechanicProof.NewGame();
        var player2 = game2.Player1;
        foreach (string filler in new[] { MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Ogre, MechanicProof.Golem, MechanicProof.Wisp })
            LeagueCardsProof.Summon(player2, filler);
        Check(player2.BoardZone.Count == 7 && player2.BoardZone.IsFull, "seven minions fill the board");
        PlayLaterTurn(player2, Id, Fireball);
        Check(player2.BoardZone.Count == 7 && player2.BoardZone.IsFull, "seven minions fill the board: no room at all");
        CheckTrams(player2, 0);
    }

    private static void CheckTrams(Controller player, int expected)
    {
        var trams = player.BoardZone.Where(m => m.Card.Id == Tram).ToList();
        Check(trams.Count == expected, $"{expected} Tram Car(s) summoned: {trams.Count} on the board");
        Check(trams.All(t => t.AttackDamage == 3 && t.Health == 3 && t[GameTag.RUSH] == 1),
            "each Tram Car is a 3/3 with Rush");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("trolley-problem", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Console.WriteLine("  Trolley Problem was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
