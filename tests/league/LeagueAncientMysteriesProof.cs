using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
// 远古之谜（ULD_726）的行为（M3 第一批任务 6）：从牌库抽一张奥秘，它变成 0 费。
// 登记在 Sets/ULDUM/UldumCards.cs。抽特定实体照 Fracking 的 Generic.Draw，置 0 费照 Far Sight 的
// AddAuraEffect(STACK) 链，效果用 Effects.SetCost(0)。
internal static class LeagueAncientMysteriesProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("ancient-mysteries")]
    internal static void Run()
    {
        Stats();
        DrawsASecretAtZero();
        NothingWithoutASecret();
        Console.WriteLine("PASS ancient mysteries: it draws a Secret from the deck and that Secret costs zero;"
            + " with no Secret in deck it draws nothing");
    }

    // 卡面数值与卡表一致（2 费法师法术）。
    private static void Stats()
    {
        var card = Cards.FromId("ULD_726");
        Check(card.Cost == 2 && card.Type == CardType.SPELL, "Ancient Mysteries is a 2-cost spell");
        Check(card.Implemented, "Ancient Mysteries is implemented");
    }

    // 牌库里有奥秘：抽上来、牌库少一张、抽到的奥秘当前费用是 0。
    private static void DrawsASecretAtZero()
    {
        var secret = Cards.All.First(c => c[GameTag.SECRET] == 1 && c.Collectible && c.Set == CardSet.EXPERT1);
        var deck = Enumerable.Repeat(Cards.FromId("SW_075"), 28).ToList();
        deck.Add(secret);
        deck.Add(secret);
        var game = LeagueCardsProof.NewGame(false, deck,
            Enumerable.Repeat(Cards.FromId("SW_075"), 30), new[] {"ULD_726"});
        var player = game.Player1;
        int deckBefore = player.DeckZone.Count;
        int handBefore = player.HandZone.Count;
        LeagueCardsProof.Play(game, "ULD_726");
        Check(player.HandZone.Count == handBefore, "hand size is unchanged (played one, drew one)");
        Check(player.DeckZone.Count == deckBefore - 1, "the deck lost one card");
        var drawn = player.HandZone.FirstOrDefault(p => p.Card.Id == secret.Id);
        Check(drawn != null, "the drawn card is the Secret");
        Check(drawn != null && drawn[GameTag.SECRET] == 1, "the drawn card really is a Secret");
        Check(drawn != null && drawn[GameTag.COST] == 0, "the drawn Secret costs zero");
    }

    // 牌库里没奥秘：不抽牌、不抛异常。
    private static void NothingWithoutASecret()
    {
        var game = LeagueCardsProof.NewGame(false,
            Enumerable.Repeat(Cards.FromId("SW_075"), 30),
            Enumerable.Repeat(Cards.FromId("SW_075"), 30), new[] {"ULD_726"});
        var player = game.Player1;
        int handBefore = player.HandZone.Count;
        LeagueCardsProof.Play(game, "ULD_726");
        Check(player.HandZone.Count == handBefore - 1, "no card is drawn when the deck holds no Secret");
    }
}
