// 重演换候选与插入随从后，检查背刺资格和每个技能实体的已用分支。
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class ReplayBodyProof
{
    [GroupProof("replay-body")]
    internal static void Run()
    {
        foreach (int damage in new[] { 0, 1 })
        {
            var game = NewGame();
            var p = game.Player1;
            var body = LeagueCardsProof.Summon(p, DeckScripting.FillerCard().Id);
            body.AttackDamage = body.BaseHealth = 2;
            body.Damage = damage;
            SetHand(p, "CORE_CS2_072");
            Mana(p, 10);
            ReplayRetry.ReplaceSummonCandidate(p, body, Cards.FromId("BE_017"),
                new MinionState { Card = "BE_017", Kind = "MINION", Attack = 2, Health = 2 - damage });
            foreach (var state in new[] { game, game.CloneExact() })
            {
                var owner = state.Player1;
                var copy = owner.BoardZone[0];
                Check(copy.Card.Id == "BE_017" && copy.AttackDamage == 2 && copy.BaseHealth == 2
                    && copy.Damage == damage, "summon replacement preserves the modified body and actual wound");
                Check(owner.Options().OfType<PlayCardTask>().Any(t => t.Source.Card.Id == "CORE_CS2_072"
                    && t.ActionTarget == copy) == (damage == 0), "Backstab requires an undamaged copy");
            }
        }

        var handGame = NewGame();
        var holder = handGame.Player1;
        SetHand(holder, DeckScripting.FillerCard().Id);
        var held = holder.HandZone[0];
        Generic.AddEnchantmentBlock(handGame, Cards.FromId("DMF_069e"), holder.Hero, held);
        var final = ReplayCapture.CaptureState(handGame);
        final.P1.Hand[0] = "BE_017";
        ReplayState.AlignFinalHand(handGame, new ReplayRecord { LocalPlayer = 1, Final = final }, new ReplayReport());
        Check(holder.HandZone[0].Id == held.Id && holder.HandZone[0] is SabberStoneCore.Model.Entities.Minion revealed
            && revealed.Card.Id == "BE_017" && revealed.AttackDamage == 8 && revealed.BaseHealth == 10,
            "a revealed hand minion retains the +3/+3 grant relative to its own printed stats");

        SetHand(holder, DeckScripting.FillerCard().Id);
        var beforeReveal = ReplayCapture.CaptureState(handGame);
        var reveal = ReplayCapture.CaptureState(handGame);
        reveal.P1.Hand[0] = "BE_017";
        ReplayState.AlignLocalHand(handGame, new ReplayRecord { LocalPlayer = 1,
            Steps = new() { new() { State = beforeReveal }, new() { State = reveal } } }, 1, new ReplayReport());
        Check(holder.HandZone[0] is SabberStoneCore.Model.Entities.Minion plain
            && plain.AttackDamage == 5 && plain.BaseHealth == 7,
            "checking for a buff does not cache the old filler stats on an ordinary reveal");

        var pair = NewGame();
        var left = LeagueCardsProof.Summon(pair.Player2, "BE_017");
        var right = LeagueCardsProof.Summon(pair.Player2, "BE_017");
        var choices = new[] { left, right }.Select(m => ChooseTask.Pick(pair.Player1, m.Id)).ToList();
        var before = ReplayCapture.CaptureState(pair);
        before.P2.Board.Insert(1, new() { Card = Wisp, Kind = "MINION", Attack = 1, Health = 1 });
        var after = ReplayCapture.CaptureState(pair);
        after.P2.Board.RemoveAt(1);
        var three = ReplayCapture.CaptureState(pair);
        three.P2.Board.Add(three.P2.Board[0]);
        Check(ReplayExecute.RemovedFromBoard(three, ReplayCapture.CaptureState(pair))[(2, "BE_017")] == 1,
            "three identical bodies reduced to two means one removal");
        Check(ReplayExecute.UniqueRemoval(pair, 1, choices, "BE_017", after) == null
            && ReplayExecute.UniqueRemoval(pair, 1, choices, "BE_017", after, before) == choices[1],
            "only the first removal supplies evidence for preserving the left twin");

        var cascade = NewGame();
        var caster = cascade.Player1;
        var original = LeagueCardsProof.Summon(caster, "BE_017");
        Check(cascade.Process(Find(caster, PlayerTaskType.ACTIVATE_OLD_GOD, original)), "activate before summoning");
        Answer(cascade, caster, o => o.Card.Id == "BE_017t5");
        var step = new StepInfo { Actor = 1, Kind = "option", Block = "PLAY", State = ReplayCapture.CaptureState(cascade),
            Source = new() { Card = "BE_017", Zone = "PLAY", Kind = "MINION", Pos = 1 } };
        var history = new ReplayRecord { LocalPlayer = 1, Steps = new() { step } };
        original.IsExhausted = true;
        var fresh = LeagueCardsProof.Summon(caster, "BE_017");
        fresh.IsExhausted = false;
        var landed = ReplayCapture.CaptureState(cascade).P1.Board;
        landed.Reverse();
        ReplayResync.ResyncBoard(caster, 1, landed, null, history, 0);
        Check(caster.BoardZone[0] == fresh && caster.BoardZone[1] == original && original.IsExhausted,
            "a newly summoned twin does not inherit the used branch of the exhausted source");

        original.Damage = 6;
        var shifted = ReplayCapture.CaptureState(cascade).P1.Board;
        shifted.Reverse();
        Check(ReplayResync.AdoptBoardOrder(caster, 1, shifted, null, "activation")
            && caster.BoardZone[0] == original && original.Health == 1 && fresh.Health == 7,
            "the wounded source moves with its branch ledger before the next action is compared");
        shifted[1].Health = 4;
        shifted.Reverse();
        Check(!ReplayResync.AdoptBoardOrder(caster, 1, shifted, null, "activation")
            && caster.BoardZone[0] == original, "partial matches do not justify moving duplicate bodies");

        var battle = NewGame();
        var player = battle.Player1;
        var first = LeagueCardsProof.Summon(player, "BE_017");
        var second = LeagueCardsProof.Summon(player, "BE_017");
        Check(battle.Process(Find(player, PlayerTaskType.ACTIVATE_OLD_GOD, first)), "activate first body");
        Answer(battle, player, o => o.Card.Id == "BE_017t5");
        var previous = new StepInfo { Actor = 1, State = ReplayCapture.CaptureState(battle) };
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() { previous } };
        var board = ReplayCapture.CaptureState(battle).P1.Board;
        board.Insert(0, new() { Card = Wisp, Kind = "MINION", Attack = 1, Health = 1 });
        ReplayResync.ResyncBoard(player, 1, board, null, record, 0);
        Check(player.BoardZone[1] == first && player.BoardZone[2] == second
            && OldGodRules.UsedAbilities(first) != 0 && OldGodRules.UsedAbilities(second) == 0,
            "insertion keeps each ability ledger with its own body");
    }
}
