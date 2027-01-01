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
        VerifyEmptyPendant();
        VerifySecondDredge();
        VerifyDredgeDiscount();
        VerifyGiftEvidence();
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
        int decisions = 0;
        Game TryHeal() => ReplayHealing.TrySingletonHeal(game, record, 0, report, d => {
            decisions++;
            Check(d.Game.Player1.DeckZone.All(c => c.Card.Id == filler.Id), "singleton projection cannot leak to samples");
        });
        record.Source = new SourceInfo { Session = "solostone" };
        Check(TryHeal() == null, "engine decks are never rewritten");
        record.Source = null;
        record.Final.P2.Hero.Armor++;
        Check(TryHeal() == null && report.Retries.Count == 0, "other state differences reject the projected deck");
        record.Final.P2.Hero.Armor--;
        var recovered = TryHeal();
        Check(recovered != null && decisions == 1 && recovered.Player1.Hero.Damage == 0 && report.RetriedSteps.Contains(1)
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

    private static void VerifyGiftEvidence()
    {
        var discover = new StepInfo { Actor = 2, Block = "PLAY", Pick = new() { "TID_714" },
            Source = new() { Player = 2, Zone = "HAND", Card = "EDR_856" }, Draws = new() { new(2, "TID_714") },
            State = new() { P2 = new() { Deck = 15 } } };
        var remove = new StepInfo { Actor = 2, Block = "PLAY",
            Source = new() { Player = 2, Zone = "HAND", Pos = 1, Card = "CORE_CFM_790" },
            State = new() { P2 = new() { Deck = 14, Hand = new() { null, null, null } } } };
        var play = new StepInfo { Actor = 2, Block = "PLAY",
            Source = new() { Player = 2, Kind = "MINION", Zone = "HAND", Pos = 2, Card = "TID_714" },
            State = new() { P2 = new() { Deck = 14, Hand = new() { null, null }, Board = new() } } };
        var after = new StepInfo { State = new() { P2 = new() { Hand = new() { null }, Board = new() {
            new() { Card = "TID_714", Attack = 3, Health = 5, Windfury = true, Shield = true } } } } };
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() { discover, remove, play, after } };
        Check(ReplayExecute.HasShieldGiftEvidence(record, 0), "the picked card moves left when a lower hand slot is played");
        play.Source.Pos = 1;
        Check(!ReplayExecute.HasShieldGiftEvidence(record, 0), "the same card from another slot is insufficient");
        play.Source.Pos = 2;
        after.State.P2.Board[0].Windfury = false;
        Check(!ReplayExecute.HasShieldGiftEvidence(record, 0), "divine shield alone is ambiguous");
    }

    private static void VerifyDredgeDiscount()
    {
        var filler = DeckScripting.FillerCard();
        var game = NewGame(Enumerable.Repeat(filler, 30), Enumerable.Repeat(filler, 30));
        var player = game.Player1;
        SetHand(player, "TSC_940", "TID_714");
        Mana(player, 10);
        Play(player, InHand(player, "TSC_940"));
        Answer(game, player);
        Play(player, InHand(player, "TID_714"));
        var offer = player.Choice.Choices.First();
        ReplaySubstitute.PrepareBoundEntity(game, player, offer, "GDB_142");
        Check(Runner.Act(game, ChooseTask.Pick(player, offer))
            && player.DeckZone.TopCard.Card.Id == "GDB_142"
            && player.Hero.Armor == Cards.FromId("GDB_142").Cost - 3,
            "dredge reads the cost after From the Depths, even when the deck slot was anonymous");
    }

    private static void VerifySecondDredge()
    {
        var filler = DeckScripting.FillerCard();
        var game = NewGame(Enumerable.Repeat(filler, 30), Enumerable.Repeat(filler, 30));
        var player = game.Player1;
        SetHand(player, "TID_714", "TIME_715");
        Mana(player, 10);
        player.ExtraBattlecry = true;
        var play = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "block", Block = "PLAY",
            Pick = new() { "BT_117" }, Position = 1,
            Source = new() { Player = 1, Kind = "MINION", Zone = "HAND", Pos = 1, Card = "TID_714" },
            State = ReplayCapture.CaptureState(game) };
        var reference = game.CloneExact();
        var actor = reference.Player1;
        SabberStoneCore.Actions.Generic.ChangeEntityBlock(actor, actor.DeckZone[0], Cards.FromId("BT_117"), false);
        SabberStoneCore.Actions.Generic.ChangeEntityBlock(actor, actor.DeckZone[1], Cards.FromId("DEEP_010"), false);
        Play(actor, InHand(actor, "TID_714"));
        foreach (var id in new[] { "BT_117", "DEEP_010" })
            Answer(reference, actor, offer => offer.Card.Id == id);
        var draw = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "block", Block = "PLAY",
            Source = new() { Player = 1, Kind = "SPELL", Zone = "HAND", Pos = 1, Card = "TIME_715" },
            Draws = new() { new(1, "DEEP_010"), new(1, "BT_117") }, State = ReplayCapture.CaptureState(reference) };
        var record = new ReplayRecord { LocalPlayer = 2, Steps = new() { play, draw } };
        var report = new ReplayReport();
        var invalid = game.CloneExact();
        draw.Draws.Reverse();
        Check(ReplayHealing.TryDoubleDredge(invalid, record, 0, report) == null && report.Retries.Count == 0,
            "the second draw must be the recorded first dredge");
        draw.Draws.Reverse();
        int decisions = 0;
        var recovered = ReplayHealing.TryDoubleDredge(game, record, 0, report, d => {
            decisions++;
            Check(d.Game.Player1.DeckZone.All(c => c.Card.Id == filler.Id), "future draws cannot leak to samples");
        });
        player = recovered?.Player1;
        Check(player != null && decisions == 1 && report.RetriedSteps.Contains(1)
            && player.Hero.Armor == actor.Hero.Armor && player.DeckZone.TopCard.Card.Id == "DEEP_010"
            && player.DeckZone[player.DeckZone.Count - 2].Card.Id == "BT_117",
            "repeated dredge preserves both costs and puts the last pick on top");
    }

    private static void VerifyEmptyPendant()
    {
        var filler = DeckScripting.FillerCard();
        var game = NewGame(Enumerable.Repeat(filler, 30), Enumerable.Repeat(filler, 30));
        var player = game.Player1;
        SetHand(player, "DEEP_026", Wisp);
        Mana(player, 5);
        player.Hero.Damage = 12;
        var play = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "option", Block = "PLAY",
            Source = new() { Player = 1, Kind = "SPELL", Zone = "HAND", Pos = 1, Card = "DEEP_026" },
            State = ReplayCapture.CaptureState(game) };
        var reference = game.CloneExact();
        foreach (var c in reference.Player1.DeckZone.ToArray())
            SabberStoneCore.Actions.Generic.ChangeEntityBlock(reference.Player1, c, Cards.FromId("CS2_029"), false);
        Play(reference.Player1, InHand(reference.Player1, "DEEP_026"));
        var next = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "option", State = ReplayCapture.CaptureState(reference) };
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() { play, next } };
        var report = new ReplayReport();
        int decisions = 0;
        Game Attempt() => ReplayHealing.TryEmptyPendant(game, record, 0, report, d => {
            decisions++;
            Check(d.Game.Player1.DeckZone.All(c => c.Card.Id == filler.Id), "no borrowed identities in sample");
        });
        play.Pick = new() { Wisp };
        Check(Attempt() == null, "a known pick requires a real offer");
        play.Pick = null;
        next.State.P2.Hero.Armor++;
        Check(Attempt() == null && decisions == 0 && report.Retries.Count == 0, "no recovery on another difference");
        next.State.P2.Hero.Armor--;
        var result = Attempt();
        Check(result != null && decisions == 1 && report.RetriedSteps.Contains(1)
            && result.Player1.Hero.Damage == 12 && result.Player1.HandZone.Count == 1 && player.HandZone.Count == 2
            && result.Player1.DeckZone.Select(c => (c.Id, c.Card.Id)).SequenceEqual(player.DeckZone.Select(c => (c.Id, c.Card.Id))),
            "no minion branch preserves every anonymous slot, identity and order");
        player.DeckZone.First().Card = Cards.FromId(Wisp);
        Check(Attempt() == null, "a known minion blocks the empty projection");
    }
}
