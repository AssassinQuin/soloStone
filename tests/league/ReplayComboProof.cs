// 用匿名对局核对先授予亡语、再攻击、最后按死亡历史复活的连续结算。
using System.IO;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using static MechanicProof;

internal static class ReplayComboProof
{
    [GroupProof("replay-combo")]
    internal static void Run()
    {
        CheckFinalRandom();
        CheckDomainMasteryOrder();
        CheckTwoCopiesDomainThenMastery();
        CheckSurvivorsFitRecord();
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

    // 同目标的连续激活、首次过渡不可见且领域/操纵都可用时（推断原本落空，本地玩家的挂起选择留到
    // 后面答，顺序颠倒）：下一步同一来源同一目标且动了对方场面，则本步是领域。
    private static void CheckDomainMasteryOrder()
    {
        var seq = NewGame();
        var owner = seq.Player1;
        var nzoth = LeagueCardsProof.Summon(owner, "BE_017");
        LeagueCardsProof.Summon(owner, "UNG_830");
        LeagueCardsProof.Summon(seq.Player2, "CS2_200");
        Mana(owner, 10);
        Check(OldGodRules.Activate(owner, nzoth), "activate the Old God with both targeted branches available");
        var target = new EntityRef { Player = 1, Zone = "PLAY", Kind = "MINION", Pos = 2, Card = "UNG_830" };
        var source = new EntityRef { Player = 1, Zone = "PLAY", Kind = "MINION", Pos = 1, Card = "BE_017" };
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new()
        {
            new StepInfo { Actor = 1, Turn = seq.Turn, Kind = "option", Block = "PLAY", Source = source, Target = target,
                State = ReplayCapture.CaptureState(seq) },
            new StepInfo { Actor = 1, Turn = seq.Turn, Kind = "option", Block = "PLAY", Source = source, Target = target,
                State = ReplayCapture.CaptureState(seq) }
        } };
        record.Final = ReplayCapture.CaptureState(seq);
        record.Final.P2.Board.Clear();
        Check(ReplayExecute.LegacyNzothBranch(record, 0, seq) == "BE_017t6",
            "an invisible targeted activation whose next same-target activation moves the enemy board infers the domain");
        record.Final.P2.Board = record.Steps[1].State.P2.Board;
        Check(ReplayExecute.LegacyNzothBranch(record, 0, seq) == null,
            "the look-ahead stays off when the following transition does not touch the enemy board");
    }

    // 两只复制体先后对同一目标领域、操纵：下一步的激活来自同卡的另一只也算；本步自己的过渡就动了对方场面
    // 的定向激活是操纵（目标带着授予的亡语和自己的亡语一起触发）。
    private static void CheckTwoCopiesDomainThenMastery()
    {
        var seq = NewGame();
        var owner = seq.Player1;
        var first = LeagueCardsProof.Summon(owner, "BE_017");
        LeagueCardsProof.Summon(owner, "BE_017");
        LeagueCardsProof.Summon(owner, "UNG_830");
        LeagueCardsProof.Summon(seq.Player2, "CS2_200");
        Mana(owner, 10);
        Check(OldGodRules.Activate(owner, first), "activate the first copy with both targeted branches available");
        var target = new EntityRef { Player = 1, Zone = "PLAY", Kind = "MINION", Pos = 3, Card = "UNG_830" };
        var before = ReplayCapture.CaptureState(seq);
        var cleared = ReplayCapture.CaptureState(seq);
        cleared.P2.Board.Clear();
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new()
        {
            new StepInfo { Actor = 1, Turn = seq.Turn, Kind = "option", Block = "PLAY", Target = target, State = before,
                Source = new() { Player = 1, Zone = "PLAY", Kind = "MINION", Pos = 1, Card = "BE_017" } },
            new StepInfo { Actor = 1, Turn = seq.Turn, Kind = "option", Block = "PLAY", Target = target, State = before,
                Source = new() { Player = 1, Zone = "PLAY", Kind = "MINION", Pos = 2, Card = "BE_017" } },
            new StepInfo { Actor = 1, Turn = seq.Turn, Kind = "end_turn", State = cleared }
        } };
        record.Final = cleared;
        Check(ReplayExecute.LegacyNzothBranch(record, 0, seq) == "BE_017t6",
            "the other copy's same-target activation that moves the enemy board still makes this step the domain");
        Check(ReplayExecute.LegacyNzothBranch(record, 1, seq) == "BE_017t4",
            "a targeted activation whose own transition clears the enemy board is the mastery");
    }

    // 同卡古神复制体被移走一只时按记录后文挑候选（SurvivorsFitRecord）：幸存体的已用掩码要走得通后面的
    // 移走和激活。
    private static void CheckSurvivorsFitRecord()
    {
        var game = NewGame();
        var used = (SabberStoneCore.Enums.GameTag)32700;   // OldGodRules 的已用掩码（按数值取，同 NzothProof）
        var a = LeagueCardsProof.Summon(game.Player1, "BE_017");
        var b = LeagueCardsProof.Summon(game.Player1, "BE_017");
        var two = ReplayCapture.CaptureState(game);
        var one = ReplayCapture.CaptureState(game);
        one.P1.Board.RemoveAt(1);
        var source = new EntityRef { Player = 1, Zone = "PLAY", Kind = "MINION", Pos = 1, Card = "BE_017" };
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new()
        {
            new StepInfo { Actor = 2, Turn = game.Turn, Kind = "block", Block = "PLAY", State = two },
            new StepInfo { Actor = 2, Turn = game.Turn, Kind = "end_turn", State = two },
            new StepInfo { Actor = 1, Turn = game.Turn + 1, Kind = "option", Block = "PLAY", Source = source, Branch = "BE_017t3", State = one },
            new StepInfo { Actor = 1, Turn = game.Turn + 1, Kind = "option", Block = "PLAY", Source = source, Branch = "BE_017t6", State = one }
        } };
        a[used] = 10; b[used] = 5;   // 一只用过军团+操纵，另一只用过召唤+领域：留下前者走得通
        Check(ReplayExecute.SurvivorsFitRecord(game, record, 0),
            "keeping the body that has not used the call and the domain fits the record");
        a[used] = 12; b[used] = 5;   // 两只都用过领域：召唤之后领域认不回去
        Check(!ReplayExecute.SurvivorsFitRecord(game, record, 0),
            "no survivor can answer the call and then the domain");
    }
}
