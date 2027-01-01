// 海盗帕奇斯（CFM_637）专属 proof：双复制召唤、无海盗不召唤、场满留守。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 海盗帕奇斯（CFM_637，登记在 CardSets/GangsCardsGen.cs）：1 费 1/1 冲锋海盗，
// 「在你打出一张海盗牌后，从你的牌库中召唤这张随从。」
// 断言：打出海盗后两张牌库复制各自触发、都上场、都吃宝藏经销商的 +1 攻击（召唤事件逐次发）；
// 打出海盗以外的牌不召唤；场上满员时帕奇斯留在牌库。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CFM_637Proof
{
    private const string Id = "CFM_637";
    private const string Pirate = "VAC_926t";     // 坠落的伊利达雷，1 费 1/1 冲锋海盗，无战吼副作用
    private const string Filler = "CS2_023";      // 奥术智慧，法术填充

    [GroupProof("card-CFM_637")]
    internal static void Run()
    {
        Proof.Check(Cards.FromId(Id).Implemented, Id + " has a behaviour");
        Numbers();
        TwoCopiesSummonAndBuff();
        NoSummonWithoutPirate();
        BoardFullStaysInDeck();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Proof.Check(card.Cost == 1 && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 1
            && card.IsRace(Race.PIRATE),
            $"Patches the Pirate is a 1 mana 1/1 Pirate: cost {card.Cost} atk {card[GameTag.ATK]} "
            + $"health {card[GameTag.HEALTH]} race {card[GameTag.CARDRACE]}");
    }

    // 两张复制：打出一个海盗，两张帕奇斯各自从牌库上场，各自吃 +1 攻击。
    private static void TwoCopiesSummonAndBuff()
    {
        var deck = System.Linq.Enumerable.Repeat(Cards.FromId(Id), 2)
            .Concat(System.Linq.Enumerable.Repeat(Cards.FromId(Filler), 28)).ToList();
        var game = MechanicProof.NewGame(deck, MechanicProof.Deck());
        var player = game.Player1;
        LeagueCardsProof.Summon(player, "TOY_518");   // 宝藏经销商：召唤海盗后 +1 攻击
        MechanicProof.SetHand(player, Pirate);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Pirate));
        Proof.Check(player.BoardZone.Count(c => c.Card.Id == Id) == 2,
            "both deck copies of Patches answer the played pirate: "
            + player.BoardZone.Count(c => c.Card.Id == Id) + " on board");
        Proof.Check(player.DeckZone.Count(c => c.Card.Id == Id) == 0,
            "the deck holds no Patches after the trigger");
        foreach (var m in player.BoardZone.Where(c => c.Card.Id == Id))
        {
            Proof.Check(m[GameTag.ATK] == 2 && m[GameTag.HEALTH] == 1,
                $"each summoned Patches carries the +1 attack: {m[GameTag.ATK]}/{m[GameTag.HEALTH]}");
            Proof.Check(!m.IsExhausted,
                $"each Patches is ready to attack through Charge: exhausted={m.IsExhausted} hasCharge={m.HasCharge}");
        }
    }

    private static void NoSummonWithoutPirate()
    {
        var deck = System.Linq.Enumerable.Repeat(Cards.FromId(Id), 2)
            .Concat(System.Linq.Enumerable.Repeat(Cards.FromId(Filler), 28)).ToList();
        var game = MechanicProof.NewGame(deck, MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, "CS2_168");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, "CS2_168"));
        Proof.Check(player.BoardZone.Count(c => c.Card.Id == Id) == 0,
            "playing a non-pirate leaves Patches in the deck");
        Proof.Check(player.DeckZone.Count(c => c.Card.Id == Id) == 2,
            "both copies remain in the deck");
    }

    private static void BoardFullStaysInDeck()
    {
        var deck = System.Linq.Enumerable.Repeat(Cards.FromId(Id), 2)
            .Concat(System.Linq.Enumerable.Repeat(Cards.FromId(Filler), 28)).ToList();
        var game = MechanicProof.NewGame(deck, MechanicProof.Deck());
        var player = game.Player1;
        for (var i = 0; i < 6; i++)
            LeagueCardsProof.Summon(player, "CS2_168");
        MechanicProof.SetHand(player, Pirate);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Pirate));
        Proof.Check(player.BoardZone.Count == 7, "setup: the played pirate fills the board to 7");
        Proof.Check(player.DeckZone.Count(c => c.Card.Id == Id) == 2,
            "a full board keeps both copies in the deck: " + player.DeckZone.Count(c => c.Card.Id == Id));
    }
}
