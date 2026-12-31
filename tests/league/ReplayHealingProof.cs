// 匿名牌库和泰坦随机召唤的恢复都必须先核对完整可见状态。
using System.Linq;
using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class ReplayHealingProof
{
    [GroupProof("replay-healing")]
    internal static void Run()
    {
        var duplicates = NewGame();
        var left = LeagueCardsProof.Summon(duplicates.Player2, Wisp);
        LeagueCardsProof.Summon(duplicates.Player2, Ogre);
        var right = LeagueCardsProof.Summon(duplicates.Player2, Wisp);
        var options = new[] { left, right }.Select(m => ChooseTask.Pick(duplicates.Player1, m.Id)).ToList();
        var next = ReplayCapture.CaptureState(duplicates);
        next.P2.Board.RemoveAt(2);
        Check(ReplayExecute.UniqueRemoval(duplicates, 1, options, Wisp, next) == options[1],
            "removing the second twin preserves the left neighbor");
        Check(ReplayExecute.UniqueRemoval(duplicates, 1, options, Ogre, next) == null,
            "only an offered target can be inferred");

        var filler = DeckScripting.FillerCard();
        var game = NewGame(Enumerable.Repeat(filler, 30), Enumerable.Repeat(filler, 30));
        var player = game.Player1;
        SetHand(player, "LOE_011");
        Mana(player, 6);
        player.Hero.Damage = 12;
        var play = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "block", Block = "PLAY", Position = 1,
            Source = new() { Player = 1, Kind = "MINION", Zone = "HAND", Pos = 1, Card = "LOE_011" },
            State = ReplayCapture.CaptureState(game) };
        var reference = game.CloneExact();
        Play(reference.Player1, InHand(reference.Player1, "LOE_011"));
        Check(reference.Player1.Hero.Damage == 12, "real duplicate cards block the battlecry");
        reference.Player1.Hero.Damage = 0;
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() { play }, Final = ReplayCapture.CaptureState(reference) };
        var report = new ReplayReport();
        Game TryHeal() => ReplayHealing.TrySingletonHeal(game, record, 0, report);
        record.Source = new SourceInfo { Session = "solostone" };
        Check(TryHeal() == null, "engine decks are never rewritten");
        record.Source = null;
        record.Final.P2.Hero.Armor++;
        Check(TryHeal() == null && report.Retries.Count == 0, "other state differences reject the projected deck");
        record.Final.P2.Hero.Armor--;
        var recovered = TryHeal();
        Check(recovered != null && recovered.Player1.Hero.Damage == 0 && report.RetriedSteps.Contains(1)
            && recovered.Player1.DeckZone.All(c => c.Card.Id == filler.Id) && player.Hero.Damage == 12,
            "heal uses the battlecry and restores every stand-in without changing the original game");
        foreach (var c in player.DeckZone.Take(2)) c.Card = Cards.FromId(Wisp);
        Check(TryHeal() == null, "revealed duplicates cannot be projected away");

        game = NewGame();
        player = game.Player1;
        SetHand(player, "TTN_429");
        Mana(player, 7);
        Play(player, InHand(player, "TTN_429"));
        var use = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "option", Block = "PLAY", Branch = "TTN_429t3",
            Source = new() { Player = 1, Kind = "MINION", Zone = "PLAY", Pos = 1, Card = "TTN_429" },
            State = ReplayCapture.CaptureState(game) };
        var trial = game.CloneExact();
        ReplayRetry.BurnRandom(trial, 3);
        Check(trial.Process(trial.Player1.Options().OfType<TitanTask>().Single(t => t.Ability.Id == use.Branch)),
            "reference titan ability");
        var answer = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "choice", Choice = "GENERAL",
            State = ReplayCapture.CaptureState(trial) };
        record = new ReplayRecord { LocalPlayer = 1, Steps = new() { use, answer } };
        report = new ReplayReport();
        ReplayHealing.MatchTitanSummon(game, record, 0, report);
        Check(ReplayExecute.ExecuteStep(game, record, 0, report, null) == null
            && player.BoardZone.Last().Card.Id == trial.Player1.BoardZone.Last().Card.Id
            && player.BoardZone.Last().HasLifeSteal && player.Choice != null, "summon keeps lifesteal and pending choice");
    }
}
