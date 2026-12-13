using System;
using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
// 厄运信天翁（DRG_071）的行为（M3 第一批任务 3）：亡语把两只 1/1 信天翁（DRG_071t）洗进对面牌库。
// 登记在 Sets/DRG/DragonsCards.cs。照钢铁战蝎 Iron Juggernaut（GVG_056）的 AddCardTo(OP_DECK) 写。
internal static class LeagueAlbatrossProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("albatross")]
    internal static void Run()
    {
        Stats();
        DeathrattleShufflesTwoTokens();
        Console.WriteLine("PASS albatross: the deathrattle shuffles two 1/1 Albatross into the opponent's deck only");
    }

    // 卡面数值与卡表一致：DRG_071 是 3 费 4/3，DRG_071t 是 1 费 1/1 白板。
    private static void Stats()
    {
        var albatross = Cards.FromId("DRG_071");
        Check(albatross.Cost == 3 && albatross.ATK == 4 && albatross.Health == 3, "Bad Luck Albatross is a 3-cost 4/3");
        Check(albatross.Implemented, "Bad Luck Albatross is implemented");
        var token = Cards.FromId("DRG_071t");
        Check(token.Cost == 1 && token.ATK == 1 && token.Health == 1, "the Albatross token is a 1-cost 1/1");
        Check(token.Implemented, "the Albatross token is implemented");
    }

    // 自己的 Albatross 死掉：对面牌库 +2、都是 DRG_071t；自己牌库不变。
    // 双方牌库用不同的卡（对面 30 张野猪），「牌库里没有整张信天翁」这条断言才有意义。
    private static void DeathrattleShufflesTwoTokens()
    {
        var game = LeagueCardsProof.NewGame(false,
            Enumerable.Repeat(Cards.FromId("DRG_071"), 30),
            Enumerable.Repeat(Cards.FromId("SW_075"), 30));
        var mine = game.Player1;
        var theirs = game.Player2;
        int myDeckBefore = mine.DeckZone.Count;
        int theirDeckBefore = theirs.DeckZone.Count;
        var albatross = LeagueCardsProof.Summon(mine, "DRG_071");
        albatross.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
        Check(theirs.DeckZone.Count == theirDeckBefore + 2, "the opponent's deck gains two cards");
        Check(theirs.DeckZone.Count(c => c.Card.Id == "DRG_071t") == 2, "both added cards are Albatross tokens");
        Check(theirs.DeckZone.All(c => c.Card.Id != "DRG_071"), "no full Albatross enters the opponent's deck");
        Check(mine.DeckZone.Count == myDeckBefore, "the own deck is unchanged");
    }
}
