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

        // 探底差异①（深海来客 TSC_940）：-3 减费直接挂在牌库那张实体上，替身和摆进底段的真牌都可能带着
        // 它；记录点名换体成新卡时减费要照新卡的印刷费搬过去（12_15_19_00_38-22 第 71 步：护甲恰好多 3）。
        var dredge = NewGame();
        var digger = dredge.Player2;
        Mana(digger, 10);
        Check(DeckScripting.PlantBottom(dredge, 2, new[] { "UNG_830" }), "a real card sits at the deck bottom");
        var bound = digger.DeckZone[0];
        Generic.AddEnchantmentBlock(dredge, Cards.FromId("TSC_940e2"), digger.Hero, bound);
        Check(bound.Cost == bound.Card.Cost - 3, "From the Depths discounted the deck card");
        var offer = SabberStoneCore.Model.Entities.Entity.FromCard(digger, Cards.FromId("CS2_200"));
        offer[DiscoverRealRules.BoundEntity] = bound.Id;
        ReplaySubstitute.PrepareBoundEntity(dredge, digger, offer.Id, "GDB_142");
        Check(digger.DeckZone[0].Card.Id == "GDB_142"
            && digger.DeckZone[0].Cost == Cards.FromId("GDB_142").Cost - 3,
            "the bound deck card keeps its replay-invisible discount through the reveal swap");
        var clean = digger.DeckZone[1];
        var plainOffer = SabberStoneCore.Model.Entities.Entity.FromCard(digger, Cards.FromId("CS2_200"));
        plainOffer[DiscoverRealRules.BoundEntity] = clean.Id;
        ReplaySubstitute.PrepareBoundEntity(dredge, digger, plainOffer.Id, "GDB_142");
        Check(digger.DeckZone[1].Card.Id == "GDB_142" && digger.DeckZone[1].Cost == Cards.FromId("GDB_142").Cost,
            "an undiscounted deck card still swaps cleanly at the new card's printed cost");

        // 探底差异②（萨维斯 EDR_856）：牌库里的加成重演看不见，摆位种出来的手牌打出时是白板——present
        // 路登记进替身账，AdoptPlayedStandIn 照记录贴身材（12_25_18_57_05-03 第 33 步：4/4 对记录 6/6）。
        var planted = NewGame();
        EndTurn(planted.Player1);
        var taker = planted.Player2;
        SetHand(taker, "CS2_200");
        Mana(taker, 10);
        var playRecord = new ReplayRecord { LocalPlayer = 1, Steps = new()
        {
            new StepInfo { Actor = 2, Turn = planted.Turn, Kind = "option", Block = "PLAY",
                Source = new() { Player = 2, Zone = "HAND", Kind = "MINION", Pos = 1, Card = "CS2_200" },
                State = ReplayCapture.CaptureState(planted) },
            new StepInfo { Actor = 2, Turn = planted.Turn + 1, Kind = "option",
                State = ReplayCapture.CaptureState(planted) }
        } };
        playRecord.Steps[1].State.P2.Board = new()
        {
            new MinionState { Card = "CS2_200", Kind = "MINION", Attack = 6, Health = 6 }
        };
        ReplaySubstitute.EnsureHandCard(planted, playRecord, 0, new ReplayReport());
        Play(taker, InHand(taker, "CS2_200"));
        Check(taker.BoardZone[0].AttackDamage == 6 && taker.BoardZone[0].Health == 7,
            "the deck-planted card enters as a vanilla body");
        ReplaySubstitute.AdoptPlayedStandIn(planted, playRecord, 0, new ReplayReport());
        Check(taker.BoardZone[0].AttackDamage == 6 && taker.BoardZone[0].Health == 6,
            "the deck-planted stand-in is fitted to the record's played body");
    }
}
