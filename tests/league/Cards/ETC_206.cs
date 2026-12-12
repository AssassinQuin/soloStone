using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 巅峰无限（ETC_206，引擎文件 Sets/League/ETC_206.cs）：2 费法师法术。
// 「发现一张法术牌。使其费用减少（1）点。压轴：在本回合结束时，将此牌移回你的手牌。」
internal static class ETC_206Proof
{
    private const string Id = "ETC_206";

    [GroupProof("card-ETC_206")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Card card = Cards.FromId(Id);
        Check(card.Cost == 2 && card.Type == CardType.SPELL && card.Class == CardClass.MAGE && card[GameTag.ELITE] == 1,
            $"2 mana Mage spell, legendary: {card.Cost} mana, {card.Type}, {card.Class}, elite {card[GameTag.ELITE]}");
        DiscoverThenEndTurn(true);
        DiscoverThenEndTurn(false);
    }

    // 发现一张法术，到手时减过（1）费；压轴打出的，回合结束时这张牌回到手牌，不压轴的不回。
    private static void DiscoverThenEndTurn(bool finale)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, finale ? 2 : 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        int offers = MechanicProof.PendingOptions(game, player);
        Check(offers >= 1 && offers <= 3, $"the Discover is pending with {offers} offers");
        var offered = MechanicProof.Answer(game, player);
        Check(offered.Card.Type == CardType.SPELL, "the discovered card is a spell: " + offered.Card.Id);
        var chosen = player.HandZone.Single(c => c.Id == offered.Id);
        int printed = Cards.FromId(chosen.Card.Id).Cost;
        Check(chosen.Cost == printed - 1, $"the discovered spell is in hand and costs (1) less: {printed} -> {chosen.Cost}");
        int hand = player.HandZone.Count;
        MechanicProof.EndTurn(player);
        bool back = player.HandZone.Any(c => c.Card.Id == Id);
        Check(back == finale && player.HandZone.Count == hand + (finale ? 1 : 0),
            $"{(finale ? "spent every mana: it returns to hand at end of turn" : "mana left: it does not return")}: hand {hand} -> {player.HandZone.Count}, back {back}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
