using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks.PlayerTasks;

// 用感知宝珠验证撤销后的选择样本，再用合成决定验证引擎拒绝的路径。
internal static class AuditRetryProof
{
    private const string Sphere = "SCH_259", Bury = "SCH_259t";
    private const string Raptor = "CS2_172", Ogre = "CS2_200";

    [GroupProof("audit-retry")]
    internal static void Run()
    {
        CheckBranch(bury: true);
        CheckBranch(bury: false);
        CheckBranch(bury: true, nameless: true);
        CheckRejectedAnswer();
        CheckMap();
        CheckRewindEvidence();
        CheckBand();
        CheckCrossTypeDeckReplacement();
        var batch = ProofScaffold.NewGame(CardClass.MAGE);
        var deck = batch.Player1.DeckZone;
        int size = deck.Count;
        string[] additions = { "CFM_637", "CFM_637" };
        for (int pass = 0; pass < 2; pass++)
            MechanicProof.Check(DeckScripting.PlantBottom(batch, 1, additions) && deck.Count == size
                && deck[0].Id != deck[1].Id && deck[0].Card.Id == additions[0] && deck[1].Card.Id == additions[1]
                && deck.Count(c => c.Card.Id == additions[0]) == 2, "each copy gets a distinct deck slot without duplication across retries");
        CheckCorruptedPick();
        CheckCostEvidence();
        CheckBoardRepair();
        CheckHiddenCharge();
        CheckSurvivingRush();
        CheckSleepingSurvivor();
        CheckLocationCooldown();
        CheckSummonSurvivors();
        CheckTitanSummon();
        CheckOverloadBalance();
        CheckWeaponResidual();
        CheckMagneticPosition();
        CheckDuplicatePlacement();
        CheckPotion();
        var game = MechanicProof.NewGame();
        LeagueCardsProof.Summon(game.Player1, "SC_412");
        game.DeathProcessingAndAuraUpdate();
        var fitted = ReplaySubstitute.FitZilliax(game.Player1, new MinionState { Attack = 4, Health = 5 });
        MechanicProof.Check(fitted?.ATK == 3 && fitted.Health == 5 && fitted.Power?.Aura != null,
            "the existing attack aura is not part of the assembled modules");
    }

    private static void CheckPotion()
    {
        const string id = "JAIL_504t3p";
        var game = MechanicProof.NewGame();
        var owner = game.Player1;
        MechanicProof.SetHand(owner, id, id);
        MechanicProof.Mana(owner, 5);
        var step = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "option", Block = "PLAY",
            Source = new() { Player = 1, Zone = "HAND", Card = id, Kind = "SPELL", Pos = 2 },
            Target = new() { Player = 2, Zone = "PLAY", Card = game.Player2.Hero.Card.Id, Kind = "HERO" },
            State = ReplayCapture.CaptureState(game) };
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() { step } };
        var actual = game.CloneExact();
        var caster = actual.Player1;
        Generic.ChangeEntityBlock(caster, caster.HandZone[1],
            GeneratedDefinitionRules.Potion(Cards.FromId("CFM_621t2"), Cards.FromId("CFM_621t3")), false);
        MechanicProof.Check(Generic.PlayCard(caster, caster.HandZone[1], actual.Player2.Hero), "reference potion plays");
        record.Final = ReplayCapture.CaptureState(actual);
        var report = new ReplayReport();
        var verified = ReplayRetry.FitPotion(game, record, 0, report);
        MechanicProof.Check(verified != null && report.InferredPotionSteps.SetEquals(new[] { 1 })
            && report.RetriedSteps.Contains(1) && owner.HandZone.Count == 2 && owner.RemainingMana == 5
            && !owner.HandZone[1].Card.MustHaveTargetToPlay && !verified.Player1.HandZone[0].Card.MustHaveTargetToPlay,
            "fit only the recorded slot, never mutate the original game");
        MechanicProof.Check(ReplayRetry.FitPotion(verified, record, 0, new ReplayReport()) == null,
            "matching natural recipe does not count as an inference");
        MechanicProof.Check(ReplayExecute.ExecuteStep(verified, record, 0, null, null) == null
            && ReplayState.CompareState(verified, record.Final, 1).Count == 0, "verified recipe reproduces damage and armor");
        record.Source = new SourceInfo { Session = "solostone" };
        MechanicProof.Check(ReplayRetry.FitPotion(game, record, 0, new ReplayReport()) == null,
            "engine records keep the original ingredients");
        record.Source = null;
        record.Final.P1.ManaLeft = 0;
        MechanicProof.Check(ReplayRetry.FitPotion(game, record, 0, new ReplayReport()) == null,
            "a plausible target cannot excuse a different mana balance");
    }

    private static void CheckDuplicatePlacement()
    {
        MinionState Body(bool spent) => new() { Card = Raptor, Kind = "MINION", Exhausted = spent };
        StateInfo Board(params MinionState[] slots) => new() { Turn = 5, P1 = new() { Board = slots.ToList() } };
        var play = new StepInfo { Actor = 1, Turn = 5, Kind = "block", Block = "PLAY", State = Board(Body(false)),
            Source = new() { Zone = "HAND", Kind = "MINION", Card = Raptor } };
        var record = new ReplayRecord { Steps = new() { play }, Final = Board(Body(false), Body(true)) };
        int? Slot() => ReplayMatch.PlayedZonePosition(record, 0);
        MechanicProof.Check(Slot() == 1, "keep the ready original on the left");
        play.Position = 1;
        MechanicProof.Check(Slot() == 0, "explicit positions override exhaustion");
        play.Position = null;
        record.Final.Turn++;
        MechanicProof.Check(Slot() == 0, "attack readiness cannot identify a survivor across turns");
        record.Final = Board(Body(true), Body(false));
        MechanicProof.Check(Slot() == 0, "keep the ready original on the right");
        play.State.P1.Board[0].Attack = 4;
        play.State.P1.Board[0].Health = 4;
        record.Final = Board(new() { Card = Raptor, Kind = "MINION", Attack = 4, Health = 4 },
            new() { Card = Raptor, Kind = "MINION", Attack = 6, Health = 6 });
        MechanicProof.Check(Slot() == 1, "equal readiness preserves the original body");
        record.Final.P1.Board[1].Exhausted = true;
        record.Final.P1.Board.Reverse();
        MechanicProof.Check(Slot() == 0, "an original on the right stays there");
    }

    private static void CheckMagneticPosition()
    {
        MinionState Mech(int n) => new() { Card = "GVG_044", Kind = "MINION", Attack = n, Health = n };
        StateInfo Board(int a, int b) => new() { Turn = 4, P1 = new() { Board = new() { Mech(a), Mech(b) } } };
        var play = new StepInfo { Actor = 1, Turn = 4, Kind = "block", Block = "PLAY", State = Board(1, 1),
            Source = new() { Zone = "HAND", Kind = "MINION", Card = "TTN_719t7" } };
        var record = new ReplayRecord { Steps = new() { play }, Final = Board(1, 2) };
        MechanicProof.Check(ReplayMatch.MagneticPosition(record, 0) == 1, "the second of two identical hosts grew");
        play.Position = 1;
        MechanicProof.Check(ReplayMatch.MagneticPosition(record, 0) == null, "never override a recorded position");
        play.Position = null;
        record.Final = Board(2, 2);
        MechanicProof.Check(ReplayMatch.MagneticPosition(record, 0) == null, "multiple changes are not a known placement");
    }

    private static void CheckWeaponResidual()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, "EX1_567");
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, "EX1_567"));
        var before = ReplayCapture.CaptureState(game);
        var after = ReplayCapture.CaptureState(game);
        before.P1.Weapon.Durability = after.P1.Weapon.Durability = -3;
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() { new() { State = before }, new() { State = after } } };
        var report = new ReplayReport();
        bool Keeps() => ReplayRetry.WeaponResidual(game, record, report, 0, 1)?.Count == 1;
        MechanicProof.Check(!Keeps(), "a new weapon mismatch remains visible");
        report.Ignored.Add("p1.weapon.durability");
        MechanicProof.Check(Keeps(), "the existing identical durability mismatch survives a retry");
        after.P1.Weapon.Durability--;
        MechanicProof.Check(!Keeps(), "an additional weapon use is not the old mismatch");
        after.P1.Weapon.Durability++;
        record.Source = new SourceInfo { Session = "solostone" };
        MechanicProof.Check(!Keeps(), "engine durability stays exact");
    }

    private static void CheckOverloadBalance()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 6);
        player.OverloadLocked = 4;
        var state = ReplayCapture.CaptureState(game);
        state.P1.ManaLeft = 1;
        ReplayResync.Resync(game, state, new ReplayRecord { LocalPlayer = 1 }, new ReplayReport(), null, -1);
        MechanicProof.Check(player.UsedMana == 1 && player.RemainingMana == 1 && player.OverloadLocked == 4,
            "the recorded balance already includes locked crystals");
        state.P1.ManaLeft = 3;
        ReplayResync.RestoreSpentMana(player, state.P1);
        MechanicProof.Check(player.UsedMana == 0 && player.RemainingMana == 2 && player.OverloadLocked == 4,
            "an impossible balance cannot unlock overload");
    }

    private static void CheckTitanSummon()
    {
        var game = MechanicProof.NewGame();
        LeagueCardsProof.Summon(game.Player1, "TTN_429");
        var step = new StepInfo { Actor = 1, Turn = game.Turn, State = ReplayCapture.CaptureState(game),
            Source = new() { Card = "TTN_429", Kind = "MINION", Zone = "PLAY" } };
        var record = new ReplayRecord { Steps = new() { step }, Final = ReplayCapture.CaptureState(game) };
        var added = new MinionState { Card = "ULD_709", Kind = "MINION", Taunt = true };
        record.Final.P1.Board.Add(added);
        bool Evidence() => ReplayExecute.ShowsHeroesSummon(record, 0);
        MechanicProof.Check(Evidence(), "the added six-cost Taunt is not a copy of either board");
        added.Taunt = false;
        MechanicProof.Check(!Evidence(), "six mana alone is insufficient");
        added.Taunt = true;
        step.Target = new() { Card = Raptor };
        MechanicProof.Check(!Evidence(), "never override a named target");
        step.Target = null;
        record.Source = new SourceInfo { Session = "solostone" };
        MechanicProof.Check(!Evidence(), "no inference for engine records");
        record.Source = null;
        step.State.P2.Board.Add(added);
        record.Final.P2.Board.Add(added);
        MechanicProof.Check(!Evidence(), "a potential copy source is ambiguous");
    }

    private static void CheckLocationCooldown()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var location = (BoardObject)Entity.FromCard(player, Cards.FromId("VAC_522"));
        player.BoardZone.Add(location);
        var use = new StepInfo { Actor = 1, Block = "PLAY", Turn = game.Turn, State = ReplayCapture.CaptureState(game),
            Source = new() { Player = 1, Card = location.Card.Id, Kind = "LOCATION", Zone = "PLAY", Pos = 2 } };
        var record = new ReplayRecord { LocalPlayer = 2, Steps = new() { new(), use } };
        void Repair() => ReplayResync.ResyncBoard(player, 1, use.State.P1.Board, null, record, 0);
        location[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
        location[GameTag.EXHAUSTED] = 1;
        Repair();
        MechanicProof.Check(!LocationRules.CanActivate(player, location, null), "a different slot cannot reopen a location");
        use.Source.Pos = 1;
        record.Source = new SourceInfo { Session = "solostone" };
        Repair();
        MechanicProof.Check(!LocationRules.CanActivate(player, location, null), "engine records cannot infer a reopen");
        record.Source = null;
        Repair();
        MechanicProof.Check(LocationRules.CanActivate(player, location, null), "an explicit ready activation restores both cooldown tags");
    }

    private static void CheckSleepingSurvivor()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Damage(game, LeagueCardsProof.Summon(player, "SW_323"), 99);
        var body = player.BoardZone[0];
        void LoseWisp() => MechanicProof.Damage(game, LeagueCardsProof.Summon(player, MechanicProof.Wisp), 99);
        LoseWisp();
        var record = new ReplayRecord { Steps = new() { new() { State = ReplayCapture.CaptureState(game) } } };
        var want = ReplayCapture.CaptureState(game).P1.Board;
        want.Add(new() { Kind = "MINION", Card = Ogre, Attack = 6, Health = 7 });
        ReplayResync.ResyncBoard(player, 1, want, null, record, 0);
        MechanicProof.Check(player.BoardZone[0] == body && body.IsDormant, "repair keeps the sleeping entity");
        for (int i = 0; i < 3; i++) LoseWisp();
        MechanicProof.Check(body.IsDormant, "repair does not advance the counter");
        LoseWisp();
        MechanicProof.Check(!body.IsDormant, "the death before repair still counts toward awakening");
    }

    private static void CheckSummonSurvivors()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Ogre);
        var original = LeagueCardsProof.Summon(player, "REV_015");
        original.AttackableByRush = false;
        game.RushMinions.Remove(original.Id);
        var trial = game.CloneExact();
        var owner = trial.Player1;
        var fresh = LeagueCardsProof.Summon(owner, "REV_015");
        var want = ReplayCapture.CaptureState(trial).P1.Board;
        ReplayRetry.AlignSummonSurvivors(player, owner, want);
        MechanicProof.Check(owner.BoardZone[2] == fresh, "ambiguous copies stay in place");
        want.Insert(0, want[2]);
        want.RemoveAt(3);
        ReplayRetry.AlignSummonSurvivors(player, owner, want);
        MechanicProof.Check(owner.BoardZone[0] == fresh && fresh.AttackableByRush
            && owner.BoardZone[2].Id == original.Id && !owner.BoardZone[2].AttackableByRush,
            "the original follows its surviving neighbor and keeps hero attack eligibility");
    }

    private static void CheckSurvivingRush()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, "REV_015");
        var old = player.BoardZone[0];
        old.BoardEntryTurn = game.Turn - 1;
        old.AttackableByRush = false;
        game.RushMinions.Remove(old.Id);
        var now = ReplayCapture.CaptureState(game);
        var previous = ReplayCapture.CaptureState(game);
        previous.Turn--;
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() {
            new() { Turn = previous.Turn, State = previous }, new() { Turn = now.Turn, State = now } } };
        now.P1.Board.Insert(0, new() { Card = Ogre, Kind = "MINION", Attack = 6, Health = 7 });
        ReplayResync.ResyncBoard(player, 1, now.P1.Board, null, record, 0);
        MechanicProof.Check(player.BoardZone[1] == old && !old.AttackableByRush,
            "a unique Rush survivor does not re-enter play during board repair");
        LeagueCardsProof.Summon(player, "REV_015");
        ReplayResync.ResyncBoard(player, 1, now.P1.Board, null, record, 0);
        MechanicProof.Check(player.BoardZone[1] == old && !old.AttackableByRush,
            "a fresh Rush duplicate cannot replace a proven survivor");
        previous.P1.Board.Clear();
        now.P1.Board.RemoveAt(0);
        ReplayResync.ResyncBoard(player, 1, now.P1.Board, null, record, 0);
        MechanicProof.Check(player.BoardZone[0] != old && player.BoardZone[0].AttackableByRush,
            "without earlier evidence a newly planted Rush minion cannot attack heroes");
    }

    private static void CheckHiddenCharge()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, "CS2_171");
        var minion = player.BoardZone[0];
        var want = ReplayCapture.CaptureState(game).P1.Board;
        var record = new ReplayRecord { LocalPlayer = 2 };
        void Repair() => ReplayResync.ResyncBoard(player, 1, want, null, record, -1);
        want[0].Exhausted = true;
        Repair();
        MechanicProof.Check(minion.HasCharge && minion.NumAttacksThisTurn == 0 && !minion.IsExhausted,
            "hidden exhaustion cannot spend a Charge attack");
        minion.NumAttacksThisTurn = 1;
        minion.IsExhausted = true;
        want[0].Exhausted = false;
        Repair();
        MechanicProof.Check(minion.NumAttacksThisTurn == 1 && minion.IsExhausted,
            "hidden readiness cannot refund an attack");
        record.Source = new SourceInfo { Session = "solostone" };
        Repair();
        MechanicProof.Check(minion.NumAttacksThisTurn == 0 && !minion.IsExhausted,
            "engine recordings preserve authoritative exhaustion");
        record.Source = null;
        minion.HasCharge = false;
        minion.IsExhausted = true;
        want[0].Exhausted = true;
        Repair();
        MechanicProof.Check(minion.NumAttacksThisTurn == 0 && minion.IsExhausted,
            "summoning sickness is not an attack spent before gaining Charge");
    }

    private static void CheckBoardRepair()
    {
        var game = ProofScaffold.NewGame(CardClass.MAGE);
        var player = game.Player1;
        MinionState Body(string id) => new() { Card = id, Kind = "MINION", Attack = 3, Health = 2 };
        void Repair(params MinionState[] slots) =>
            ReplayResync.ResyncBoard(player, 1, slots.ToList(), null, null, -1);
        const string titan = "TTN_429";
        Repair(Body(Ogre), Body(titan));
        var survivor = player.BoardZone[1];
        survivor[TitanRules.Used] = 2;
        Repair(Body("CS2_231"), Body(titan), Body("CS2_120"));
        MechanicProof.Check(ReferenceEquals(survivor, player.BoardZone[1]) && !TitanRules.Available(player.BoardZone[1]).Contains(1),
            "board repair preserves spent abilities on an identifiable titan");
        Repair(Body(titan), Body(titan));
        MechanicProof.Check(player.BoardZone.All(m => m.Id != survivor.Id), "duplicate slots cannot inherit a guessed identity");
    }

    private static void CheckRewindEvidence()
    {
        StepInfo Step(params string[] cards) => new() { Actor = 1, Turn = 12, Kind = "option",
            State = new StateInfo { P1 = new PlayerState { Hand = cards.ToList() } } };
        var use = Step(Ogre);
        use.Source = new() { Kind = "HERO_POWER", Card = "END_000p" };
        var choice = Step(Ogre, Raptor);
        choice.Kind = "choice";
        choice.Choice = "GENERAL";
        choice.Pick = new() { "SCH_259t" };
        var after = Step(Ogre, Ogre);
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() { use, choice, after } };
        bool Inferred() => ReplayMatch.BronzeReplacedCard(record, 1);
        MechanicProof.Check(Inferred(), "the generated minion alone changed");
        after.State.P1.Hand[1] = Raptor;
        MechanicProof.Check(!Inferred(), "an unchanged hand is ambiguous");
        after.State.P1.Hand[1] = Ogre;
        after.State.P1.Hand[0] = Raptor;
        MechanicProof.Check(!Inferred(), "a changed prefix is not a reroll");
        after.State.P1.Hand[0] = Ogre;
        choice.Pick[0] = "TIME_000ta";
        MechanicProof.Check(!Inferred(), "an explicit keep is never overridden");
        choice.Pick[0] = "SCH_259t";
        record.Source = new SourceInfo { Session = "solostone" };
        MechanicProof.Check(!Inferred(), "engine answers must be exact");
    }

    private static void CheckCrossTypeDeckReplacement()
    {
        foreach (bool top in new[] { true, false })
        {
            var game = ProofScaffold.NewGame(CardClass.MAGE);
            var player = game.Player1;
            var deck = player.DeckZone;
            int size = deck.Count;
            var old = deck[0];
            string[] spell = { "CS2_029" };
            bool ok = top ? DeckScripting.ScriptTop(game, player, spell, new HashSet<int>()) == null
                : DeckScripting.PlantBottom(game, 1, spell);
            var actual = top ? deck.TopCard : deck[0];
            MechanicProof.Check(ok && actual.Card.Id == spell[0] && old.Id == actual.Id
                && !ReferenceEquals(old, actual) && ReferenceEquals(game.IdEntityDic[actual.Id], actual),
                "cross-type positioning moves the registered entity");
            bool rejected = false;
            try { deck.Remove(old); }
            catch (SabberStoneCore.Exceptions.ZoneException) { rejected = true; }
            MechanicProof.Check(rejected && deck.Count == size && deck.Any(c => ReferenceEquals(c, actual)),
                "a stale reference leaves the zone intact");
            var restored = Game.LoadSnapshot(game.SaveSnapshot());
            MechanicProof.Check(restored.Player1.DeckZone.Count == size
                && restored.Player1.DeckZone.Single(c => c.Id == actual.Id).Card.Id == spell[0],
                "cross-type replacement survives snapshot residence validation");
        }
    }

    private static void CheckCorruptedPick()
    {
        var answer = new StepInfo { Kind = "choice", Actor = 2, Turn = 4, Pick = new() { "DMF_054" },
            Draws = new() { new DrawEntry(2, "DMF_054t", DrawEntry.Deck) } };
        var record = new ReplayRecord { Steps = new() {
            new() { Kind = "option", Actor = 2, Turn = 4, Source = new() { Zone = "HAND", Card = "LEG_CS3_028" } }, answer } };
        MechanicProof.Check(ReplayRetry.DeckPick(record, 1)?.Card == "DMF_054", "seed the original spell before corruption");
        answer.Draws[0] = new DrawEntry(2, Ogre, DrawEntry.Deck);
        MechanicProof.Check(!ReplayRetry.DeckPick(record, 1).HasValue, "unrelated forms do not imply corruption");
    }

    private static void CheckCostEvidence()
    {
        StateInfo State(int mana, int left) => new() { Turn = 5, P2 = new PlayerState { Mana = mana, ManaLeft = left } };
        var play = new StepInfo { Actor = 2, Turn = 5, Kind = "block", Block = "PLAY",
            Source = new() { Zone = "HAND", Card = "EX1_164" }, State = State(6, 6) };
        var record = new ReplayRecord { Steps = new() { play }, Final = State(8, 3) };
        MechanicProof.Check(ReplaySubstitute.RecordedPlayCost(record, 0) == null, "ramp is not a discount");
        record.Final = State(6, 3);
        play.Source.Card = "VAC_907";
        MechanicProof.Check(ReplaySubstitute.RecordedPlayCost(record, 0) == null, "hidden mana restoration is not a discount");
        play.Source.Card = Ogre;
        MechanicProof.Check(ReplaySubstitute.RecordedPlayCost(record, 0) == 3, "ordinary payment uses the observed difference");
        var game = ProofScaffold.NewGame(CardClass.MAGE);
        var player = game.Player1;
        MechanicProof.SetHand(player, Ogre);
        MechanicProof.Mana(player, 10);
        var held = MechanicProof.InHand(player, Ogre);
        ReplaySubstitute.MakeAffordable(player, held, Ogre, null, 1, 4);
        MechanicProof.Check(held.Cost == 4, "one two-mana reduction takes six to four");
        MechanicProof.Play(player, held);
        MechanicProof.Check(player.RemainingMana == 6, "the engine pays the adjusted price exactly once");
    }

    private static void CheckBand()
    {
        StepInfo Choice(string id) => new() { Actor = 1, Turn = 10, Kind = "choice", Choice = "GENERAL", Pick = new() { id } };
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() {
            new() { Draws = new() { new DrawEntry(1, "ETC_080") } },
            new() { Actor = 1, Turn = 10, Kind = "option", Source = new() { Zone = "HAND", Card = "ETC_080" } },
            Choice("EX1_561"), Choice("LEG_CS3_031"), new() { Kind = "end_turn" }, Choice(Ogre) } };
        MechanicProof.Check(ReplayOpening.RevealedBand(record, 1).Select(c => c.Id)
            .SequenceEqual(new[] { "EX1_561", "LEG_CS3_031" }), "doubled battlecry reveals two band members");
        record.Steps[0].Draws.Clear();
        MechanicProof.Check(!ReplayOpening.RevealedBand(record, 1).Any(), "a generated manager cannot prove a starting band");
    }

    private static void CheckMap()
    {
        StepInfo Draw(string card) => new() { Actor = 1, Turn = 3, Kind = "choice", Choice = "GENERAL",
            Pick = new() { card }, Draws = new() { new DrawEntry(1, card, DrawEntry.Deck) } };
        var pick = Draw("CFM_630");
        var play = new StepInfo { Actor = 1, Turn = 3, Kind = "option", Source = new() { Zone = "HAND", Card = "CFM_630" } };
        var next = Draw("CORE_EX1_145");
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() {
            new() { Actor = 1, Turn = 3, Kind = "option", Source = new() { Card = "TLC_515" } }, pick, play, next } };
        MechanicProof.Check(ReplayRetry.MapSecondPick(record, 1) == "CORE_EX1_145", "map retains the second deck draw");
        next.Actor = 2;
        MechanicProof.Check(ReplayRetry.MapSecondPick(record, 1) == null, "another player cannot supply the answer");
        next.Actor = 1;
        play.Turn++;
        MechanicProof.Check(ReplayRetry.MapSecondPick(record, 1) == null, "map expires at turn end");
        play.Turn--;
        next.Draws.Clear();
        MechanicProof.Check(ReplayRetry.MapSecondPick(record, 1) == null, "an unrelated choice cannot seed a deck");
        play.Source.Card = "TLC_515";
        record.Steps[1] = Draw("TLC_515");
        record.Steps[3] = Draw("BE_017");
        MechanicProof.Check(ReplayRetry.MapSecondPick(record, 1) == null, "inner map answer belongs to the inner map");
        record.Steps.Add(Draw("DED_004"));
        MechanicProof.Check(ReplayRetry.MapSecondPick(record, 1) == "DED_004", "outer map resolves last");
        record.Steps.Insert(4, next);
        record.Steps.Insert(2, next);
        MechanicProof.Check(ReplayRetry.MapSecondPick(record, 1) == "DED_004", "extra non-draw choices stay separate");
        next.Turn++;
        MechanicProof.Check(ReplayRetry.MapSecondPick(record, 1) == null, "never cross turns between maps");
    }

    private static void CheckBranch(bool bury, bool nameless = false)
    {
        // ScriptTop 从库底找同名牌，首抽必须唯一，才能让宝珠看到与直录相同的两张牌。
        var record = NewRecord(Sphere, nameless ? 4 : bury ? 1 : 2);
        Game game = Open(record);

        var expected = new List<(int Actor, int Turn, int Label, Observation Observation)>();
        Take<PlayCardTask>(Sphere);
        Take<EndTurnTask>();
        Take<EndTurnTask>();

        var choices = Runner.Legal(game);
        var offers = choices.OfType<ChooseTask>().ToArray();
        MechanicProof.Check(offers.Length == 2 && game.IdEntityDic[offers[1].Choices[0]].Card.Id == Bury,
            "the opposing end turn succeeded and opened Sphere's keep/bury choice");
        string keepCard = game.IdEntityDic[offers[0].Choices[0]].Card.Id;
        var kept = game.CloneExact();
        MechanicProof.Check(Runner.Act(kept, Runner.Legal(kept)[0]) && kept.Player1.Hero.Weapon.Durability == 4,
            "the original first answer succeeds and leaves all four durability");
        Take<ChooseTask>(choice: bury ? 1 : 0);
        record.Steps[^1].Pick = null;
        record.Steps[^1].Draws.Clear();
        MechanicProof.Check(game.Player1.Hero.Weapon.Durability == (bury ? 3 : 4),
            "the fixture's recorded successor distinguishes the two successful answers");
        MechanicProof.Check(kept.Player1.HandZone.All(card => card.Card.Id != Raptor)
            && game.Player1.HandZone.Any(card => card.Card.Id == Raptor) == bury,
            "only the alternate answer draws the raptor for the next decision");
        if (bury)
            Take<PlayCardTask>(Raptor);
        else
            Take<EndTurnTask>();
        // 换答之后的那一步日志里没揭晓用的卡（记录侧盲区）：重演做不了这一步。
        if (nameless) record.Steps[^1].Source.Card = null;
        record.Final = ReplayCapture.CaptureState(game);

        var visited = new List<ReplayDecision>();
        var report = ReplayPlayer.Replay(record, verbose: false, continueOnMismatch: true, onDecision: visited.Add);
        var deck = visited.Single(d => d.StepIndex == 0).Game.Player1.DeckZone;
        MechanicProof.Check(deck.TopCard.Card.Id == Ogre && deck[deck.Count - 2].Card.Id == Raptor,
            "scripted opening draw preserves both cards that Sphere can draw");
        if (nameless)
        {
            // 正例：换答把这一步之前的状态对上了就收，这一步交给主循环——它做不了照常记成跳过、照记录校正，
            // 不因为后继执行不了把换对的答整个否掉（否掉了就是一行状态差、换答的决定也不发）。
            var adopted = visited.Where(d => d.StepIndex == 3).ToArray();
            MechanicProof.Check(report.RedoneSteps == 1
                && report.Retries.Count(line => line.Contains("answered with option 2", StringComparison.Ordinal)) == 1
                && report.Mismatches.Count == 1 && report.Mismatches[0].Contains("cannot replay", StringComparison.Ordinal)
                && report.SkippedSteps.Contains(5) && adopted.Length == 2 && AnswerCard(adopted[1]) == Bury,
                "an alternate answer that reproduces the record's next state is kept when the following step cannot be"
                + " replayed: " + string.Join(" | ", report.Mismatches.Concat(report.Retries)));
            return;
        }
        MechanicProof.Check(report.Mismatches.Count == 0 && report.RedoneSteps == (bury ? 1 : 0)
            && report.Retries.Count(line => line.Contains("answered with option 2", StringComparison.Ordinal)) == (bury ? 1 : 0),
            "the replay selects the recorded branch: " + string.Join(" | ", report.Mismatches.Concat(report.Retries)));

        var answers = visited.Where(d => d.StepIndex == 3).ToArray();
        MechanicProof.Check(visited.Count(d => d.StepIndex == 2) == 1
            && answers.Length == (bury ? 2 : 1) && AnswerCard(answers[0]) == keepCard
            && (!bury || AnswerCard(answers[1]) == Bury)
            && visited.Single(d => d.StepIndex == 4).Game.Player1.Hero.Weapon.Durability == (bury ? 3 : 4),
            "only the invalidated answer is republished and its successor sees the adopted outcome");
        CheckSamples(record, expected);

        void Take<T>(string card = null, int choice = 0) where T : PlayerTask
        {
            var legal = Runner.Legal(game);
            int index = typeof(T) == typeof(ChooseTask) ? choice
                : legal.FindIndex(t => t is T && (card == null || t.Source?.Card.Id == card));
            MechanicProof.Check(index >= 0, $"the fixture can take {typeof(T).Name} {card} on turn {game.Turn}");
            Record(game, record, legal, index, expected);
        }
    }

    private static void CheckRejectedAnswer()
    {
        const string opener = "CS2_075";
        var record = NewRecord(opener, 3);
        Game rejected = Open(record);
        Game accepted = Open(record);
        int rejectRoll = rejected.CloneExact().Random.Next();
        Card card = Cards.FromId(opener);
        Power ordinary = card.Power;
        // 测试专用法术用一次随机取数打开两种选择，首条流在真正的 Act 边界拒绝旧式 TARGET。
        card.Power = new Power
        {
            PowerTask = new CustomTask((game, player, source, _, _) =>
            {
                bool reject = game.Random.Next() == rejectRoll;
                Generic.CreateChoiceCards.Invoke(player, source, null,
                    reject ? ChoiceType.TARGET : ChoiceType.GENERAL, ChoiceAction.SUMMON,
                    new[] { Cards.FromId(reject ? Raptor : Ogre) }, null);
            })
        };
        try
        {
            accepted.Random.Next();
            var expected = new List<(int Actor, int Turn, int Label, Observation Observation)>();
            var plays = Runner.Legal(accepted);
            int play = plays.FindIndex(task => task is PlayCardTask && task.Source?.Card.Id == opener);
            MechanicProof.Check(play >= 0, "the fixture can play the test spell on turn one");
            Record(accepted, record, plays, play, expected);
            Record(accepted, record, Runner.Legal(accepted), 0, expected);
            MechanicProof.Check(accepted.Player1.BoardZone.Single().Card.Id == Ogre,
                "the retried choice summons the offered ogre");
            record.Steps[^1].Pick = null;
            record.Final = ReplayCapture.CaptureState(accepted);

            MechanicProof.Check(ReplayExecute.ExecuteStep(rejected, record, 0, null, null) == null,
                "the original spell succeeds and opens the rejectable choice");
            var failed = new List<ReplayDecision>();
            string error = ReplayExecute.ExecuteStep(rejected, record, 1, null, failed.Add);
            MechanicProof.Check(error?.Contains("the engine rejected the action", StringComparison.Ordinal) == true
                && failed.Count == 0, "the first choice reaches Act, is rejected and emits no decision: " + error);

            var visited = new List<ReplayDecision>();
            var report = ReplayPlayer.Replay(record, verbose: false, continueOnMismatch: true, onDecision: visited.Add);
            MechanicProof.Check(report.Mismatches.Count == 0 && report.Retries.Any(line =>
                line.Contains("step 2: matched on retry", StringComparison.Ordinal)),
                "replay retries from before the spell and succeeds: " + string.Join(" | ", report.Mismatches.Concat(report.Retries)));
            MechanicProof.Check(visited.Where(d => d.StepIndex == 1).Select(AnswerCard).SequenceEqual(new[] { Ogre }),
                "the public decision stream contains only the choice accepted by Act");
            CheckSamples(record, expected);
        }
        finally
        {
            card.Power = ordinary;
        }
    }

    private static string AnswerCard(ReplayDecision point) =>
        point.Game.IdEntityDic[((ChooseTask)point.Chosen).Choices.Single()].Card.Id;

    private static void Record(Game game, ReplayRecord record, List<PlayerTask> legal, int index,
        List<(int Actor, int Turn, int Label, Observation Observation)> expected)
    {
        PlayerTask task = legal[index];
        int actor = task.Controller.PlayerId;
        expected.Add((actor, game.Turn, index, Observation.Build(game, task.Controller, legal,
            Archetypes.Profile(record.DeckOf(actor).Cards))));
        record.Steps.Add(RecordedGame.RecordStep(game, task));
    }

    private static void CheckSamples(ReplayRecord record, List<(int Actor, int Turn, int Label, Observation Observation)> expected)
    {
        var result = ReplaySamples.Convert(record, Path.Combine(Path.GetTempPath(), "audit-retry-" + Guid.NewGuid().ToString("N")));
        MechanicProof.Check(result.Skipped == 0, "all the fixture's decisions are sampled: " + string.Join(" | ", result.Notes));
        for (int seat = 1; seat <= 2; seat++)
        {
            using var stream = File.OpenRead(result.Files[seat - 1]);
            var decisions = SampleSet.Read(stream).Games.Single().Decisions;
            var wanted = expected.Where(step => step.Actor == seat).ToArray();
            MechanicProof.Check(decisions.Count == wanted.Length + 1 && decisions[0].Mulligan,
                $"seat {seat} has one mulligan and one sample per accepted recorded step");
            for (int i = 0; i < wanted.Length; i++)
            {
                var want = wanted[i];
                var got = decisions[i + 1];
                var obs = want.Observation;
                MechanicProof.Check(got.Step == i + 1 && got.Turn == want.Turn && got.Label == want.Label
                    && got.ActionCard.SequenceEqual(obs.ActionCard) && got.ActionNum.SequenceEqual(obs.ActionNum)
                    && got.ActionCard2.SequenceEqual(obs.ActionCard2),
                    $"fixture {record.Source.Game}, seat {seat}, decision {i + 1}: the action and legal rows match the accepted branch");
                MechanicProof.Check(got.Card.SequenceEqual(obs.Card) && got.Num.SequenceEqual(obs.Num)
                    && got.Card2.SequenceEqual(obs.Card2) && got.Deck.SequenceEqual(obs.Deck),
                    $"fixture {record.Source.Game}, seat {seat}, decision {i + 1}: the state is from before the accepted action");
            }
        }
    }

    private static ReplayRecord NewRecord(string opener, int number)
    {
        // 首抽必须唯一，才能让 ScriptTop 保留宝珠的两张候选牌。
        var first = new[] { opener, Ogre, Ogre, "CS2_182", Ogre, Raptor, Ogre };
        var second = Enumerable.Repeat(Ogre, 8).ToList();
        return new ReplayRecord
        {
            FormatField = ReplayRecord.Format,
            Source = new SourceInfo { Session = "audit-retry", Game = number },
            FirstPlayer = 1,
            LocalPlayer = 1,
            Players = new() { ["1"] = new() { Hero = "HERO_08" }, ["2"] = new() { Hero = "HERO_08" } },
            Mulligan = new() { ["1"] = Mulligan(first.Take(3)), ["2"] = Mulligan(second.Take(4)) },
            Decks = new() { ["1"] = new() { Cards = first.ToList() }, ["2"] = new() { Cards = second } },
            Steps = new()
        };
    }

    private static Game Open(ReplayRecord record)
    {
        string setup = ReplayOpening.Setup(record, new ReplayReport(), out var game);
        MechanicProof.Check(setup == null, setup);
        for (int i = 0; i < 2; i++)
            MechanicProof.Check(Runner.Act(game, Runner.Legal(game)[^1]), "the fixture keeps its opening cards");
        return game;
    }

    private static MulliganInfo Mulligan(IEnumerable<string> opening) =>
        new() { Opening = opening.ToList(), Keep = opening.ToList(), Draws = new() };
}
