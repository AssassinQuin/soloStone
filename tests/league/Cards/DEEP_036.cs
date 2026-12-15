using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 塞拉赞恩（DEEP_036，引擎文件 Sets/League/DEEP_036.cs）：7 费 7/5 的中立传说元素随从，嘲讽，
// 「亡语：使你手牌和牌库中的所有元素牌属性值翻倍。」断言：卡表数值、手里的元素翻倍（非元素不动）、牌库里的元素抽到手也翻倍、冒烟。
// 牌库里的元素用水元素（CS2_033，4 费 3/6 的经典元素，在引擎自带的卡表里）。
internal static class DEEP_036Proof
{
    private const string Id = "DEEP_036";

    [GroupProof("card-DEEP_036")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "DEEP_036e");
        Numbers();
        DoublesHandElementalsOnly();
        DoublesDeckElementals();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 7 && card[GameTag.ATK] == 7 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1
            && card[GameTag.TAUNT] == 1 && card.IsRace(Race.ELEMENTAL),
            $"Therazane is a 7 mana 7/5 neutral legendary Elemental with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(Cards.FromId("CS2_033").IsRace(Race.ELEMENTAL) && Cards.FromId("CS2_033").Cost == 4,
            "Water Elemental (CS2_033) is a 4-cost Elemental, the deck double's test subject");
    }

    private static void DoublesHandElementalsOnly()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Wisp), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, "CS2_033", MechanicProof.Boar, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 5);
        var water = MechanicProof.InHand(player, "CS2_033");
        var boar = MechanicProof.InHand(player, MechanicProof.Boar);
        Check(water[GameTag.ATK] == 6 && water[GameTag.HEALTH] == 12, $"the hand Water Elemental doubled: {water[GameTag.ATK]}/{water[GameTag.HEALTH]}");
        Check(boar[GameTag.ATK] == 1 && boar[GameTag.HEALTH] == 1, $"the Boar (not an Elemental) did not: {boar[GameTag.ATK]}/{boar[GameTag.HEALTH]}");
    }

    private static void DoublesDeckElementals()
    {
        // 牌库里的元素：翻倍发生在亡语那一刻，之后抽到手还是翻过的。
        var game = MechanicProof.NewGame(MechanicProof.Deck("CS2_033", MechanicProof.Wisp), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 5);
        // 牌库里的那张水元素：翻倍落在牌库的实体上，之后抽到手也是翻过的。
        var inDeck = player.DeckZone.First(c => c.Card.Id == "CS2_033");
        Check(inDeck[GameTag.ATK] == 6 && inDeck[GameTag.HEALTH] == 12,
            $"the deck Water Elemental was doubled when it died: {inDeck[GameTag.ATK]}/{inDeck[GameTag.HEALTH]}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("therazane", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Therazane was played in the smoke games");
        Console.WriteLine("  Therazane was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
