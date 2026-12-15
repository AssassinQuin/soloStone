using System;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 阿努比萨斯战争使者（ULD_183，引擎文件 Sets/League/ULD_183.cs，登记在 LeagueCards.cs）：9 费 9/6 的中立普通随从，
// 「亡语：使你手牌中的所有随从牌获得+3/+3。」断言：卡表数值、手里的随从加 3/3、冒烟。
internal static class ULD_183Proof
{
    private const string Id = "ULD_183";

    [GroupProof("card-ULD_183")]
    internal static void Run()
    {
        Check(Cards.FromId(Id).Implemented, "Anubisath Warbringer has a behaviour");
        Check(Cards.FromId("ULD_183e").Implemented && Cards.FromId("ULD_183e").Power?.Enchant != null, "Anubisath Power (ULD_183e) carries the +3/+3 enchant");
        Numbers();
        BuffsHandMinions();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 9 && card[GameTag.ATK] == 9 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1,
            $"Anubisath Warbringer is a 9 mana 9/6 neutral common with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void BuffsHandMinions()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Boar, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 9);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        var boar = MechanicProof.InHand(player, MechanicProof.Boar);
        Check(boar[GameTag.ATK] == 4 && boar[GameTag.HEALTH] == 4,
            $"the hand Boar got +3/+3: {boar[GameTag.ATK]}/{boar[GameTag.HEALTH]}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("anubisath-warbringer", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Anubisath Warbringer was played in the smoke games");
        Console.WriteLine("  Anubisath Warbringer was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
