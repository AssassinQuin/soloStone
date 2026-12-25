using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 香甜的灵力瓜（BOT_404，dbf 48524，行为在引擎文件 Sets/League/BOT_404.cs）：4 费德鲁伊史诗法术。
// 卡表文本「从你的牌库中抽一张 7、8、9 和 10 费的随从牌。」——旧实现只抽 7/8/9；
// 这组断言钉住四档全抽，以及某一档没有随从时只少抽那一档。
internal static class BOT_404Proof
{
    private const string Id = "BOT_404";
    // 七费随从 AT_018、九费随从 EX1_560、十费随从 NEW1_030、八费随从 NEW1_010（卡表现值各 7/9/10/8 费）
    private const string Cost7 = "AT_018";
    private const string Cost8 = "NEW1_010";
    private const string Cost9 = "EX1_560";
    private const string Cost10 = "NEW1_030";

    [GroupProof("card-BOT_404")]
    internal static void Run()
    {
        var card = Cards.FromId(Id);
        Check(card != null, "the base card is in the registry");
        Check(card.Type == CardType.SPELL && card.Cost == 4,
            $"Juicy Psychmelon is a 4 mana spell: {card.Cost} mana");
        DrawsAllFourCostTiers();
        MissingTierDrawsOnlyExisting();
    }

    private static void DrawsAllFourCostTiers()
    {
        var deck = MechanicProof.Deck(Cost7, Cost8, Cost9, Cost10);
        var game = MechanicProof.NewGame(deck, MechanicProof.Deck());
        var p1 = game.Player1;
        MechanicProof.SetHand(p1, Id);
        int deckBefore = p1.DeckZone.Count;
        MechanicProof.Mana(p1, 10);
        MechanicProof.Play(p1, MechanicProof.InHand(p1, Id));
        Check(p1.DeckZone.Count == deckBefore - 4,
            $"the spell drew four minions: deck {deckBefore} -> {p1.DeckZone.Count}");
        Check(p1.HandZone.Select(c => c.Card.Cost).OrderBy(c => c).SequenceEqual(new[] { 7, 8, 9, 10 }),
            "the hand holds one 7, 8, 9 and 10-Cost minion: "
            + string.Join(",", p1.HandZone.Select(c => c.Card.Cost)));
    }

    private static void MissingTierDrawsOnlyExisting()
    {
        var deck = MechanicProof.Deck(Cost7, Cost8, Cost9);   // 牌库里没有 10 费随从
        var game = MechanicProof.NewGame(deck, MechanicProof.Deck());
        var p1 = game.Player1;
        MechanicProof.SetHand(p1, Id);
        int deckBefore = p1.DeckZone.Count;
        MechanicProof.Mana(p1, 10);
        MechanicProof.Play(p1, MechanicProof.InHand(p1, Id));
        Check(p1.DeckZone.Count == deckBefore - 3 && game.State != State.COMPLETE,
            $"without a 10-Cost minion only three are drawn: deck {deckBefore} -> {p1.DeckZone.Count}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
