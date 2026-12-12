using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 布吉舞乐（ETC_318，引擎文件 Sets/League/ETC_318.cs）：3 费圣骑士法术。
// 「从你的牌库中召唤两个1费随从。压轴：再召唤一个。」
internal static class ETC_318Proof
{
    private const string Id = "ETC_318";
    private const string Raider = "CS2_168";     // 1 费 2/1 鱼人
    private const string Boar = "CS2_171";       // 1 费 1/1 野兽

    [GroupProof("card-ETC_318")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Card card = Cards.FromId(Id);
        Check(card.Cost == 3 && card.Type == CardType.SPELL && card.Class == CardClass.PALADIN, $"3 mana Paladin spell: {card.Cost} mana, {card.Type}, {card.Class}");
        SummonFromDeck(10, 2);
        SummonFromDeck(3, 3);
    }

    // 牌库里（开局发牌和第一回合抽牌之后）正好有三张 1 费随从：召唤上来的都是 1 费、都是从牌库里来的，压轴多一个。
    private static void SummonFromDeck(int crystals, int expected)
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, Raider, Boar, Raider),
            MechanicProof.Deck());
        var player = game.Player1;
        Check(player.DeckZone.Count(c => c.Card.Cost == 1) == 3, "the deck holds three 1-cost minions");
        MechanicProof.SetHand(player, Id);
        int deck = player.DeckZone.Count;
        MechanicProof.Mana(player, crystals);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var summoned = player.BoardZone.ToArray();
        Check(summoned.Length == expected && summoned.All(m => m.Card.Cost == 1) && player.DeckZone.Count == deck - expected,
            $"{(crystals == 3 ? "spent every mana: three" : "mana left: two")} 1-cost minions come out of the deck: {summoned.Length} summoned, deck {deck} -> {player.DeckZone.Count}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
