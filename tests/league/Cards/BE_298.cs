// 洞见之子（BE_298）的发现续接按实际所选牌读符文，病变虫群同时授予吸血与突袭。
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class BE_298Proof
{
    [GroupProof("card-BE_298")]
    internal static void Run()
    {
        var game = NewGame();
        var player = game.Player1;
        var enemy = LeagueCardsProof.Summon(game.Player2, Ogre);
        SetHand(player, "BE_298");
        Mana(player, 2);
        Play(player, InHand(player, "BE_298"));
        Check(player.Choice != null, "Scion opens its rune discover");
        var offers = player.Choice.Choices;
        // 即使本次随机池恰好给出病变虫群，也只让另一张候选参与，确实覆盖替补路径。
        offers.RemoveAll(id => game.IdEntityDic[id].Card.Id == "EDR_813");
        Check(offers.Count > 0, "a stand-in offer remains");
        var step = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "choice", Choice = "GENERAL",
            Pick = new() { "EDR_813" }, State = ReplayCapture.CaptureState(game) };
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() { step } };
        var report = new ReplayReport();
        var error = ReplayExecute.ExecuteStep(game, record, 0, report, null);
        Check(error == null && report.RetriedSteps.Contains(1), "restore the rune offer before answering: " + error);
        var scion = player.BoardZone[0];
        Check(scion.HasLifeSteal && scion.IsRush && scion[GameTag.REBORN] == 0
            && player.HandZone.Any(card => card.Card.Id == "EDR_813"), "Blood and Unholy apply without Frost");
        var attack = Find(player, PlayerTaskType.MINION_ATTACK, scion, enemy);
        Check(Find(player, PlayerTaskType.MINION_ATTACK, scion, game.Player2.Hero) == null,
            "Rush never permits an entry-turn hero attack");
        Check(attack != null && game.Process(attack), "the Scion can rush a minion immediately");
    }
}
