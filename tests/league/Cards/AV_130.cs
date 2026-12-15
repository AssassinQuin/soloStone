using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 军团士兵（AV_130，引擎文件 Sets/League/AV_130.cs）：6 费 9/3 的中立普通随从，
// 「亡语：使你手牌中的所有随从牌获得+2/+2。」断言：卡表数值、手里的随从加 2/2（法术不加）、加过的打出去带着加成、冒烟。
internal static class AV_130Proof
{
    private const string Id = "AV_130";

    [GroupProof("card-AV_130")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "AV_130e");
        Numbers();
        BuffsHandMinionsOnly();
        BuffCarriesOnPlay();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 9 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1,
            $"Legionnaire is a 6 mana 9/3 neutral common with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void BuffsHandMinionsOnly()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Boar, Id, MechanicProof.Ogre);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 3);
        var boar = MechanicProof.InHand(player, MechanicProof.Boar);
        var ogre = MechanicProof.InHand(player, MechanicProof.Ogre);
        Check(boar[GameTag.ATK] == 3 && boar[GameTag.HEALTH] == 3 && ogre[GameTag.ATK] == 8 && ogre[GameTag.HEALTH] == 9,
            $"hand minions got +2/+2: Boar {boar[GameTag.ATK]}/{boar[GameTag.HEALTH]}, Ogre {ogre[GameTag.ATK]}/{ogre[GameTag.HEALTH]}");
        Check(player.HandZone.Count(p => p.Card.Type == CardType.SPELL && p.Cost != p.Card.Cost) == 0,
            "no spells in hand were changed");
    }

    private static void BuffCarriesOnPlay()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Boar, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 3);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        Check(player.BoardZone.Count(m => m.Card.Id == MechanicProof.Boar) == 1
            && player.BoardZone.Last(m => m.Card.Id == MechanicProof.Boar).AttackDamage == 3,
            $"the buffed Boar comes down with the buff: {string.Join(", ", player.BoardZone.Select(m => m.Card.Id + " " + m.AttackDamage + "/" + m.Health))}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("legionnaire", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Legionnaire was played in the smoke games");
        Console.WriteLine("  Legionnaire was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
