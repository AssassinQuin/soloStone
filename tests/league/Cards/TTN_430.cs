using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 造物协议（TTN_430，引擎文件 Sets/League/TTN_430.cs）：2 费牧师法术；熔锻版 TTN_430t。
// 「发现你牌库里的一张随从牌的复制。熔锻：再获取一张复制。」熔锻本身的规则在 ForgeProof。
internal static class TTN_430Proof
{
    private const string Id = "TTN_430";
    private const string Forged = "TTN_430t";
    private const string Fireball = "CS2_029";

    [GroupProof("card-TTN_430")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Forged);
        Card card = Cards.FromId(Id);
        Check(card.Cost == 2 && card.Type == CardType.SPELL && card.Class == CardClass.PRIEST && card.ForgeTarget == Forged,
            $"2 mana Priest spell that forges into TTN_430t: {card.Cost} mana, {card.Type}, {card.Class}, forge {card.ForgeTarget}");
        Check(Cards.FromId(Forged).Cost == 2 && Cards.FromId(Forged).ForgeTarget == null, "the Forged version is a 2 mana spell with no further Forge");
        DiscoverCopies(1);
        DiscoverCopies(2);
        NoMinionInDeck();
    }

    // 牌库里四种随从牌（开局发牌之后）：三个选项都是牌库里的随从；选中的是复制，牌库不动；熔锻版给两张。
    private static void DiscoverCopies(int copies)
    {
        string played = copies == 1 ? Id : Forged;
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp,
            MechanicProof.Raptor, MechanicProof.Ogre, MechanicProof.Taunt), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, played);
        int deck = player.DeckZone.Count;
        var inDeck = player.DeckZone.Select(c => c.Card.Id).Distinct().ToArray();
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, played));
        Check(MechanicProof.PendingOptions(game, player) == 3, "three minion cards from the deck are offered");
        // 卡面说「发现」：选完发「在你发现一张牌后」，带着选中的那张（两个版本各钉一次）。
        var listener = new MechanicProof.DiscoverListener(player);
        var offered = MechanicProof.AnswerRaisesDiscoverEvent(game, player, listener);
        listener.Remove();
        Check(inDeck.Contains(offered.Card.Id) && offered.Card.Type == CardType.MINION, "the offered cards are minions from the deck: " + offered.Card.Id);
        Check(player.HandZone.Count == copies && player.HandZone.All(c => c.Card.Id == offered.Card.Id),
            $"{played}: {copies} cop{(copies == 1 ? "y" : "ies")} of the chosen card in hand: {string.Join(",", MechanicProof.Hand(player))}");
        Check(player.DeckZone.Count == deck, $"it was a copy, the deck is untouched: {player.DeckZone.Count}");
    }

    private static void NoMinionInDeck()
    {
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId(Fireball), 30), Enumerable.Repeat(Cards.FromId(Fireball), 30));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == 0 && player.HandZone.Count == 0, "no minion in the deck: no choice opens and nothing is added");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
