using System;
using System.Linq;
using SabberStoneCore.Model;
// 空降歹徒（DRG_056）的行为（M3 第一批任务 2）：打出一张海盗后，把它从手牌召唤上场。
// 登记在 Sets/DRG/DragonsCards.cs。触发器照海盗帕奇斯 Patches（CFM_637）的形状，区从牌库换成手牌。
internal static class LeagueParachuteBrigandProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("parachute-brigand")]
    internal static void Run()
    {
        Stats();
        SummonedAfterFriendlyPirate();
        NotTriggeredByNonPirate();
        NotTriggeredWhenNotInHand();
        Console.WriteLine("PASS parachute brigand: it summons itself from hand after a friendly Pirate is played,"
            + " only from hand and only for Pirates");
    }

    // 卡面数值与卡表一致（2 费 2/2 海盗）。
    private static void Stats()
    {
        var card = Cards.FromId("DRG_056");
        Check(card.Cost == 2 && card.ATK == 2 && card.Health == 2, "Parachute Brigand is a 2-cost 2/2");
        Check(card.Implemented, "Parachute Brigand is implemented");
    }

    // 手里有 Brigand，打出另一张海盗（Sky Raider）：Brigand 上场、离开手牌，场上共两个随从。
    private static void SummonedAfterFriendlyPirate()
    {
        var game = LeagueCardsProof.NewGame(false, "DRG_056");
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "DRG_056", "DRG_024");
        LeagueCardsProof.Play(game, "DRG_024");
        Check(player.BoardZone.Count == 2, "playing a Pirate summons the Brigand from hand (two minions on board)");
        Check(player.BoardZone.Any(m => m.Card.Id == "DRG_056"), "the Brigand itself is on board");
        Check(!player.HandZone.Any(c => c.Card.Id == "DRG_056"), "the Brigand left the hand");
    }

    // 手里有 Brigand，打出非海盗（埃尔文野猪）：不触发，Brigand 留在手牌。
    private static void NotTriggeredByNonPirate()
    {
        var game = LeagueCardsProof.NewGame(false, "DRG_056");
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "DRG_056", "SW_075");
        LeagueCardsProof.Play(game, "SW_075");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == "SW_075",
            "playing a non-Pirate does not summon the Brigand");
        Check(player.HandZone.Any(c => c.Card.Id == "DRG_056"), "the Brigand stays in hand");
    }

    // 打出 Brigand 自己：只算正常上场，不多召。之后再打出海盗：也不从牌库多召（触发只在手牌）。
    private static void NotTriggeredWhenNotInHand()
    {
        var game = LeagueCardsProof.NewGame(false, "DRG_056");
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "DRG_056", "DRG_024");
        LeagueCardsProof.Play(game, "DRG_056");
        Check(player.BoardZone.Count == 1, "playing the Brigand itself summons nothing extra");
        LeagueCardsProof.Play(game, "DRG_024");
        Check(player.BoardZone.Count == 2 && player.BoardZone.Count(m => m.Card.Id == "DRG_056") == 1,
            "a later Pirate does not summon another Brigand from the deck");
    }
}
