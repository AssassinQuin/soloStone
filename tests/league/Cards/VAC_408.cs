// 观赏鸟类（VAC_408，引擎文件 Sets/League/Hunter.cs）：猎人法术，「从你的牌库中发现一张随从牌。
// 使其所有的复制获得+2/+1（无论它们在哪）。」
// 断言：卡表数值；牌库发现按身份聚合选项；选中的复制进手、牌库里的复制带 +2/+1、抽出来也是 6/6；
// 「无论它们在哪」跟身份走——之后变形出的复制（后台保镖战吼）进场即挂 VAC_408e，同为 6/6。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

internal static class VAC_408Proof
{
    private const string Id = "VAC_408";
    private const string JAM = "JAM_014";          // 后台保镖，4 费 4/5 嘲讽，战吼变形友方随从为自己的复制
    private const string Wisp = "CS2_168";         // 小精灵，1/1——变形目标
    private const string Filler = "CS2_023";       // 奥术智慧，法术填充，不污染随从身份选项

    [GroupProof("card-VAC_408")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DiscoversByIdentityAndBuffsCopies();
        TransformCopyIsBuffedToo();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Proof.Check(card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.HUNTER
            && card[GameTag.DISCOVER] == 1,
            $"Birdwatching is a 2 mana Hunter spell with Discover: cost {card.Cost}, class {card.Class}");
        Proof.Check(Cards.FromId(JAM).Cost == 4 && Cards.FromId(JAM)[GameTag.ATK] == 4
            && Cards.FromId(JAM)[GameTag.HEALTH] == 5,
            "Backstage Bouncer is a 4 mana 4/5 (buffed copies should read 6/6)");
    }

    // 牌库只有后台保镖一个随从身份（两个复制合成一个选项）；答完复制进手、牌库复制与抽出的复制都 6/6。
    private static void DiscoversByIdentityAndBuffsCopies()
    {
        var deck = System.Linq.Enumerable.Repeat(Cards.FromId(JAM), 2)
            .Concat(System.Linq.Enumerable.Repeat(Cards.FromId(Filler), 28)).ToList();
        var game = MechanicProof.NewGame(deck, MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Proof.Check(MechanicProof.PendingOptions(game, player) == 1,
            "the two deck copies offer one identity option");
        var picked = MechanicProof.Answer(game, player, prefer: c => c.Card.Id == JAM);
        Proof.Check(picked.Card.Id == JAM, "Backstage Bouncer was picked");
        var inHand = player.HandZone.Single(c => c.Card.Id == JAM);
        Proof.Check(inHand[GameTag.ATK] == 6 && inHand[GameTag.HEALTH] == 6,
            $"the added hand copy reads 6/6: {inHand[GameTag.ATK]}/{inHand[GameTag.HEALTH]}");
        Proof.Check(player.DeckZone.Count(c => c.Card.Id == JAM) == 2,
            "the deck keeps both copies: " + player.DeckZone.Count(c => c.Card.Id == JAM));
        Proof.Check(player.DeckZone.All(c => c.Card.Id != JAM || (c[GameTag.ATK] == 6 && c[GameTag.HEALTH] == 6)),
            "every deck copy reads 6/6");
        IPlayable drawn;
        do { drawn = Generic.Draw(player); }
        while (drawn.Card.Id != JAM && player.DeckZone.Count > 0);
        Proof.Check(drawn.Card.Id == JAM && drawn[GameTag.ATK] == 6 && drawn[GameTag.HEALTH] == 6,
            $"the drawn copy reads 6/6: {drawn.Card.Id} {drawn[GameTag.ATK]}/{drawn[GameTag.HEALTH]}");
    }

    // 「无论它们在哪」跟身份走：答完之后战吼变形出的复制（区内换装进场）也要挂 VAC_408e。
    private static void TransformCopyIsBuffedToo()
    {
        var deck = System.Linq.Enumerable.Repeat(Cards.FromId(JAM), 2)
            .Concat(System.Linq.Enumerable.Repeat(Cards.FromId(Filler), 28)).ToList();
        var game = MechanicProof.NewGame(deck, MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Answer(game, player, prefer: c => c.Card.Id == JAM);
        LeagueCardsProof.Summon(player, Wisp);
        Proof.Check(player.BoardZone.Single(c => c.Card.Id == Wisp).Health == 1,
            "setup: a 1/1 Wisp is on the board");
        // 打出手里的后台保镖，战吼把小精灵变形为本随从的复制。
        MechanicProof.Play(player, MechanicProof.InHand(player, JAM), player.BoardZone.Single(c => c.Card.Id == Wisp));
        Proof.Check(player.BoardZone.Count(c => c.Card.Id == JAM) == 2,
            "the Wisp became a copy of Backstage Bouncer");
        foreach (var m in player.BoardZone.Where(c => c.Card.Id == JAM))
            Proof.Check(m[GameTag.ATK] == 6 && m[GameTag.HEALTH] == 6,
                $"every on-board copy carries +2/+1: {m[GameTag.ATK]}/{m[GameTag.HEALTH]}");
    }
}
