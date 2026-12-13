using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// 一个回合的触发是一个批次：一个触发留下待回答的决定，它后面的触发等答完再结算，回合的其余部分（开局的抽牌、或者下一个回合）也等
// （Actions/TurnStartChoiceRules）。来源是 2026-12-13 那 39,060 局完全可模拟的对战（追踪表第 3 节）：回合开始时感知宝珠（要人答的
// 可挂起效果）、纯净龙巢（旧式的发现）、米斯塔·维斯塔（回合开始时自动施放）排在一起，后者在前者挂着决定时照常执行，
// 三种组合各抛一种异常，7 局没打完；回合结束时旧式的选择活到下一回合的抽牌，是同一条规则的另一半。
// 手写的「回合开始 / 回合结束」触发挂在一个不在场上的实体上，先订阅的先结算（写法同 TitanProof 的监听器）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TurnTriggerBatchProof
{
    private const string Sphere = "SCH_259", NewFate = "SCH_259t";

    [GroupProof("turn-trigger-batch")]
    internal static void Run()
    {
        // 每一段各开各的对局，互不影响：一段里第一条不成立的检查就停那一段，全部段跑完后把各段的失败一起报出来。
        var failures = new List<string>();
        foreach (var (name, section) in new (string, Action)[] {
            ("start: suspended, autoplay, discover", StartSuspendedThenAutoplayAndDiscover),
            ("start: discover, suspended", StartDiscoverThenSuspended),
            ("end: discover, recorder", EndDiscoverThenRecorder),
            ("end: suspended, discover", EndSuspendedThenDiscover),
            ("end: discover, suspended", EndDiscoverThenSuspended),
            ("end: suspended, discover, recorder", EndSuspendedThenDiscoverThenRecorder),
            ("a copy of a waiting game", ACopyCarriesTheHeldBatch) })
        {
            try { section(); }
            catch (Exception error)
            {
                // 一段跑飞了（不是断言不成立）就带上它自己的前几帧。
                var frames = error.GetType() == typeof(Proof.Failure) ? "" : " | " + string.Join(" | ", (error.StackTrace ?? "")
                    .Split('\n').Where(line => line.Contains("at ")).Take(5).Select(line => line.Trim()));
                failures.Add($"{name}: {error.GetType().Name}: {error.Message}{frames}");
            }
        }
        Proof.Check(failures.Count == 0, string.Join(" | ", failures));
        Console.WriteLine("PASS turn trigger batch: at the start and at the end of a turn the triggers after one that left a decision"
            + " pending wait for the answer, and so does the rest of the turn; a copy of the game carries the waiting triggers");
    }

    // 回合开始：感知宝珠（可挂起的效果，先订阅），后面跟 ① 自动施放一张牌（米斯塔·维斯塔那一种）和 ② 旧式的发现（纯净龙巢那一种）。
    // 以前 ① 在宝珠挂着决定时就执行，抛 Cannot autoplay over a pending decision；② 开在宝珠的选择上，答的时候抛
    // Suspended effect decision does not match its frame。
    private static void StartSuspendedThenAutoplayAndDiscover()
    {
        var game = Equipped();
        var player = game.Player1;
        TurnStart(player, new CustomTask((g, c, s, t, k) => { AutoPlayRules.Play(Entity.FromCard(c, Cards.FromId(MechanicProof.Coin)), s); }));
        TurnStart(player, new DiscoverTask(CardType.MINION));
        int hand = player.HandZone.Count, deck = player.DeckZone.Count;
        string top = player.DeckZone.TopCard.Card.Id;
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(game.Step == Step.MAIN_START_TRIGGERS && Offers(game, player).Length == 2 && player.Choice.NextChoice == null
            && player.HandZone.Count == hand && player.DeckZone.Count == deck && player.RemainingMana == 10,
            $"the Sphere's choice waits alone: step {game.Step}, {Offers(game, player).Length} offers, a next choice"
            + $" {(player.Choice.NextChoice == null ? "is not" : "is")} chained, {player.HandZone.Count} cards in hand, {player.RemainingMana} mana");
        Check(game.TaskQueue.HasHeld && !game.TriggerManager.Events.HasHeld && game.TurnStartWaiting == TurnStartChoiceRules.Triggers,
            "the queue holds the two later triggers, the turn waits in its triggers");
        MechanicProof.Answer(game, player, p => p.Card.Id == top);
        Check(player.RemainingMana == 11 && player.Choice != null && player.Choice.ChoiceType == ChoiceType.GENERAL
            && Offers(game, player).Length == 3 && game.Step == Step.MAIN_START_TRIGGERS && player.HandZone.Count == hand,
            $"the answer lets the autoplay run (its coin: {player.RemainingMana} mana) and the later discover open;"
            + $" the turn still waits: step {game.Step}, {Offers(game, player).Length} offers, {player.HandZone.Count} cards in hand");
        var found = MechanicProof.Answer(game, player);
        Check(game.Step == Step.MAIN_ACTION && game.CurrentPlayer == player && player.HandZone.Count == hand + 2
            && player.HandZone.Any(c => c.Id == found.Id) && player.HandZone.Last().Card.Id == top && !game.TaskQueue.HasHeld
            && game.TurnStartWaiting == 0,
            $"the second answer finishes the start of the turn: the discovered card and the draw are in hand ({player.HandZone.Count}),"
            + $" step {game.Step}");
    }

    // 回合开始的顺序倒过来（③）：旧式的发现先、宝珠后。以前宝珠抛 Cannot start a suspendable effect over an existing choice。
    private static void StartDiscoverThenSuspended()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Raptor, MechanicProof.Ogre), MechanicProof.Deck());
        var player = game.Player1;
        TurnStart(player, new DiscoverTask(CardType.MINION));
        Equip(player);
        int hand = player.HandZone.Count;
        string top = player.DeckZone.TopCard.Card.Id;
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(game.Step == Step.MAIN_START_TRIGGERS && Offers(game, player).Length == 3 && !game.Resolution.HasSuspendedEffect && Fates(game) == 0,
            $"the discover waits first: step {game.Step}, {Offers(game, player).Length} offers, the Sphere has not asked ({Fates(game)} offers of A New Fate)");
        var found = MechanicProof.Answer(game, player);
        Check(player.HandZone.Count == hand + 1 && player.HandZone.Any(c => c.Id == found.Id) && Offers(game, player).Length == 2
            && game.Resolution.HasSuspendedEffect && game.Step == Step.MAIN_START_TRIGGERS && player.Choice.NextChoice == null,
            $"its answer puts the card in hand and the Sphere asks next: {Offers(game, player).Length} offers, step {game.Step}");
        MechanicProof.Answer(game, player, p => p.Card.Id == top);
        Check(game.Step == Step.MAIN_ACTION && player.HandZone.Count == hand + 2 && player.HandZone.Last().Card.Id == top,
            "the second answer finishes the start of the turn with the draw");
    }

    // 回合结束（④）：旧式的发现 → 记录器。以前结束回合时回合直接过去，发现开着留在下一个回合里。
    private static void EndDiscoverThenRecorder()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        int ran = 0, hand = player.HandZone.Count, foeHand = foe.HandZone.Count;
        TurnEnd(player, new DiscoverTask(CardType.MINION));
        TurnEnd(player, new CustomTask((g, c, s, t, k) => { ran++; }));
        MechanicProof.EndTurn(player);
        Check(game.Step == Step.MAIN_END && game.CurrentPlayer == player && ran == 0 && Offers(game, player).Length == 3
            && foe.HandZone.Count == foeHand && game.TurnEndWaiting == TurnStartChoiceRules.EndBatch && game.TriggerManager.Events.HasHeld,
            $"the turn waits at its end: step {game.Step}, current {game.CurrentPlayer.PlayerId}, the later trigger ran {ran} times,"
            + $" {Offers(game, player).Length} offers, the opponent holds {foe.HandZone.Count} cards");
        var found = MechanicProof.Answer(game, player);
        Check(ran == 1 && game.CurrentPlayer == foe && game.Step == Step.MAIN_ACTION && foe.HandZone.Count == foeHand + 1
            && player.HandZone.Count == hand + 1 && player.HandZone.Any(c => c.Id == found.Id) && game.TurnEndWaiting == 0
            && !game.TriggerManager.Events.HasHeld,
            $"the answer lets the later trigger run ({ran} times) and the turn pass: current {game.CurrentPlayer.PlayerId},"
            + $" step {game.Step}, the opponent drew {foe.HandZone.Count - foeHand}");
    }

    // 回合结束（⑤）：可挂起的效果 → 旧式的发现；以前发现开在挂起的效果上，答的时候帧对不上。
    private static void EndSuspendedThenDiscover()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        int hand = player.HandZone.Count;
        TurnEnd(player, LookAtTwoCards);
        TurnEnd(player, new DiscoverTask(CardType.MINION));
        MechanicProof.EndTurn(player);
        Check(game.Step == Step.MAIN_END && game.CurrentPlayer == player && game.Resolution.HasSuspendedEffect
            && Offers(game, player).Length == 2 && player.Choice.NextChoice == null && player.HandZone.Count == hand,
            $"the suspended choice waits alone: step {game.Step}, {Offers(game, player).Length} offers");
        MechanicProof.Answer(game, player);
        Check(player.HandZone.Count == hand + 1 && player.Choice != null && Offers(game, player).Length == 3
            && !game.Resolution.HasSuspendedEffect && game.Step == Step.MAIN_END && game.CurrentPlayer == player,
            $"its answer puts the card in hand and lets the later discover open; the turn still waits: step {game.Step},"
            + $" {Offers(game, player).Length} offers");
        MechanicProof.Answer(game, player);
        Check(game.CurrentPlayer == foe && game.Step == Step.MAIN_ACTION && player.HandZone.Count == hand + 2,
            $"the second answer finishes the end of the turn: current {game.CurrentPlayer.PlayerId}, step {game.Step}");
    }

    // 回合结束（⑥）：旧式的发现 → 可挂起的效果；以前可挂起的效果抛 Cannot start a suspendable effect over an existing choice。
    private static void EndDiscoverThenSuspended()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        int hand = player.HandZone.Count;
        TurnEnd(player, new DiscoverTask(CardType.MINION));
        TurnEnd(player, LookAtTwoCards);
        MechanicProof.EndTurn(player);
        Check(game.Step == Step.MAIN_END && Offers(game, player).Length == 3 && !game.Resolution.HasSuspendedEffect,
            $"the discover waits first: step {game.Step}, {Offers(game, player).Length} offers");
        MechanicProof.Answer(game, player);
        Check(player.HandZone.Count == hand + 1 && Offers(game, player).Length == 2 && game.Resolution.HasSuspendedEffect
            && game.Step == Step.MAIN_END,
            $"its answer puts the card in hand and lets the suspended choice open: {Offers(game, player).Length} offers, step {game.Step}");
        MechanicProof.Answer(game, player);
        Check(game.CurrentPlayer == foe && game.Step == Step.MAIN_ACTION && player.HandZone.Count == hand + 2,
            $"the second answer finishes the end of the turn: current {game.CurrentPlayer.PlayerId}, step {game.Step}");
    }

    // 回合结束（⑦）：三个触发：可挂起的效果 → 旧式的发现 → 记录器。答完第一个之后发现开着，记录器仍然等（接着走的批次还会再停）。
    private static void EndSuspendedThenDiscoverThenRecorder()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        int ran = 0, hand = player.HandZone.Count;
        TurnEnd(player, LookAtTwoCards);
        TurnEnd(player, new DiscoverTask(CardType.MINION));
        TurnEnd(player, new CustomTask((g, c, s, t, k) => { ran++; }));
        MechanicProof.EndTurn(player);
        Check(Offers(game, player).Length == 2 && game.Resolution.HasSuspendedEffect && game.Step == Step.MAIN_END && ran == 0,
            $"the suspended choice waits alone: {Offers(game, player).Length} offers, the recorder ran {ran} times");
        MechanicProof.Answer(game, player);
        Check(player.HandZone.Count == hand + 1 && Offers(game, player).Length == 3 && !game.Resolution.HasSuspendedEffect
            && game.Step == Step.MAIN_END && game.CurrentPlayer == player && ran == 0 && game.TriggerManager.Events.HasHeld,
            $"the discover opens after the answer and the recorder still waits (it ran {ran} times), step {game.Step}");
        var found = MechanicProof.Answer(game, player);
        Check(ran == 1 && game.CurrentPlayer == foe && game.Step == Step.MAIN_ACTION && player.HandZone.Count == hand + 2
            && player.HandZone.Any(c => c.Id == found.Id) && !game.TriggerManager.Events.HasHeld,
            $"the second answer lets the recorder run ({ran} times) and the turn pass: step {game.Step},"
            + $" {player.HandZone.Count} cards in hand");
    }

    // 挂起的时候复制一局：副本带着等着的那几个触发，两边各自答完走到的状态一样。
    private static void ACopyCarriesTheHeldBatch()
    {
        // 回合开始：队列在等。
        {
            var game = Equipped();
            var player = game.Player1;
            TurnStart(player, new DiscoverTask(CardType.MINION));
            TurnStart(player, new CustomTask((g, c, s, t, k) => { g[GameTag.TAG_SCRIPT_DATA_NUM_1]++; }));
            MechanicProof.EndTurn(player);
            MechanicProof.EndTurn(game.Player2);
            var copy = game.CloneExact();
            Check(copy.TaskQueue.HasHeld && copy.Step == Step.MAIN_START_TRIGGERS && copy.TurnStartWaiting == TurnStartChoiceRules.Triggers,
                "the copy holds the waiting triggers too");
            foreach (var g in new[] { game, copy })
            {
                MechanicProof.Answer(g, g.Player1);
                Check(Offers(g, g.Player1).Length == 3 && g.Step == Step.MAIN_START_TRIGGERS, "the later discover opens after the answer");
                MechanicProof.Answer(g, g.Player1);
            }
            Check(game.Step == Step.MAIN_ACTION && copy.Step == Step.MAIN_ACTION
                && copy[GameTag.TAG_SCRIPT_DATA_NUM_1] == game[GameTag.TAG_SCRIPT_DATA_NUM_1]
                && game.Player1.HandZone.Select(c => c.Card.Id).SequenceEqual(copy.Player1.HandZone.Select(c => c.Card.Id))
                && game.Player1.DeckZone.Count == copy.Player1.DeckZone.Count,
                $"both reach the same action step: {game.Player1.HandZone.Count} and {copy.Player1.HandZone.Count} cards in hand,"
                + $" the last trigger ran {game[GameTag.TAG_SCRIPT_DATA_NUM_1]} and {copy[GameTag.TAG_SCRIPT_DATA_NUM_1]} times");
        }
        // 回合结束：派发在等。
        {
            var game = MechanicProof.NewGame();
            var player = game.Player1;
            TurnEnd(player, new DiscoverTask(CardType.MINION));
            TurnEnd(player, new CustomTask((g, c, s, t, k) => { g[GameTag.TAG_SCRIPT_DATA_NUM_1]++; }));
            MechanicProof.EndTurn(player);
            var copy = game.CloneExact();
            Check(copy.TriggerManager.Events.HasHeld && copy.Step == Step.MAIN_END && copy.TurnEndWaiting == TurnStartChoiceRules.EndBatch,
                "the copy holds the waiting end-of-turn triggers too");
            MechanicProof.Answer(game, player);
            MechanicProof.Answer(copy, copy.Player1);
            Check(game.CurrentPlayer == game.Player2 && copy.CurrentPlayer == copy.Player2 && game.Step == Step.MAIN_ACTION && copy.Step == Step.MAIN_ACTION
                && game[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && copy[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1
                && copy.Player2.HandZone.Count == game.Player2.HandZone.Count,
                $"both go on to the opponent's turn: the last trigger ran {game[GameTag.TAG_SCRIPT_DATA_NUM_1]} and"
                + $" {copy[GameTag.TAG_SCRIPT_DATA_NUM_1]} times, the opponent holds {game.Player2.HandZone.Count} and {copy.Player2.HandZone.Count} cards");
        }
    }

    // 回合结束时的一个可挂起的效果：从硬币和野猪里挑一张，答完挑中的进手牌。配方登记一次，几段共用这一个实例。
    private static readonly SuspendableTask LookAtTwoCards = new SuspendableTask("proof/turn-end-look/v1", new ISimpleTask[] {
        new DiscoverThenContinueTask((g, c, s, k) => new[] { Cards.FromId(MechanicProof.Coin), Cards.FromId(MechanicProof.Boar) }),
        new CustomTask((g, c, s, t, k) => { Generic.AddHandPhase(c, c.SetasideZone.Remove(k.Playables.Last())); }) });

    // 新开一局（牌库顶是 Raptor 和 Ogre），一号玩家装上感知宝珠：它的触发最先订阅。
    private static Game Equipped()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Raptor, MechanicProof.Ogre), MechanicProof.Deck());
        Equip(game.Player1);
        return game;
    }

    private static void Equip(Controller player)
    {
        MechanicProof.SetHand(player, Sphere);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Sphere));
        Check(player.Hero.Weapon?.Card.Id == Sphere, "Sphere of Sapience is equipped");
    }

    private static void TurnStart(Controller owner, ISimpleTask task) => Arm(owner, TriggerType.TURN_START, task);

    private static void TurnEnd(Controller owner, ISimpleTask task) => Arm(owner, TriggerType.TURN_END, task);

    private static void Arm(Controller owner, TriggerType type, ISimpleTask task)
    {
        var watcher = Entity.FromCard(owner, Cards.FromId(MechanicProof.Wisp));
        var trigger = new Trigger(type) { SingleTask = task }.Activate(watcher);
        Check(trigger != null, $"a {type} trigger is armed");
    }

    private static string[] Offers(Game game, Controller player)
    {
        var pending = game.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options);
        Check(pending != null, "a decision is pending for player " + player.PlayerId);
        return pending.Options.Select(o => game.IdEntityDic[o.EntityId].Card.Id).ToArray();
    }

    private static int Fates(Game game) => game.IdEntityDic.Values.OfType<Spell>().Count(p => p.Card.Id == NewFate);

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
