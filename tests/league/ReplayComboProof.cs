// 用匿名对局核对先授予亡语、再攻击、最后按死亡历史复活的连续结算。
using System.IO;
using System.Linq;
using LeagueSim;
using static MechanicProof;

internal static class ReplayComboProof
{
    [GroupProof("replay-combo")]
    internal static void Run()
    {
        CheckFinalRandom();
        var pirates = NewGame();
        var owner = pirates.Player1;
        var cannon = LeagueCardsProof.Summon(owner, "GVG_075");
        SetHand(owner, "CAP_107");
        Mana(owner, 2);
        Check(DeckScripting.PlantBottom(pirates, 1, new[] { "CFM_637", "CFM_637" }), "two deck summons");
        // 记录中火炮长下在船载火炮右侧，MechanicProof.Play 默认选择最左格。
        Check(pirates.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(owner,
            InHand(owner, "CAP_107"), zonePosition: 1)), "play the pirate to the right of the cannon");
        Check(owner.BoardZone.Select(m => m.Card.Id).SequenceEqual(new[] { cannon.Card.Id, "CAP_107", "CFM_637", "CFM_637" })
            && pirates.Player2.Hero.Damage == 6, "pirates enter on the right and each summon fires the cannon: "
            + string.Join(",", owner.BoardZone.Select(m => m.Card.Id)) + " damage=" + pirates.Player2.Hero.Damage);
        var record = ReplayJson.Read(File.ReadAllText(DeckList.FindFile(
            "data/replay-records/records/game-2026_12_22_21_37_51-01.json")));
        var report = ReplayPlayer.Replay(record, false, true);
        Check(report.Retries.Any(n => n.StartsWith("step 32: inferred BE_017t6"))
            && !report.ResyncedSteps.Contains(34) && !report.SkippedSteps.Contains(33),
            "the granted deathrattle on the attacking Reveler must kill the Imp and trigger its deathrattle: "
            + string.Join(" / ", report.Mismatches.Take(2)));
    }

    private static void CheckFinalRandom()
    {
        var game = NewGame();
        SetHand(game.Player1, "CS2_025");
        Mana(game.Player1, 10);
        LeagueCardsProof.Summon(game.Player2, "CS2_200");
        var step = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "option", Block = "PLAY",
            State = ReplayCapture.CaptureState(game),
            Source = new() { Player = 1, Pos = 1, Kind = "SPELL", Zone = "HAND", Card = "CS2_025" } };
        var history = new ReplayRecord { LocalPlayer = 1, Steps = new() { step } };
        var reference = game.CloneExact();
        ReplayRetry.BurnRandom(reference, 1);
        Play(reference.Player1, InHand(reference.Player1, "CS2_025"));
        history.Final = ReplayCapture.CaptureState(reference);
        var snapshots = new System.Collections.Generic.List<Snapshot> { new() { Game = game, StepIndex = 0 } };
        var report = new ReplayReport { StepsClean = 1, FirstPassActions = 1 };
        Check(ReplayRetry.RetryFinal(history, report, snapshots, 0) != null
            && report.RetriedSteps.Contains(1) && report.FirstPassActions == 0 && report.StepsClean == 0,
            "a final random action is verified against its complete outcome and counted as a retry");
        history.Final.P1.Hero.Armor++;
        Check(ReplayRetry.RetryFinal(history, new ReplayReport(), snapshots, 0) == null,
            "a random stream cannot excuse a different armor value");
    }
}
