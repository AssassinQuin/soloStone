using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks.PlayerTasks;

// 模拟器每一步之后查的不变量（sim/league/Runner.cs 的 Invariants）：0 血还在场上的随从，标着「待销毁」、又在等一个选择的时候不算错。
// 冰霜打击（RLK_025）打死随从以后先开发现、选择答完才清场（零售的次序，见 FrostStrike.cs），
// 这个等待是旧式的选择（Controller.Choice），不在 Resolution 的可挂起效果里，不变量原来只认后一种。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RunnerInvariantProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int ZoneSeeds = 4;
    private const int MeasurementsPerGame = 3;
    private const int MeasurementSpacing = 6;
    private const int CloneDecisions = 2;

    [GroupProof("runner-invariant")]
    internal static void Run()
    {
        ADeadMinionWaitingForAChoice();
        ACardListedWhereItIsNotIsReported();
        HandCostsStayAtOrAboveTheFloor();
        ZoneInvariantsSurviveGamesClonesAndSnapshots();
        ASharedWalkReportsCrashesWithContext();
        Console.WriteLine("PASS runner invariant: a dead minion that waits for a choice is left alone, one that waits for nothing is reported;"
            + " a card a deck or hand lists while it is elsewhere is reported;"
            + " hand costs stay at or above zero and the current cost floor (Razorscale's floor is read from the engine, and a cost under the floor or below zero is reported);"
            + " zone invariants hold after every step of seeded Boarlock games, and clones and snapshot round-trips keep the same"
            + " zone membership and stay valid for the decisions that follow;"
            + " the shared walk reports a policy crash with the waiting state and the record keeps its final state");
    }

    // 牌库或手牌的列表里列着一张不在这里的牌：报出来。引擎的 Add 不会把牌从原来的区域摘掉（PITFALLS），哪一条路召唤牌的时候
    // 忘了先摘，牌库里就留下一张「幽灵」（召唤的随从带着旧伤被再次抽到就是这种）。这里直接往牌库里加一张
    // 手牌，不把它从手牌里摘掉。
    private static void ACardListedWhereItIsNotIsReported()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Check(Invariants.Check(game).Count == 0, "a fresh game has no problem: " + string.Join("; ", Invariants.Check(game)));
        var card = player.HandZone[0];
        player.DeckZone.Add(card);
        var problems = Invariants.Check(game);
        Check(problems.Count == 1 && problems[0].Contains($"hand lists {card.Card.Id}#{card.Id}, which is in DECK"),
            "a card the hand lists while the deck holds it is one problem: " + string.Join("; ", problems));
    }

    // 猎人英雄（不是死骑）用冰霜打击打死自己的 2/3：随从标着待销毁留在场上，发现开着；答完以后它进了墓地。
    private static void ADeadMinionWaitingForAChoice()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        var victim = LeagueCardsProof.Summon(player, "CS2_120");      // 河流鳄鱼 2/3
        MechanicProof.SetHand(player, "RLK_025");
        MechanicProof.Play(player, MechanicProof.InHand(player, "RLK_025"), victim);
        Check(victim.Zone == player.BoardZone && victim.Health == 0 && ((IPlayable)victim).ToBeDestroyed
            && MechanicProof.PendingOptions(game, player) == 3 && !game.Resolution.HasSuspendedEffect,
            $"Frost Strike opens the discover before the death cleanup: {victim.Health} health in {victim.Zone}, "
            + $"{MechanicProof.PendingOptions(game, player)} offers");
        Check(Invariants.Check(game).Count == 0,
            "a dead minion that waits for the open choice is not a problem: " + string.Join("; ", Invariants.Check(game)));
        MechanicProof.Answer(game, player);
        Check(victim.Zone == player.GraveyardZone && Invariants.Check(game).Count == 0,
            $"the minion is cleaned up once the choice is answered: {victim.Zone}");

        // 没有等待的 0 血随从照样要报：直接扣血、不结算。
        var other = LeagueCardsProof.Summon(player, "CS2_120");
        other.TakeDamage(Entity.FromCard(player, Cards.FromId(MechanicProof.Wisp)), 3);
        var problems = Invariants.Check(game);
        Check(problems.Count == 1 && problems[0].Contains("keeps CS2_120 on the board at 0 health"),
            "a minion at 0 health with nothing pending is still reported: " + string.Join("; ", problems));
        game.DeathProcessingAndAuraUpdate();
    }

    // ⑬ 手牌实际费用不低于 0、不低于费用下限。锋鳞（TTN_924）在场时双方手牌里的 0 费牌都是 2；
    // 下限读自引擎的 CostFloor（模拟器这边按属性名读 internal 属性）。引擎在实际费用的出口就夹住了下限，
    // 正常对局里造不出费用穿底的实体，违例的两种情形直接喂给检查函数。
    private static void HandCostsStayAtOrAboveTheFloor()
    {
        var game = MechanicProof.NewGame();
        Controller player = game.Player1, foe = game.Player2;
        MechanicProof.SetHand(player, "TTN_924", MechanicProof.Coin, MechanicProof.Wisp);
        MechanicProof.Mana(player, 10);
        IPlayable coin = MechanicProof.InHand(player, MechanicProof.Coin);
        IPlayable wisp = MechanicProof.InHand(player, MechanicProof.Wisp);
        Check(Invariants.Check(game).Count == 0, "a fresh hand has no cost problem: " + string.Join("; ", Invariants.Check(game)));
        Check(LeagueInvariants.HandCostFloor(coin) == 0 && coin.Cost == 0 && wisp.Cost == 0,
            $"without a floor the 0-cost cards cost 0 (floor {LeagueInvariants.HandCostFloor(coin)}, cost {coin.Cost}/{wisp.Cost})");

        var razorscale = (Minion)player.HandZone.First(card => card.Card.Id == "TTN_924");
        MechanicProof.Play(player, razorscale);
        game.DeathProcessingAndAuraUpdate();
        Check(razorscale.Zone == player.BoardZone, "Razorscale is in play");
        Check(LeagueInvariants.HandCostFloor(coin) == 2 && LeagueInvariants.HandCostFloor(wisp) == 2,
            $"Razorscale holds the floor at 2 over both hand cards ({LeagueInvariants.HandCostFloor(coin)}/{LeagueInvariants.HandCostFloor(wisp)})");
        Check(coin.Cost == 2 && wisp.Cost == 2, $"with the floor the 0-cost cards cost 2 ({coin.Cost}/{wisp.Cost})");
        Check(Invariants.Check(game).Count == 0,
            "the hand costs pass the check with the floor at 2: " + string.Join("; ", Invariants.Check(game)));

        MechanicProof.SetHand(foe, MechanicProof.Coin, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        Check(LeagueInvariants.HandCostFloor(MechanicProof.InHand(foe, MechanicProof.Wisp)) == 2 && Invariants.Check(game).Count == 0,
            "the opponent's hand is held at the same floor and passes the check");

        string belowFloor = LeagueInvariants.HandCostProblem("player 1", coin, 1, 2);
        Check(belowFloor != null && belowFloor.Contains("below the floor 2"),
            "the check reports a cost under the floor: " + (belowFloor ?? "<none>"));
        string belowZero = LeagueInvariants.HandCostProblem("player 1", coin, -1, 0);
        Check(belowZero != null && belowZero.Contains("below zero"),
            "the check reports a negative cost: " + (belowZero ?? "<none>"));
        Check(LeagueInvariants.HandCostProblem("player 1", coin, 2, 2) == null, "a cost equal to the floor is accepted");
    }

    // 区域不变量做成属性测试：固定种子的野猪术贪心镜像局，每做一步检查一边 Invariants.Check 和下面的
    // 区域检查（每个区域里的牌都还指着这个区域、区域位置按序、同一实体号不出现在两个格子里——Madam Goya 那种
    // 牌库和场上同时列着同一张牌的幽灵，以及场上的空槽/幻影槽都会被点出来）。
    // 每局挑三个干净的决定边界做快照往返（SaveSnapshot/LoadSnapshot）和克隆（CloneExact）：副本的区域成员要跟原局
    // 完全一样，副本接着走两步决定每一步以后都不变量仍成立。先手按种子轮流，两个座位都打到。
    private static void ZoneInvariantsSurviveGamesClonesAndSnapshots()
    {
        string meta = DeckList.FindFile(MetaFile);
        var deck = DeckList.FromMetaFile(meta, CommandLine.Boarlock);
        for (int seed = 1; seed <= ZoneSeeds; seed++)
        {
            int first = seed % 2 == 1 ? 1 : 2;
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: first);
            int measurements = 0, nextMeasurement = 2;
            GameResult result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) =>
                {
                    CheckZoneInvariants(game, $"seed {seed} step {step}");
                    if (measurements >= MeasurementsPerGame || step < nextMeasurement || !AtCleanBoundary(game)) return;
                    CompareCopyWithOriginal(game, $"seed {seed} step {step}");
                    measurements++;
                    nextMeasurement = step + MeasurementSpacing;
                });
            Check(!result.Crashed, $"seed {seed} (first player {first}) crashed: {result.Error}");
            Check(result.Finished, $"seed {seed} (first player {first}) did not finish: {result.Error}");
            Check(measurements >= 2, $"seed {seed} (first player {first}) took only {measurements} clone/snapshot measurements");
        }
    }

    // 快照只能存干净的（静止的）决定边界：没有挂起效果、没人等着回答选择、没有未结算的死亡/召唤/武器清理。
    // 换牌阶段和回合切换的中间步骤跳过，等下一个干净的主行动边界再量。
    // 共用走局（GameWalk）的崩溃路有现场：实走和写记录的局里策略一抛，GameResult 报 Crashed、Error 里带着
    // 当时挂起的状态（Runner.Waiting），写记录方的终局痕迹（Final/Result）照落。两条路共用一份循环，语义必须一致。
    private static void ASharedWalkReportsCrashesWithContext()
    {
        string meta = DeckList.FindFile(MetaFile);
        var deck = DeckList.FromMetaFile(meta, CommandLine.Boarlock);
        var spec = new GameSpec(deck, deck, 11, 1) { Shuffled = false };
        GameResult runner = Runner.Play(spec, new ThrowAtTurn2(), new ThrowAtTurn2());
        Check(runner.Crashed && !runner.Finished && runner.Error != null
            && runner.Error.Contains("InvalidOperationException: boom") && runner.Error.Contains("suspended effect"),
            "a runner game whose policy throws reports the crash with the waiting state: " + (runner.Error ?? "no error"));
        GameResult recorded = RecordedGame.Play(spec, new ThrowAtTurn2(), new ThrowAtTurn2(), out ReplayRecord record);
        Check(recorded.Crashed && !recorded.Finished && recorded.Error != null
            && recorded.Error.Contains("InvalidOperationException: boom") && recorded.Error.Contains("suspended effect"),
            "a recorded game whose policy throws reports the crash with the waiting state: " + (recorded.Error ?? "no error"));
        Check(record.Final != null && record.Result != null && record.Result.Winner == 0 && record.Steps.Count > 0,
            $"the record of the crashed game still carries its final state ({record.Final == null}),"
            + $" its result ({record.Result == null}) and the steps played so far ({record.Steps.Count})");
    }

    // 第二回合起抛的策略：换牌照答（换牌在第一回合），一进第二回合的决定就炸。
    private sealed class ThrowAtTurn2 : IPolicy
    {
        public string Name => "throw-at-turn-2";
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) =>
            game.Turn >= 2 ? throw new InvalidOperationException("boom") : legal[0];
    }
    private static bool AtCleanBoundary(Game game) =>
        game.State == State.RUNNING && game.Step == Step.MAIN_ACTION
        && game.Player1.Choice == null && game.Player2.Choice == null
        && Runner.Pending(game) == null
        && !game.Resolution.HasSuspendedEffect
        && game.DeadMinions.Count == 0 && game.SummonedMinions.Count == 0 && game.DeadBoardObjects.Count == 0;

    private static void CompareCopyWithOriginal(Game game, string context)
    {
        List<string> expected = ZoneLines(game);

        Game clone = game.CloneExact();
        CheckZoneInvariants(clone, context + " clone");
        string cloneDifference = ZoneDifference(expected, ZoneLines(clone));
        Check(cloneDifference.Length == 0, $"{context}: the clone's zone membership differs from the original: {cloneDifference}");

        Game loaded = Game.LoadSnapshot(game.SaveSnapshot());
        CheckZoneInvariants(loaded, context + " snapshot round-trip");
        string snapshotDifference = ZoneDifference(expected, ZoneLines(loaded));
        Check(snapshotDifference.Length == 0,
            $"{context}: the snapshot round-trip's zone membership differs from the original: {snapshotDifference}");

        ContinueClone(clone, context + " clone");
    }

    // 从克隆局继续走几步：用新的策略实例（不碰原局的策略状态），每一步之后重查不变量和区域成员。
    private static void ContinueClone(Game clone, string context)
    {
        IPolicy first = Policies.Create("greedy", 9101);
        IPolicy second = Policies.Create("greedy", 9102);
        int decisions = 0;
        while (decisions < CloneDecisions && clone.State == State.RUNNING)
        {
            List<PlayerTask> legal = Runner.Legal(clone);
            Check(legal.Count > 0, $"{context}: no legal action after {decisions} continued decisions");
            Controller actor = legal[0].Controller;
            PlayerTask task = (actor == clone.Player1 ? first : second).Choose(clone, actor, legal);
            Check(task != null && legal.Contains(task), $"{context}: the clone policy chose an action that is not legal");
            Check(Runner.Act(clone, task), $"{context}: the engine rejected the clone's action");
            decisions++;
            CheckZoneInvariants(clone, $"{context} continued decision {decisions}");
        }
        Check(decisions == CloneDecisions || clone.State == State.COMPLETE,
            $"{context}: the clone continued {decisions} decisions and is in state {clone.State}");
    }

    private static void CheckZoneInvariants(Game game, string context)
    {
        List<string> problems = Problems(game);
        Check(problems.Count == 0, $"{context}: the zone invariants are broken: {string.Join("; ", problems)}");
    }

    private static List<string> Problems(Game game)
    {
        var problems = new List<string>(Invariants.Check(game));
        problems.AddRange(ZoneProblems(game));
        return problems;
    }

    // Invariants.Check 之外再查区域的两条性质：每个区域列着的牌都还指着这个区域（不只是牌库和手牌），
    // 以及同一个实体号不会同时出现在两个区域里（幽灵牌）；摆位的区域（手牌、战场）位置号和格子对得上。
    private static List<string> ZoneProblems(Game game)
    {
        var problems = new List<string>();
        var seen = new Dictionary<int, string>();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            string who = player == game.Player1 ? "player 1" : "player 2";
            BoardZone board = player.BoardZone;
            IReadOnlyList<IPlayable> slots = board.Slots;
            if (board.SlotCount != slots.Count)
                problems.Add($"{who}'s board reports {board.SlotCount} slots but lists {slots.Count}");
            CheckListed(problems, seen, who, "board", slots, board);
            for (int i = 0; i < slots.Count; i++)
            {
                IPlayable slot = slots[i];
                if (slot == null)
                {
                    problems.Add($"{who}'s board slot {i} is empty");
                    continue;
                }
                if (slot.ZonePosition != i)
                    problems.Add($"{who}'s board slot {i} lists {slot.Card.Id}#{slot.Id} with zone position {slot.ZonePosition}");
            }
            int minionSlots = slots.Count(slot => slot is Minion);
            if (board.Count != minionSlots)
                problems.Add($"{who}'s board enumerates {board.Count} minions but its slots hold {minionSlots}");
            foreach (Minion minion in board)
            {
                if (minion.ZonePosition < 0 || minion.ZonePosition >= slots.Count
                    || !ReferenceEquals(slots[minion.ZonePosition], minion))
                    problems.Add($"{who}'s board lists {minion.Card.Id}#{minion.Id} at position {minion.ZonePosition},"
                        + " which does not point at its slot");
            }

            CheckListed(problems, seen, who, "hand", player.HandZone, player.HandZone);
            CheckPositioned(problems, who, "hand", player.HandZone);
            CheckListed(problems, seen, who, "deck", player.DeckZone, player.DeckZone);
            CheckListed(problems, seen, who, "graveyard", player.GraveyardZone, player.GraveyardZone);
            CheckListed(problems, seen, who, "setaside", player.SetasideZone, player.SetasideZone);
            CheckListed(problems, seen, who, "secret zone", player.SecretZone, player.SecretZone);
            if (player.SecretZone.Quest != null)
                CheckListed(problems, seen, who, "quest", new[] { (IPlayable)player.SecretZone.Quest }, player.SecretZone);
            CheckListed(problems, seen, who, "modern quests", player.SecretZone.ModernQuests.Cast<IPlayable>(), player.SecretZone);
            CheckListed(problems, seen, who, "auras", player.SecretZone.Auras.Cast<IPlayable>(), player.SecretZone);
        }
        return problems;
    }

    private static void CheckListed(List<string> problems, Dictionary<int, string> seen, string who, string where,
        IEnumerable<IPlayable> cards, IZone zone)
    {
        foreach (var card in cards)
        {
            if (card.Zone != zone)
                problems.Add($"{who}'s {where} lists {card.Card.Id}#{card.Id}, which is in {Where(card)}");
            if (seen.TryGetValue(card.Id, out string earlier))
                problems.Add($"{who}'s {where} lists {card.Card.Id}#{card.Id}, which is already in {earlier}");
            else
                seen[card.Id] = $"{who}'s {where}";
        }
    }

    private static void CheckPositioned<T>(List<string> problems, string who, string name, PositioningZone<T> zone) where T : IPlayable
    {
        for (int i = 0; i < zone.Count; i++)
        {
            T card = zone[i];
            if (card.ZonePosition != i)
                problems.Add($"{who}'s {name} at position {i} lists {card.Card.Id}#{card.Id} with zone position {card.ZonePosition}");
        }
    }

    private static string Where(IPlayable card) => card.Zone == null ? "no zone" : card.Zone.Type.ToString();

    // 一局的所有区域内容，每个区域一行，按实体号（和卡牌 ID、摆位区域的位置）写出来；原局和副本逐行比对。
    private static List<string> ZoneLines(Game game)
    {
        var lines = new List<string>();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            string who = player == game.Player1 ? "player 1" : "player 2";
            lines.Add($"{who} board slots {player.BoardZone.SlotCount}: {Positions(player.BoardZone.Slots)}");
            lines.Add($"{who} hand: {Positions(player.HandZone)}");
            lines.Add($"{who} deck: {Ids(player.DeckZone)}");
            lines.Add($"{who} graveyard: {Ids(player.GraveyardZone)}");
            lines.Add($"{who} setaside: {Ids(player.SetasideZone)}");
            lines.Add($"{who} secret: {Ids(player.SecretZone)}"
                + $"; quest {EntityLabel(player.SecretZone.Quest)}"
                + $"; modern quests {Ids(player.SecretZone.ModernQuests)}"
                + $"; auras {Ids(player.SecretZone.Auras)}");
        }
        return lines;
    }

    private static string Positions(IEnumerable<IPlayable> cards) =>
        string.Join(",", cards.Select(card => $"{card.Card.Id}#{card.Id}@{card.ZonePosition}"));

    private static string Ids(IEnumerable<IPlayable> cards) =>
        string.Join(",", cards.Select(card => $"{card.Card.Id}#{card.Id}"));

    private static string EntityLabel(IPlayable card) => card == null ? "-" : $"{card.Card.Id}#{card.Id}";

    private static string ZoneDifference(List<string> expected, List<string> actual)
    {
        var differences = new List<string>();
        for (int i = 0; i < Math.Max(expected.Count, actual.Count); i++)
        {
            string left = i < expected.Count ? expected[i] : "<missing>";
            string right = i < actual.Count ? actual[i] : "<missing>";
            if (left != right) differences.Add($"original [{left}] vs copy [{right}]");
        }
        return string.Join(" | ", differences);
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
