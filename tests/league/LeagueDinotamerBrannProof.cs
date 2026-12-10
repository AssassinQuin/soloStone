using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
// 恐龙驯师布莱恩（ULD_156）的行为（M3 第一批任务 5）：牌库无重复时战吼召唤 King Krush（EX1_543，8/8 冲锋）。
// 登记在 Sets/ULDUM/UldumCards.cs。高地判断复用 Reno 的 SelfCondition.IsNoDupeInDeck。
internal static class LeagueDinotamerBrannProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("dinotamer-brann")]
    internal static void Run()
    {
        Stats();
        SummonsKrushWithNoDuplicates();
        NothingWithDuplicates();
        Console.WriteLine("PASS dinotamer brann: with a no-duplicate deck the battlecry summons the 8/8 Charge King"
            + " Krush, with duplicates it summons nothing");
    }

    // 卡面数值与卡表一致（7 费 2/4）。
    private static void Stats()
    {
        var card = Cards.FromId("ULD_156");
        Check(card.Cost == 7 && card.ATK == 2 && card.Health == 4, "Dinotamer Brann is a 7-cost 2/4");
        Check(card.Implemented, "Dinotamer Brann is implemented");
    }

    // 牌库 30 张互不相同：召唤 King Krush，8/8 冲锋。
    private static void SummonsKrushWithNoDuplicates()
    {
        var noDupes = Cards.All
            .Where(c => c.Collectible && c.Implemented && c.Type == CardType.MINION && c.Set == CardSet.EXPERT1)
            .Take(29)
            .ToList();
        noDupes.Add(Cards.FromId("ULD_156"));
        Check(noDupes.Count == 30 && noDupes.GroupBy(c => c.Id).All(g => g.Count() == 1),
            "the test deck really has no duplicates");
        var game = LeagueCardsProof.NewGame(false, noDupes,
            Enumerable.Repeat(Cards.FromId("SW_075"), 30), new[] {"ULD_156"});
        var player = game.Player1;
        player.BaseMana = 10;
        LeagueCardsProof.Play(game, "ULD_156");
        Check(player.BoardZone.Count == 2, "Brann and one summoned minion are on board");
        var krush = player.BoardZone.FirstOrDefault(m => m.Card.Id == "EX1_543");
        Check(krush != null, "the summoned minion is King Krush");
        Check(krush != null && krush.AttackDamage == 8 && krush.Health == 8, "King Krush is an 8/8");
        Check(krush != null && krush[GameTag.CHARGE] == 1, "King Krush has Charge");
    }

    // 牌库 30 张全相同：不召唤。
    private static void NothingWithDuplicates()
    {
        var game = LeagueCardsProof.NewGame(false,
            Enumerable.Repeat(Cards.FromId("SW_075"), 30),
            Enumerable.Repeat(Cards.FromId("SW_075"), 30), new[] {"ULD_156"});
        var player = game.Player1;
        player.BaseMana = 10;
        LeagueCardsProof.Play(game, "ULD_156");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == "ULD_156",
            "with duplicates in deck the battlecry summons nothing");
    }
}
