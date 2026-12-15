using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 瓦斯坦恩·鹿盔（WON_345，引擎文件 Sets/League/WON_345.cs）：6 费 3/6 的中立传说随从，
// 「亡语：从你的牌库中召唤一个嘲讽随从。」断言：卡表数值、牌库里的嘲讽随从被招募出来（原实体）、
// 牌库里没有嘲讽就不召唤、满场不召唤、冒烟。牌库里的嘲讽随从用 CS2_179（3/5 嘲讽）。
internal static class WON_345Proof
{
    private const string Id = "WON_345";

    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-WON_345")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        RecruitsTheTauntFromDeck();
        NoTauntNothingHappens();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1,
            $"Valstann Staghelm is a 6 mana 3/6 neutral legendary with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(Cards.FromId(MechanicProof.Taunt)[GameTag.TAUNT] == 1, "the deck recruit (CS2_179) has Taunt");
    }

    private static void RecruitsTheTauntFromDeck()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Taunt, MechanicProof.Wisp), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.DeckZone.Count == deckBefore - 1 && player.BoardZone.Count == 1
            && player.BoardZone[0].Card.Id == MechanicProof.Taunt && player.BoardZone[0].Health == 5,
            $"the Taunt minion was recruited out of the deck at full health ({deckBefore} -> {player.DeckZone.Count}): {Board(player)}");
    }

    private static void NoTauntNothingHappens()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Wisp), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.BoardZone.Count == 0 && !player.DeckZone.Any(c => c.Card.Id == MechanicProof.Taunt),
            $"no Taunt in the deck: nothing recruited (deck {player.DeckZone.Count})");
    }

    private static void FullBoard()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Taunt), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers)
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull, $"full board: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.BoardZone.Count == 7 && player.DeckZone.Count == deckBefore - 1
            && player.BoardZone.Any(m => m.Card.Id == MechanicProof.Taunt && m.Health == 5),
            $"WON_345's own death frees a slot: the Taunt minion is recruited into it (deck {deckBefore} -> {player.DeckZone.Count})");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("valstann-staghelm", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Valstann Staghelm was played in the smoke games");
        Console.WriteLine("  Valstann Staghelm was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
