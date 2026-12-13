using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
// 火焰之灾祸（ULD_717）的行为（M3 第一批任务 7）：毁灭自己的所有随从，每毁灭一个就随机毁灭一个敌方随从。
// 登记在 Sets/ULDUM/UldumCards.cs。毁灭场上随从走 DestroyTask 的死亡管线，随机挑走 DestroyRandomTargets。
internal static class LeaguePlagueOfFlamesProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("plague-of-flames")]
    internal static void Run()
    {
        Stats();
        TradesOwnBoardIntoRandomEnemies();
        NothingWithAnEmptyBoard();
        Console.WriteLine("PASS plague of flames: it destroys all friendly minions and that many random enemy"
            + " minions, and nothing at all with an empty board");
    }

    // 卡面数值与卡表一致（1 费术士法术）。
    private static void Stats()
    {
        var card = Cards.FromId("ULD_717");
        Check(card.Cost == 1 && card.Type == CardType.SPELL, "Plague of Flames is a 1-cost spell");
        Check(card.Implemented, "Plague of Flames is implemented");
    }

    // 己方 2 个、敌方 3 个随从：己方全灭，敌方恰好死 2 个剩 1 个。
    private static void TradesOwnBoardIntoRandomEnemies()
    {
        var game = LeagueCardsProof.NewGame(false, "ULD_717");
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "ULD_717");
        player.BaseMana = 10;
        for (int i = 0; i < 2; i++) LeagueCardsProof.Summon(player, "SW_075");
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(game.Player2, "SW_075");
        LeagueCardsProof.Play(game, "ULD_717");
        Check(player.BoardZone.Count == 0, "all friendly minions are destroyed");
        Check(game.Player2.BoardZone.Count == 1, "exactly two enemy minions are destroyed");
    }

    // 己方空场：对面一个也不死。
    private static void NothingWithAnEmptyBoard()
    {
        var game = LeagueCardsProof.NewGame(false, "ULD_717");
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "ULD_717");
        player.BaseMana = 10;
        LeagueCardsProof.Summon(game.Player2, "SW_075");
        LeagueCardsProof.Summon(game.Player2, "SW_075");
        LeagueCardsProof.Play(game, "ULD_717");
        Check(player.BoardZone.Count == 0, "the friendly board stays empty");
        Check(game.Player2.BoardZone.Count == 2, "no enemy minion dies with an empty friendly board");
    }
}
