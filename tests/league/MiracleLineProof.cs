using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 奇迹德的线策略（sim/league/MiracleDruidLinePolicy.cs）：换牌照指导里 hsmonk 的实测留牌率逐张钉；预备分期付款下
// 黑市拍卖师走引擎真实路径（花 1..cost-1、费用减花的+1、当回合 PREPARING 锁着打不出、下回合按减完的费用落地）；
// 雷霆绽放「复原 2 费」在本仓引擎是退回已花的法力、拍完过载 2，这条引擎行为在这里实机钉；拍卖师在场后照指导的
// 顺序回费→抽→叠法强→燃面；对手职业分三路（快攻活命不裸下、维斯塔只在非快攻下）；线外局面交给贪心且烧脸被拿走；
// 样本链路 --labeler line-miracle-druid 照野猪术同款钉。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MiracleLineProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string MiracleDruid = "048035783c61";
    private const string Auctioneer = "JAIL_718", Vista = "VAC_519", Ray = "TID_001", Moonfire = "CS2_008", Bloom = "SCH_427";
    private const string Innervate = "EX1_169", Bio = "BOT_054", Aquatic = "TSC_654", Waveshaping = "TIME_701", Mine = "AV_295";
    private const string Augmerchant = "BT_724", Drift = "VAC_428", Roots = "AT_037", Cannon = "SC_753", Pylons = "SC_755";
    private const string Gift = "TTN_955", Threat = "UNG_830";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    // 把一局推到奇迹德（一号玩家）的第 turn 个回合：两边都只出结束回合，挂着的选择随手答一个。手牌要先摆好。
    private static void AdvanceToDruidTurn(Game game, int turn)
    {
        for (int i = 0; i < 3; i++)
        {
            if (game.Player1.Choice?.ChoiceType != ChoiceType.MULLIGAN && game.Player2.Choice?.ChoiceType != ChoiceType.MULLIGAN) break;
            List<PlayerTask> options = Runner.Legal(game);
            Runner.Act(game, options.OfType<ChooseTask>().OrderByDescending(task => task.Choices.Count).First());
        }
        for (int guard = 0; guard < 40 && (game.Turn + 1) / 2 < turn; guard++)
        {
            List<PlayerTask> legal = Runner.Legal(game);
            Check(legal.Count > 0, $"the fixture ran out of legal actions on turn {game.Turn}"
                + $" (complete: {game.State == SabberStoneCore.Enums.State.COMPLETE}, player {game.CurrentPlayer.Id} health {(game.CurrentPlayer.Hero?.Health ?? -1)},"
                + $" opponent health {(game.CurrentPlayer.Opponent.Hero?.Health ?? -1)})");
            PlayerTask pass = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN) ?? legal[0];
            Check(game.Process(pass), "the fixture turn passes cleanly");
        }
        Check(game.CurrentPlayer == game.Player1, "the fixture stopped on the druid's turn");
    }

    private static void EndTheTurn(Game game) =>
        Check(game.Process(game.CurrentPlayer.Options().First(task => task.PlayerTaskType == PlayerTaskType.END_TURN)),
            "the fixture turn ends cleanly");

    // 把几张牌送回牌库顶（手牌是发牌时摆的，回合开始翻上来的杂牌——维斯塔、生物计划——会抢在断言的动作前面）。
    private static void SendBack(Controller me, params string[] ids)
    {
        foreach (string id in ids)
        {
            IPlayable stray = me.HandZone.FirstOrDefault(card => card.Card.Id == id);
            if (stray != null) me.DeckZone.Add(me.HandZone.Remove(stray), 0);
        }
    }

    private static DeckList Implemented(IReadOnlyList<DeckList> decks, string archetype) =>
        decks.FirstOrDefault(candidate => candidate.Archetype.Contains(archetype, StringComparison.OrdinalIgnoreCase)
            && candidate.Cards.All(card => card.Implemented));

    [GroupProof("miracle-line")]
    internal static void Run()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList druid = decks.First(deck => deck.Id == MiracleDruid);
        DeckList aggro = Implemented(decks, "Warrior");
        DeckList control = Implemented(decks, "Priest") ?? Implemented(decks, "Paladin") ?? Implemented(decks, "Warlock");
        Check(druid.Cards.All(card => card.Implemented), "all 30 cards of the miracle druid list are implemented");
        Check(aggro != null && control != null, "the meta file has implemented Warrior and Priest lists to branch against");
        MulliganKeepsTheGuideTable(druid, aggro);
        PrepPaysTheAuctioneerDown(druid, control);
        TheSpellLoopBurnsFace(druid, aggro);
        TheBranchesFollowTheOpponent(druid, aggro, control);
        TheAggroBranchDefendsBeforeItPreps(druid, aggro);
        TheGuardrailsHoldWithoutTheEngine(druid, control);
        (int[] phases, int games, int unfinished) = RealGames(druid, aggro, control);
        TheSampleChainLabelsTheDruid(druid);
        Console.WriteLine($"PASS league miracle druid line policy: the mulligan follows the guide's hsmonk table card by card,"
            + $" the Prepare instalment pays the 9-cost Auctioneer down (5 mana now, a 3-cost landing next turn, locked while preparing),"
            + $" the spell loop stacks spell damage before burning the face, the aggro branch clears a killable threat or freezes before"
            + $" it preps, the engine lands through a 10-attack board once the hero is out of lethal range, Mistah Vistah only shows up"
            + $" outside aggro; in {games} real games against greedy ({unfinished} not finished):"
            + $" mulligan {phases[MiracleDruidLinePolicy.PhaseMulligan]}, dig {phases[MiracleDruidLinePolicy.PhaseDig]},"
            + $" defend {phases[MiracleDruidLinePolicy.PhaseDefend]}, setup {phases[MiracleDruidLinePolicy.PhaseSetup]},"
            + $" loop {phases[MiracleDruidLinePolicy.PhaseLoop]}, recast {phases[MiracleDruidLinePolicy.PhaseRecast]} decisions");
    }

    // 断言 1（换牌）：指导第 3 节的留牌表 16 张逐张钉（快攻一路、控制/组合技一路），再打一局真实换牌对一遍。
    private static void MulliganKeepsTheGuideTable(DeckList druid, DeckList aggro)
    {
        foreach ((string cardId, bool aggroKeep, bool slowKeep) in new[] {
            (Auctioneer, true, true), (Mine, true, true), (Aquatic, true, true), (Waveshaping, true, true),
            (Innervate, true, true), (Bloom, false, true), (Bio, false, true),
            (Drift, true, false), (Cannon, true, false), (Moonfire, true, false),
            (Ray, false, false), (Vista, false, false), (Gift, false, false), (Roots, false, false),
            (Pylons, false, false), (Augmerchant, false, false),
        })
            Check(MiracleDruidLinePolicy.Keeps(cardId, CardClass.WARRIOR) == aggroKeep
                && MiracleDruidLinePolicy.Keeps(cardId, CardClass.PRIEST) == slowKeep
                && MiracleDruidLinePolicy.Keeps(cardId, CardClass.DRUID) == slowKeep,
                cardId + " is kept exactly when the guide's hsmonk table keeps it");
        var line = new MiracleDruidLinePolicy(new GreedyPolicy(1));
        var greedy = new GreedyPolicy(3);
        var game = Runner.NewGame(new GameSpec(druid, aggro, 7, 1));
        int judged = 0;
        while (game.Step == Step.BEGIN_MULLIGAN && judged < 4)
        {
            List<PlayerTask> legal = Runner.Legal(game);
            Controller mulligan = legal[0].Controller;
            if (mulligan != game.Player1)
            {
                Runner.Act(game, greedy.Choose(game, mulligan, legal));
                continue;
            }
            (PlayerTask task, int phase) = line.Judge(game, mulligan, legal);
            Check(phase == MiracleDruidLinePolicy.PhaseMulligan && legal.Contains(task) && task is ChooseTask,
                "the mulligan decision is a legal keep list with the mulligan phase");
            var kept = (ChooseTask)task;
            foreach (int id in mulligan.Choice.Choices)
            {
                string card = game.IdEntityDic.TryGetValue(id, out IPlayable dealt) ? dealt.Card.Id : null;
                Check(kept.Choices.Contains(id) == MiracleDruidLinePolicy.Keeps(card, mulligan.Opponent.HeroClass),
                    card + " is kept exactly when the line keeps it in a real mulligan");
            }
            judged++;
            Runner.Act(game, task);
        }
        Check(judged == 1 && game.Step != Step.BEGIN_MULLIGAN, "the druid seat judged one mulligan and the game went on");
    }

    // 断言 2（预备与落地）：第 3 回合 5 点闲法力存进 9 费拍卖师，花费减 6 变 3；当回合 PREPARING 锁着打不出去；
    // 过一回合后 6 点法力按 3 费落地。
    private static void PrepPaysTheAuctioneerDown(DeckList druid, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(druid, control, 9, 1));
        Controller me = game.Player1;
        // 先答完换牌、推到自己的第 3 回合，再摆手牌：换牌的选择还挂着时改手牌，那张不在选择清单里的拍卖师
        // 会被换牌结算当成「其余的牌」清掉，线就看不到它了。
        AdvanceToDruidTurn(game, 3);
        LeagueCardsProof.SetHand(game, me, Auctioneer);
        MechanicProof.Mana(me, 5);
        SendBack(me, Vista, Bio);
        var line = new MiracleDruidLinePolicy(new GreedyPolicy(2));
        List<PlayerTask> legal = Runner.Legal(game);
        Check(legal.Any(task => task.PlayerTaskType == PlayerTaskType.PREPARE_CARD && task.Source.Card.Id == Auctioneer),
            "the engine offers the Prepare instalment on the Auctioneer (hand "
            + string.Join(",", me.HandZone.Select(card => card.Card.Id)) + $", mana {me.RemainingMana}, game turn {game.Turn})");
        (PlayerTask prepare, int phase) = line.Judge(game, me, legal);
        Check(phase == MiracleDruidLinePolicy.PhaseSetup && prepare.PlayerTaskType == PlayerTaskType.PREPARE_CARD
            && prepare.Source.Card.Id == Auctioneer,
            "with the Auctioneer in hand and 5 idle mana on turn 3, the line prepares it (got "
            + prepare.Source?.Card.Id + ", phase " + phase + ")");
        Check(game.Process(prepare), "the Prepare instalment is accepted");
        IPlayable prepared = me.HandZone.First(card => card.Card.Id == Auctioneer);
        Check(prepared.Cost == 3, $"the paid 5 mana discounted the 9-cost Auctioneer to 3 (cost {prepared.Cost})");
        Check(me.RemainingMana == 0, $"the instalment spent all 5 mana (left {me.RemainingMana})");
        Check(!me.Options().Any(task => task is PlayCardTask play && play.Source.Card.Id == Auctioneer),
            "while preparing, the Auctioneer cannot be played this turn");
        EndTheTurn(game);
        EndTheTurn(game);
        SendBack(me, Vista, Bio);
        Check(prepared.Cost == 3 && me.RemainingMana == 6,
            $"next turn the discount held and 6 mana is up (cost {prepared.Cost}, mana {me.RemainingMana})");
        (PlayerTask land, int landing) = line.Judge(game, me, Runner.Legal(game));
        Check(landing == MiracleDruidLinePolicy.PhaseSetup && land.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && land.Source.Card.Id == Auctioneer,
            "the prepared Auctioneer lands the turn after the instalment");
        Check(game.Process(land), "the Auctioneer enters play");
        Check(me.UsedMana == 3 && me.BoardZone.Any(minion => minion.Card.Id == Auctioneer),
            $"the landing cost 3 mana (used {me.UsedMana}) and the Auctioneer is on the board");
    }

    // 断言 3（法术雪球）：拍卖师在场，一回合内照指导的顺序叠法强再燃面（四个循环决定，载体只吃改装师那 1 点）；
    // 雷霆绽放的引擎行为实机钉：花完钱拍它退回 2 点已花的法力、过载欠 2；没花过钱不拍。
    // 夹具坐快攻路：慢速路的波闸在牌库 ≥10、法强没叠满时按设计持烧（见 HoldBurn 的 WavePoolHold），
    // 这里的叠满即烧的顺序属性要在烧不被持住的路上钉。
    private static void TheSpellLoopBurnsFace(DeckList druid, DeckList aggro)
    {
        var game = Runner.NewGame(new GameSpec(druid, aggro, 9, 1));
        Controller me = game.Player1, opp = game.Player2;
        AdvanceToDruidTurn(game, 1);   // 先答完换牌，不然第一次 Judge 拿到的是换牌的合法清单
        LeagueCardsProof.SetHand(game, me, Drift, Augmerchant, Ray, Moonfire, Bloom);
        Minion carrier = LeagueCardsProof.Summon(game, Auctioneer);
        MechanicProof.Mana(me, 5);
        var line = new MiracleDruidLinePolicy(new GreedyPolicy(4));
        int loop = 0;
        foreach ((string cardId, ICharacter target) in new (string, ICharacter)[] {
            (Drift, carrier), (Augmerchant, carrier), (Ray, opp.Hero), (Moonfire, opp.Hero) })
        {
            List<PlayerTask> legal = Runner.Legal(game);
            (PlayerTask task, int phase) = line.Judge(game, me, legal);
            loop += phase == MiracleDruidLinePolicy.PhaseLoop ? 1 : 0;
            Check(phase == MiracleDruidLinePolicy.PhaseLoop && task.PlayerTaskType == PlayerTaskType.PLAY_CARD
                && task.Source.Card.Id == cardId && task.Target == target,
                $"the spell loop plays {cardId} on the expected target (got {task.Source?.Card.Id}"
                + $" on {task.Target?.Card?.Id ?? "-"})");
            Check(game.Process(task), cardId + " resolves");
        }
        Check(loop == 4 && carrier.Damage == 1 && opp.Hero.Damage >= 4,
            $"four loop decisions stacked the spell damage first and burned the face ({loop} loop, carrier damage {carrier.Damage},"
            + $" hero damage {opp.Hero.Damage})");
        MechanicProof.Mana(me, 5, used: 5);
        (PlayerTask bloom, int refill) = line.Judge(game, me, Runner.Legal(game));
        Check(refill == MiracleDruidLinePolicy.PhaseLoop && bloom.Source.Card.Id == Bloom,
            "with all mana spent the Lightning Bloom refills the turn");
        Check(game.Process(bloom), "the Lightning Bloom resolves");
        Check(me.RemainingMana == 2 && me.OverloadOwed == 2,
            $"this engine's Lightning Bloom restores spent mana and owes 2 overload (mana {me.RemainingMana}, owed {me.OverloadOwed})");
        MechanicProof.Mana(me, 5);
        LeagueCardsProof.SetHand(game, me, Bloom);
        (PlayerTask held, _) = line.Judge(game, me, Runner.Legal(game));
        Check(held.PlayerTaskType != PlayerTaskType.PLAY_CARD || held.Source.Card.Id != Bloom,
            "the Lightning Bloom is not cast on an unspent turn (got " + held.Source?.Card.Id + ")");
    }

    // 断言 4（对手分支）：职业分类逐路钉；同样的手牌，控制局下维斯塔、快攻局不下；同样的预备进度，
    // 快攻局对面站着 10 点攻击就不落地，威胁清掉立刻落地。
    private static void TheBranchesFollowTheOpponent(DeckList druid, DeckList aggro, DeckList control)
    {
        var aggroGame = Runner.NewGame(new GameSpec(druid, aggro, 11, 1));
        var controlGame = Runner.NewGame(new GameSpec(druid, control, 9, 1));
        Check(MiracleDruidLinePolicy.OpponentKind(aggroGame.Player1) == MiracleDruidLinePolicy.OppKind.Aggro,
            "the Warrior deck is classified as aggro");
        Check(MiracleDruidLinePolicy.OpponentKind(controlGame.Player1) == MiracleDruidLinePolicy.OppKind.Control,
            "the Priest deck is classified as control");
        Check(MiracleDruidLinePolicy.OpponentKind(controlGame.Player2) == MiracleDruidLinePolicy.OppKind.Combo,
            "the druid mirror is classified as combo");
        var line = new MiracleDruidLinePolicy(new GreedyPolicy(6));
        foreach ((var game, bool expectVista, string label) in new[] { (controlGame, true, "control"), (aggroGame, false, "aggro") })
        {
            Controller me = game.Player1;
            AdvanceToDruidTurn(game, 5);   // 先答换牌再摆手牌（同 PrepPays：别在换牌挂着的时候动手里牌）
            LeagueCardsProof.SetHand(game, me, Vista, Ray, Moonfire, Roots);
            MechanicProof.Mana(me, 6);
            (PlayerTask task, int phase) = line.Judge(game, me, Runner.Legal(game));
            Check(expectVista
                ? phase == MiracleDruidLinePolicy.PhaseRecast && task.Source.Card.Id == Vista
                : task.PlayerTaskType != PlayerTaskType.PLAY_CARD || task.Source.Card.Id != Vista,
                $"against {label} the line " + (expectVista ? "plays" : "holds") + " Mistah Vistah (got "
                + task.Source?.Card.Id + ", phase " + phase + ")");
        }

        var landingGame = Runner.NewGame(new GameSpec(druid, aggro, 11, 1));
        Controller lander = landingGame.Player1;
        AdvanceToDruidTurn(landingGame, 3);   // 先答换牌再摆手牌（同 PrepPays）
        LeagueCardsProof.SetHand(landingGame, lander, Auctioneer);
        MechanicProof.Mana(lander, 5);
        SendBack(lander, Vista, Bio);
        var aggroLine = new MiracleDruidLinePolicy(new GreedyPolicy(8));
        (PlayerTask prepare, _) = aggroLine.Judge(landingGame, lander, Runner.Legal(landingGame));
        Check(landingGame.Process(prepare), "the prepare instalment goes through against aggro too");
        EndTheTurn(landingGame);
        EndTheTurn(landingGame);
        SendBack(lander, Vista);
        LeagueCardsProof.Summon(landingGame.Player2, Threat);
        LeagueCardsProof.Summon(landingGame.Player2, Threat);
        List<PlayerTask> legal = Runner.Legal(landingGame);
        Check(legal.Any(task => task is PlayCardTask play && play.Source.Card.Id == Auctioneer),
            "the discounted Auctioneer is affordable and legal against the threats");
        // 裸下底线（对快攻塌方的修线）：10 点攻击站场、英雄只剩 7 点有效血——低于裸下血线，引擎扣着不交；
        // 血量回满则下回合斩线估出来死不了，引擎照交（死等 SafeToLand、引擎永远锁在手里是输局形态）。
        lander.Hero.Damage = 23;
        (PlayerTask held, int heldPhase) = aggroLine.Judge(landingGame, lander, legal);
        Check(held.PlayerTaskType != PlayerTaskType.PLAY_CARD || held.Source.Card.Id != Auctioneer,
            "against a 10-attack board at 7 effective health the line does not land the Auctioneer (phase " + heldPhase
            + ", got " + held.Source?.Card.Id + ")");
        lander.Hero.Damage = 0;
        (PlayerTask landed, int landedPhase) = aggroLine.Judge(landingGame, lander, Runner.Legal(landingGame));
        Check(landedPhase == MiracleDruidLinePolicy.PhaseSetup && landed.Source.Card.Id == Auctioneer,
            "at full health the relaxed landing rule plays the Auctioneer through the 10-attack board (got "
            + landed.Source?.Card.Id + ", phase " + landedPhase + ")");
        Check(landingGame.Process(landed), "the Auctioneer enters play against the threats");
    }

    // 断言 4b（快攻防守）：预备之前先防守——1 血怪在场上时月火先收掉它（本回合的防守动作就这一个，
    // 后面的决定让回预备）；冻不死的 5/5 站着时顺水漂流去冻它；对面没场面时防守不抢动作。
    private static void TheAggroBranchDefendsBeforeItPreps(DeckList druid, DeckList aggro)
    {
        var game = Runner.NewGame(new GameSpec(druid, aggro, 11, 1));
        Controller me = game.Player1, opp = game.Player2;
        AdvanceToDruidTurn(game, 3);
        LeagueCardsProof.SetHand(game, me, Moonfire, Drift, Auctioneer);
        MechanicProof.Mana(me, 3);
        SendBack(me, Vista, Bio);
        Minion small = LeagueCardsProof.Summon(opp, Threat);
        small.Damage = 4;   // 5/5 打剩 1 血：月火（0 费）收得掉
        LeagueCardsProof.Summon(opp, Threat);
        var line = new MiracleDruidLinePolicy(new GreedyPolicy(7));
        List<PlayerTask> legal = Runner.Legal(game);
        (PlayerTask defend, int phase) = line.Judge(game, me, legal);
        Check(phase == MiracleDruidLinePolicy.PhaseDefend && defend.Source?.Card.Id == Moonfire && defend.Target == small,
            "with a killable 1-health threat the defend phase clears it with the cheapest burn (got "
            + defend.Source?.Card.Id + " on " + defend.Target?.Card?.Id + ", phase " + phase + ")");
        Check(game.Process(defend), "the defensive Moonfire resolves");
        Check(!ReferenceEquals(small.Zone, opp.BoardZone) || small.Health <= 0, "the 1-health threat died to the Moonfire");
        (PlayerTask second, int secondPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(secondPhase == MiracleDruidLinePolicy.PhaseSetup && second.PlayerTaskType == PlayerTaskType.PREPARE_CARD
            && second.Source.Card.Id == Auctioneer,
            "after one defensive action the turn hands the mana back to the prep (got " + second.Source?.Card.Id
            + ", phase " + secondPhase + ")");
        Check(game.Process(second), "the prep goes through after the defence");

        var freezeGame = Runner.NewGame(new GameSpec(druid, aggro, 11, 1));
        Controller freezerSeat = freezeGame.Player1;
        AdvanceToDruidTurn(freezeGame, 3);
        LeagueCardsProof.SetHand(freezeGame, freezerSeat, Drift);
        MechanicProof.Mana(freezerSeat, 1);
        SendBack(freezerSeat, Vista, Bio);
        Minion giant = LeagueCardsProof.Summon(freezeGame.Player2, Threat);
        var freezeLine = new MiracleDruidLinePolicy(new GreedyPolicy(7));
        (PlayerTask freeze, int freezePhase) = freezeLine.Judge(freezeGame, freezerSeat, Runner.Legal(freezeGame));
        Check(freezePhase == MiracleDruidLinePolicy.PhaseDefend && freeze.Source?.Card.Id == Drift && freeze.Target == giant,
            "a 5/5 it cannot kill gets frozen by the defensive Drift (got " + freeze.Source?.Card.Id + ", phase " + freezePhase + ")");
    }

    // 断言 5（护栏）：拍卖师没下、没有威胁要清时，线外局面交给贪心且烧脸被拿走——不烧脸，只结束回合或用技能。
    private static void TheGuardrailsHoldWithoutTheEngine(DeckList druid, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(druid, control, 9, 1));
        Controller me = game.Player1, opp = game.Player2;
        AdvanceToDruidTurn(game, 1);   // 先答完换牌，不然第一次 Judge 拿到的是换牌的合法清单
        LeagueCardsProof.SetHand(game, me, Ray, Moonfire);
        MechanicProof.Mana(me, 5);
        var line = new MiracleDruidLinePolicy(new GreedyPolicy(9));
        (PlayerTask task, int phase) = line.Judge(game, me, Runner.Legal(game));
        Check(phase == MiracleDruidLinePolicy.PhaseOrdinary, "the decision fell to the greedy fallback (phase " + phase + ")");
        bool faceBurn = task.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && (task.Source.Card.Id == Ray || task.Source.Card.Id == Moonfire) && task.Target == opp.Hero;
        Check(!faceBurn, "without the Auctioneer the fallback does not burn the face (got " + task.Source?.Card.Id + ")");
        Check(task.PlayerTaskType == PlayerTaskType.HERO_POWER || task.PlayerTaskType == PlayerTaskType.END_TURN,
            "with nothing else worth doing it ends the turn or uses the hero power (got " + task.PlayerTaskType + ")");
    }

    // 断言 5/6（合法闸 + 记账范围）：真实的联赛对局——对快攻、控制、镜像各两个种子、两个座位，「线名的动作必须合法」
    // 在每个决定上；数每个阶段各做了多少个决定，每局的 8 个统计照录音策略那样记并查范围。
    private static (int[] Phases, int Games, int Unfinished) RealGames(DeckList druid, DeckList aggro, DeckList control)
    {
        var phases = new int[8];
        int games = 0, unfinished = 0, landed = 0;
        foreach (DeckList other in new[] { aggro, control, druid })
            for (int seed = 1; seed <= 2; seed++)
                for (int seat = 1; seat <= 2; seat++)
                {
                    var watching = new Watching(new MiracleDruidLinePolicy(new GreedyPolicy(seed * 5 + seat)), phases);
                    var spec = seat == 1 ? new GameSpec(druid, other, seed + 20, seat) : new GameSpec(other, druid, seed + 20, seat % 2 + 1);
                    var greedy = new GreedyPolicy(seed * 5 + 3 - seat);
                    GameResult result = Runner.Play(spec, seat == 1 ? watching : greedy, seat == 2 ? watching : greedy, check: true);
                    games++;
                    if (!result.Finished)
                    {
                        unfinished++;
                        Console.WriteLine("  note: " + other.Archetype + " seat " + seat + " not finished: " + result.Error.Split('\n')[0]);
                    }
                    Check(!result.Crashed, "the line policy plays a whole game without crashing: " + (result.Error ?? "ok"));
                    int[] stats = watching.Stats;
                    Check(stats[0] == 0 || stats[0] <= result.Turns, "the Auctioneer's landing turn is a real turn (" + stats[0] + ")");
                    Check(stats[3] == 0 || stats[3] <= result.Turns, "the Vistah turn is a real turn (" + stats[3] + ")");
                    Check(stats[1] >= 0 && stats[4] >= 0 && stats[5] >= 0 && stats[6] >= 0,
                        "the counts are never negative (spells " + stats[1] + ", window " + stats[4] + ", draws " + stats[5]
                        + ", cannon kills " + stats[6] + ")");
                    Check(stats[2] is 0 or 1 && stats[7] is 0 or 1,
                        "the flags are 0/1 (spell power " + stats[2] + ", empty deck " + stats[7] + ")");
                    if (stats[0] > 0) landed++;
                }
        Check(phases[MiracleDruidLinePolicy.PhaseMulligan] >= 6, $"{phases[MiracleDruidLinePolicy.PhaseMulligan]} mulligan decisions");
        Check(phases[MiracleDruidLinePolicy.PhaseDig] >= 1 && phases[MiracleDruidLinePolicy.PhaseSetup] >= 1
            && phases[MiracleDruidLinePolicy.PhaseLoop] >= 1,
            $"the line reaches the dig, the setup and the loop: dig {phases[MiracleDruidLinePolicy.PhaseDig]},"
            + $" setup {phases[MiracleDruidLinePolicy.PhaseSetup]}, loop {phases[MiracleDruidLinePolicy.PhaseLoop]}");
        Check(phases[MiracleDruidLinePolicy.PhaseDefend] >= 1,
            $"the aggro branch defends in the real games ({phases[MiracleDruidLinePolicy.PhaseDefend]} defend decisions)");
        Check(landed >= 1, $"the Auctioneer lands in {landed} of the {games} games");
        return (phases, games, unfinished);
    }

    // 断言 7（样本链路）：--labeler line-miracle-druid 的对局，文件头写老师名字，每个答案落在合法集里，阶段是老师的；
    // SourceOf 里线策略自己判自己的座位。
    private static void TheSampleChainLabelsTheDruid(DeckList druid)
    {
        Check(SeatPolicies.SourceOf("line-miracle-druid", null) == AnswerSource.Self
            && SeatPolicies.SourceOf("line-miracle-druid", "line-miracle-druid") == AnswerSource.Self,
            "the druid line judges its own seat like the boarlock line");
        string root = Path.Combine(Path.GetTempPath(), "league-samples-miracle-" + Guid.NewGuid().ToString("N"));
        try
        {
            var options = CommandLine.Parse(new[] { "--policy", "greedy", "--opponent-policy", "greedy",
                "--labeler", "line-miracle-druid", "--samples-dir", root });
            using var seats = SeatPolicies.Open(options, "miracle");
            var spec = new GameSpec(druid, druid, Seed: 11, FirstPlayer: 1);
            IPolicy first = seats.Seat(1, druid, druid, spec.Seed), second = seats.Seat(2, druid, druid, spec.Seed);
            GameResult result = Runner.Play(spec, first, second);
            seats.Finish(0, 0);
            Check(result.Finished, "the labelled druid mirror finished: " + (result.Error ?? "-"));
            for (int seat = 1; seat <= 2; seat++)
            {
                using var stream = File.OpenRead(Path.Combine(options.SamplesDir, $"miracle-seat{seat}.ls5"));
                SampleSet set = SampleSet.Read(stream);
                Check(set.Tag.Contains("answers labelled by line-miracle-druid", StringComparison.Ordinal),
                    $"seat {seat}: the file header names the druid labeler ({set.Tag})");
                int answers = 0;
                foreach (SampleDecision decision in set.Games.SelectMany(game => game.Decisions))
                {
                    answers++;
                    Check(decision.Label >= 0 && decision.Visits == null && decision.Phase > 0,
                        $"seat {seat}, step {decision.Step}: a labelled seat answers with the teacher's index or keep mask"
                        + $" (label {decision.Label}, phase {decision.Phase}), never visit counts");
                    Check(decision.Mulligan
                            ? decision.Actions == 0 && (decision.Label >> decision.Hand) == 0
                            : decision.Label < decision.Actions,
                        $"seat {seat}, step {decision.Step}: the teacher's answer sits inside the"
                        + $" {(decision.Mulligan ? "hand" : "action")} rows (label {decision.Label}, actions {decision.Actions})");
                }
                Check(answers > 10, $"seat {seat}: the labelled mirror wrote {answers} answered decisions");
            }
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    // 线策略加上记账：每个决定它挑的动作必须在合法清单里，按阶段计数，每局的统计照录音策略那样记。
    private sealed class Watching : IPolicy
    {
        private readonly MiracleDruidLinePolicy _line;
        private readonly int[] _phases;
        public int[] Stats { get; } = new int[SampleWriter.Stats];
        public Watching(MiracleDruidLinePolicy line, int[] phases) { _line = line; _phases = phases; }
        public string Name => "watching " + _line.Name;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            (PlayerTask task, int phase) = _line.Judge(game, player, legal);
            Proof.Check(task != null && legal.Contains(task), $"the line policy names a legal action (phase {phase}, turn {game.Turn})");
            _phases[phase]++;
            _line.Watch(game, player, task, Stats);
            return task;
        }
    }
}
