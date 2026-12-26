using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 奇迹贼（亚基巨怪奇迹贼）的线策略（sim/league/MiracleRogueLinePolicy.cs）：换牌照指导 hsmonk 1,391 局留牌表逐张钉
// （通用必留 8 张 + 快攻额外留掠夺者/经理）；大回合按真实对局钉——币喂 → 掠夺者清场连招 → 巨怪减费落地抽 2 →
// 暗影步回手再抽（回手后 −2 费重算）→ 巨人随施法数掉价 → 一件不留随当回合抽牌数掉价 → 掠夺者二连；对快攻
// 掠夺者垫段清场、致聋术沉默、鬼魅收 1 血；计划层（行动重心=逐对手时钟表 × 统一评估）：组合技一路按威胁度开
// 清场门、牌库过停抽线转终结倾泻（巨人按放宽线落地）、压制窗口里 8+ 场攻全打脸、到达量不足提前转压场逼解
// （不等停抽线）、常驻威胁下场面差占优放行压制、无减费进度的大件按住不砸；断供线后引擎未上线转最小终结
// 倾泻（挖牌停手、指脸零伤留给斩杀线）；清杂纪律：解件不点攻击下限之下的杂毛（真威胁在场留牌、纯铺场
// 例外照点）、威胁门按总攻或单怪大件过线；
// 贪心的护栏（大件/暗影步/伺机待发/殒命暗影/币/武器/交易/自伤）逐条钉。
// 引擎口径差异（与 guide 文本不一致处，均以引擎为准）：
// ① 奥术巨人 KAR_711 的减费按「自己」施放的法术数（KaraCardsGen 的 AdaptiveCostEffect 读
//    Controller.NumSpellsPlayedThisGame，卡面原文「you've cast this game」）；guide §1 写「全局每施放过 1 个
//    法术 −1 费」，读作双方全局——以引擎为准，只有自己的施法计数。
// ② 奖品掠夺者 DMF_519 的连击段数 = 它结算时的 NumCardsPlayedThisTurn − 1（PlayCardBlock 付款后它自己已计入；
//    所有用过的牌都算——币、武器、随从都进段数，不只 guide §2-1 说的「0-1 费垫牌」）；每次 1 伤逐段打单目标，
//    圣盾挡掉第一段（guide 未写圣盾，线侧按 +1 段预算）。
// ③ 伺机待发 EX1_145 实际减 2 费（EX1_145o 走 CorePreparation.ConfigureDiscount 的 ReduceCost(2)，2019-05-22
//    平衡补丁；Expert1CardsGen 注释里的「costs (3) less」是死注释，guide §1 的 −2 与引擎一致）；减费挂在
//    整手法术上、第一张法术结算后消失——先打 0 费牌会白白吃掉它（guide §5-1「不接 0 费牌」与此吻合）。
// ④ 殒命暗影 RLK_567 是滞留形态：HandEntryTask 进手时注册 RLK_567e2，AFTER_CAST（友方）把滞留牌变形为刚
//    施放法术的卡（HandProgressRules.TransformHeld + CopyComposition），变形条件 held.Id != t.Id——施放
//    同名牌那一次不变形；本体打出没有任何效果。guide「永不主动打出」「按普通复制结算」与引擎一致。
// ⑤ 垂钓时光 TSC_916 的探底是从牌库顶 3 张挑一张放顶（LeagueChoices.PickExisting 读 DeckZone.Take(3)），
//    连击时抽的就是它；牌库不足 3 张时按剩余的挑，连击分支没有选择可开时仍抽 1。
// ⑥ 异教地图 TLC_515 是「从牌库发现 + 打出后补选」（DecisionSpellTask 的 DiscoverThenContinueTask + TLC_515e
//    map watch 的 RetainedOffers）；线只按 Wanted 排序回答发现/补选，guide 的「当回合打出再选一张」由引擎接。
// ⑦ 一件不留 TOY_519 的减费读 NumCardsDrawnThisTurn（打出去时算在抽牌之前，自己不打折）；随机召的两个
//    4 费随从来自离线池（OfflinePoolDeclarations.FourCostMinion），guide §1 与引擎一致。
// ⑧ 致聋术 JAM_022 连击激活时跑 ComboTask（先沉默、再 2 伤）——圣盾在沉默那一步就没了；它必须有随从目标
//    （REQ_TARGET_TO_PLAY + REQ_MINION_TARGET）。
// ⑨ 街舞起跳 ETC_076 没有连击关键字（普通 PowerTask）——它不喂巨怪的连击计数，也不进线的连击牌表；舞者
//    ETC_076t 只抄目标的攻/血（1/1 突袭底子），不继承其他效果。
// ⑩ 暗影步 EX1_144 没有连击关键字；−2 费是挂在实体上的 ReduceCost(2) aura effect，回手重打后仍生效。
// ⑪ 巨人/一件不留的减费是挂手牌的 AdaptiveCostEffect——落地那一跳 Minion.Reset 把它摘了，打出后的板面
//    Cost 回到牌面价（巨人 12、一件不留 8）；大回合断言读的是出手前的手牌费。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MiracleRogueProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string RogueId = "48da38ea33ca";
    private const string Goliath = "BE_721", Plunderer = "DMF_519", Giant = "KAR_711", Leave = "TOY_519";
    private const string Shadowstep = "EX1_144", Prep = "EX1_145", Demise = "RLK_567";
    private const string Cutlass = "DED_004", Pickaxe = "DEEP_014", Swindle = "DMF_515", Map = "TLC_515";
    private const string Treasure = "TOY_510", Fishing = "TSC_916", Ghostly = "RLK_573", Deafen = "JAM_022";
    private const string Breakdance = "ETC_076", Manager = "VAC_460";
    private const string FakeCoin = "CFM_630", Coin = "GAME_005";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static DeckList Implemented(IReadOnlyList<DeckList> decks, string archetype) =>
        decks.FirstOrDefault(candidate => candidate.Archetype.Contains(archetype, StringComparison.OrdinalIgnoreCase)
            && candidate.Cards.All(card => card.Implemented));

    [GroupProof("miracle-rogue-line")]
    internal static void Run()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList rogue = decks.First(deck => deck.Id == RogueId);
        DeckList aggro = Implemented(decks, "Shaman");
        DeckList control = Implemented(decks, "Priest");
        Check(rogue.Cards.All(card => card.Implemented), "all 30 cards of the miracle list are implemented");
        Check(aggro != null && control != null, "the meta file has implemented Shaman and Priest lists to branch against");
        MulliganKeepsTheGuideTable(rogue, aggro);
        TheComboTurnRunsTheEngine();
        TheDefendBranchClearsTheFlood(rogue, aggro);
        ThePlanLayerShiftsTheWeights();
        TheFallbackGuardsHold(rogue, control);
        (int[] phases, int games, int unfinished, int goliaths, int bounces, int plunders) = RealGames(rogue, aggro, control);
        Console.WriteLine($"PASS league miracle rogue line policy: the mulligan follows the guide's hsmonk table card by card"
            + $" per opponent kind, the big turn runs for real (coins first, the Plunderer's segment clear feeds off the played"
            + $" count, the Goliath drops only after the combo feed and draws two, the Shadowstep bounces it back at a"
            + $" recalculated discount to draw two more, the Arcane Giant lands once the spells played price it at three or"
            + $" less, Leave Them No Trace lands once this turn's draws price it at three or less, and the Shadowstep redoes"
            + $" the board Plunderer), the aggro branch floats the coin for a segment and silences with the Deafen, and the"
            + $" fallback keeps the big pieces, the Shadowstep, the Prep, the Demise, the idle coins, the second weapon and"
            + $" the untradeable trades away from the greedy; in {games} real games against greedy ({unfinished} not"
            + $" finished): mulligan {phases[MiracleRogueLinePolicy.PhaseMulligan]}, dig {phases[MiracleRogueLinePolicy.PhaseDig]},"
            + $" defend {phases[MiracleRogueLinePolicy.PhaseDefend]}, combo {phases[MiracleRogueLinePolicy.PhaseCombo]},"
            + $" finish {phases[MiracleRogueLinePolicy.PhaseFinish]}, setup {phases[MiracleRogueLinePolicy.PhaseSetup]}"
            + $" decisions, the Goliath landed in {goliaths} games, the Shadowstep bounced {bounces} times and the Plunderer"
            + $" cleared {plunders} times, and the plan layer shifts the weights by the opponent clock table (the combo-class"
            + $" threat opens the defend gate, the deck under the hold flips to the finish dump and lands the giant at its"
            + $" relaxed price, a giant short of the strict gate stays held while the dig advances the discount, the"
            + $" eight-attack board goes face in the pressure window, the race income short of the foe's effective health"
            + $" flips to pressure before the deck reaches the hold, a dominant board lead goes face even under a"
            + $" persistent threat, the removal floor keeps the clear off the sub-floor tokens while a real threat"
            + $" stands and returns it over a pure flood, a lone six-attack piece opens the defend gate on its own,"
            + $" and a cut engine flips the seat to the finish dump that holds the dig and the face chip)");
    }

    // 奇迹贼（一号玩家）对牧师（二号玩家）的固定局：不洗牌、跳过换牌，职业定死（防守分支认对手职业）。
    // 牌库 30 张淡水怪：随从抽牌（挖掘宝藏/行骗连击）抽到的都是 1/1，不会把大件抽乱。
    private static Game NewFixture(params string[] hand)
    {
        var deck = Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroClass = CardClass.ROGUE, Player2HeroClass = CardClass.PRIEST,
            Player1StartingHand = hand.ToList(), Player1Deck = deck.ToList(), Player2Deck = deck.ToList() });
        game.StartGame();
        return game;
    }

    // 把一局推到奇迹贼（一号玩家）的第 turn 个回合：两边都只出结束回合，挂着的选择随手答一个。手牌要先摆好。
    private static void AdvanceToTurn(Game game, int turn)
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
                + $" (complete: {game.State == State.COMPLETE}, player {game.CurrentPlayer.Id} health {(game.CurrentPlayer.Hero?.Health ?? -1)},"
                + $" opponent health {(game.CurrentPlayer.Opponent.Hero?.Health ?? -1)})");
            PlayerTask pass = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN) ?? legal[0];
            Check(game.Process(pass), "the fixture turn passes cleanly");
        }
        Check(game.CurrentPlayer == game.Player1, "the fixture stopped on the rogue's turn");
    }

    // 判一步、查合法、记账、结算（阶段期望值 expectPhase > 0 时一并钉）。
    private static PlayerTask Move(Game game, Controller me, MiracleRogueLinePolicy line, int[] stats, int expectPhase, string label)
    {
        List<PlayerTask> legal = Runner.Legal(game);
        Check(legal.Count > 0, label + " ran out of legal actions (turn " + game.Turn + ")");
        (PlayerTask task, int phase) = line.Judge(game, me, legal);
        Check(phase >= MiracleRogueLinePolicy.PhaseMulligan && phase <= MiracleRogueLinePolicy.PhasePressure && legal.Contains(task),
            label + " names a legal action (phase " + phase + ", got " + task.Source?.Card?.Id + " / " + task.PlayerTaskType + ")");
        if (expectPhase > 0)
            Check(phase == expectPhase, label + " runs in phase " + expectPhase + " (got " + phase + ")");
        Check(game.Process(task), label + " resolves (" + task.Source?.Card?.Id + " / " + task.PlayerTaskType + ")");
        line.Watch(game, me, task, stats);
        return task;
    }

    // 断言 1（换牌，指导第 3 节）：留牌表 18 张逐张钉（快攻一路、组合技/控场一路），再打一局真实换牌对一遍。
    private static void MulliganKeepsTheGuideTable(DeckList rogue, DeckList aggro)
    {
        foreach ((string cardId, bool aggroKeep, bool comboKeep) in new[] {
            (Pickaxe, true, true), (Fishing, true, true), (Swindle, true, true), (Goliath, true, true),
            (Cutlass, true, true), (Ghostly, true, true), (Treasure, true, true), (Prep, true, true), (Coin, true, true),
            (Plunderer, true, false), (Manager, true, false),
            (Shadowstep, false, false), (Map, false, false), (FakeCoin, false, false), (Deafen, false, false),
            (Giant, false, false), (Leave, false, false), (Breakdance, false, false), (Demise, false, false),
        })
            Check(MiracleRogueLinePolicy.Keeps(cardId, CardClass.SHAMAN) == aggroKeep
                && MiracleRogueLinePolicy.Keeps(cardId, CardClass.PRIEST) == comboKeep,
                cardId + " is kept exactly when the guide's hsmonk table keeps it");
        var line = new MiracleRogueLinePolicy(new GreedyPolicy(1));
        var greedy = new GreedyPolicy(3);
        var game = Runner.NewGame(new GameSpec(rogue, aggro, 7, 1));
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
            Check(phase == MiracleRogueLinePolicy.PhaseMulligan && legal.Contains(task) && task is ChooseTask,
                "the mulligan decision is a legal keep list with the mulligan phase");
            var kept = (ChooseTask)task;
            foreach (int id in mulligan.Choice.Choices)
            {
                string card = game.IdEntityDic.TryGetValue(id, out IPlayable dealt) ? dealt.Card.Id : null;
                Check(kept.Choices.Contains(id) == MiracleRogueLinePolicy.Keeps(card, mulligan.Opponent.HeroClass),
                    card + " is kept exactly when the line keeps it in a real mulligan");
            }
            judged++;
            Runner.Act(game, task);
        }
        Check(judged == 1 && game.Step != Step.BEGIN_MULLIGAN, "the rogue seat judged one mulligan and the game went on");
    }

    // 断言 2（大回合引擎与计数器，指导 §2-2/§4 T6-9/§5-1）：固定序 币 → 鬼魅（连击抽）→ 巨怪（垫完料才落地，
    // 减费 8−2=6）→ 暗影步回手（回手后 8−2×1−2=4）→ 重打再抽 2 → 币+鬼魅把施法数抬上去后巨人 ≤3 费落地 →
    // 一件不留随当回合抽牌数 ≤3 费落地 → 掠夺者清场连招（已用牌数=它的结算段数，收 3 血血翼鸦）→ 暗影步二连
    // 重打。Watch 的计数逐项对。
    private static void TheComboTurnRunsTheEngine()
    {
        var game = NewFixture(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp);
        Controller me = game.Player1, foe = game.Player2;
        var line = new MiracleRogueLinePolicy(new GreedyPolicy(11));
        var stats = new int[SampleWriter.Stats];
        AdvanceToTurn(game, 3);
        Check(MiracleRogueLinePolicy.OpponentKind(me) == MiracleRogueLinePolicy.OppKind.Combo,
            "the fixture's Priest seat is classified as combo");

        // ① 固定序：币（0 费最前）→ 鬼魅（连击抽）→ 巨怪（手里没得垫才落地，减费 8−2×1=6）。
        LeagueCardsProof.SetHand(game, me, FakeCoin, Ghostly, Goliath);
        MechanicProof.Mana(me, 8);
        PlayerTask coin = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseCombo, "the big turn opens with the coin");
        Check(coin.Source?.Card.Id == FakeCoin, "the first pick is the counterfeit coin (got " + coin.Source?.Card.Id + ")");
        PlayerTask ghostly = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseDig, "then the combo draw");
        Check(ghostly.Source?.Card.Id == Ghostly && ghostly.Target == foe.Hero,
            "the Ghostly Strike follows with combo active, pointed at the enemy hero (got " + ghostly.Source?.Card.Id
            + " on " + ghostly.Target?.Card?.Id + ")");
        IPlayable goliathCard = MechanicProof.InHand(me, Goliath);
        Check(goliathCard != null && goliathCard.Cost == 6, "one combo card played discounts the Goliath to 6 (got "
            + goliathCard?.Cost + ")");
        PlayerTask goliath = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseCombo, "then the Goliath");
        Check(goliath.Source?.Card.Id == Goliath, "the Goliath drops once the feed material is spent (got " + goliath.Source?.Card.Id + ")");
        Check(me.BoardZone.Any(minion => minion.Card.Id == Goliath), "the Goliath is on the board");
        Check(stats[0] == game.Turn, "the watch saw the Goliath's turn");

        // ② 暗影步回手再抽：影子步没有连击关键字，只减 2 费 → 回手 8−2×1−2=4 → 立刻重打再抽 2。
        LeagueCardsProof.SetHand(game, me, Shadowstep, FakeCoin);
        MechanicProof.Mana(me, 10);
        Minion up = me.BoardZone.First(minion => minion.Card.Id == Goliath);
        PlayerTask step = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseCombo, "the bounce");
        Check(step.Source?.Card.Id == Shadowstep && step.Target == up,
            "the Shadowstep bounces the board Goliath (got " + step.Source?.Card.Id + " on " + step.Target?.Card?.Id + ")");
        IPlayable bounced = MechanicProof.InHand(me, Goliath);
        Check(bounced != null && bounced.Cost == 4, "the bounced Goliath costs 4 (8 − 2×1 combo − 2 shadowstep, got "
            + bounced?.Cost + ")");
        PlayerTask replay = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseCombo, "the replay");
        Check(replay.Source?.Card.Id == Goliath, "the discounted Goliath goes straight back down, not the idle coin (got "
            + replay.Source?.Card.Id + ")");
        Check(stats[3] == 1, "the watch counted one Goliath bounce");

        // ③ 巨人：减费是整局的自己施法数（①② 已垫 3 个），这 stage 5 枚币 + 1 张鬼魅把总数抬到 9，12−9=3 落地（错误 8）。
        LeagueCardsProof.SetHand(game, me, FakeCoin, FakeCoin, FakeCoin, FakeCoin, FakeCoin, Ghostly, Ghostly, Ghostly, Ghostly, Giant);
        MechanicProof.Mana(me, 10);
        int spellsBefore = stats[7];
        for (int guard = 0; guard < 25 && me.BoardZone.All(minion => minion.Card.Id != Giant); guard++)
        {
            int handCost = MechanicProof.InHand(me, Giant)?.Cost ?? int.MaxValue;
            PlayerTask task = Move(game, me, line, stats, 0, "the giant stage");
            if (task.Source?.Card.Id == Giant)
                Check(handCost <= MiracleRogueLinePolicy.GiantMaxCost,
                    "the giant landed at its discounted price of three or less (hand cost " + handCost + ")");
        }
        Check(me.BoardZone.Any(minion => minion.Card.Id == Giant && minion.AttackDamage == 8 && minion.Health == 8),
            "the 8/8 Arcane Giant is on the board");
        Check(stats[1] == game.Turn, "the watch saw the Giant's turn");
        Check(stats[7] - spellsBefore >= 6, "the watch counted the stage's spell fuel: five coins and one strike finished"
            + " the discount (" + (stats[7] - spellsBefore) + " spells cast)");

        // ④ 一件不留：当回合抽牌数把它压到 ≤3 费才拍（§4：别按 8 费硬拍），拍下召出两个 4 费随从。
        //   币在组合里永远先喂（Combo ②），一件不留跟在币后落地。
        LeagueCardsProof.SetHand(game, me, FakeCoin, FakeCoin, Ghostly, Ghostly, Ghostly, Ghostly, Ghostly, Leave);
        MechanicProof.Mana(me, 10);
        for (int guard = 0; guard < 15 && !me.BoardZone.Any(minion => minion.Card.Cost == 4); guard++)
        {
            int handCost = MechanicProof.InHand(me, Leave)?.Cost ?? int.MaxValue;
            PlayerTask task = Move(game, me, line, stats, 0, "the leave stage");
            if (task.Source?.Card.Id == Leave)
                Check(handCost <= MiracleRogueLinePolicy.LeaveMaxCost,
                    "Leave Them No Trace lands at three or less off this turn's draws (hand cost " + handCost + ")");
        }
        Check(me.BoardZone.Count(minion => minion.Card.Cost == 4) >= 2, "two four-cost minions were summoned");
        Check(stats[2] == game.Turn, "the watch saw the Leave's turn");

        // ⑤ 掠夺者清场连招：币先喂（Combo ②），已用牌数就是它的结算段数，收 3 血血翼鸦；不裸拍（段数 <2 时按住）。
        LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        LeagueCardsProof.SetHand(game, me, FakeCoin, FakeCoin, FakeCoin, Plunderer);
        MechanicProof.Mana(me, 10);
        PlayerTask feed = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseCombo, "the segment feed");
        Check(feed.Source?.Card.Id == FakeCoin, "the clear opens with a coin segment (got " + feed.Source?.Card.Id + ")");
        PlayerTask clear = null;
        for (int guard = 0; guard < 10 && me.BoardZone.All(minion => minion.Card.Id != Plunderer); guard++)
        {
            PlayerTask task = Move(game, me, line, stats, 0, "the clear stage");
            if (task.Source?.Card.Id == Plunderer) clear = task;
        }
        Check(clear != null && clear.Target is Minion, "the Plunderer cleared with its segments");
        Check(foe.BoardZone.Count == 0, "the raptor died to the segments");
        Check(stats[6] == 1, "the watch counted the clear");

        // ⑥ 掠夺者二连：暗影步收回场上的掠夺者重打（决策点 2 的第二件事），重打段数 = 已用牌数 +1。
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.SetHand(game, me, Shadowstep, FakeCoin);
        MechanicProof.Mana(me, 10);
        for (int guard = 0; guard < 10 && stats[6] < 2; guard++)
            Move(game, me, line, stats, 0, "the redo stage");
        Check(stats[6] == 2, "the Shadowstep redo fired the Plunderer a second time");
        Check(stats[3] == 1, "the redo bounce is not counted as a Goliath bounce");
        Check(foe.BoardZone.Count <= 1, "the redo cleared at least one wisp (" + foe.BoardZone.Count + " left)");
    }

    // 断言 3（对快攻防守，指导 §3 快攻一路）：掠夺者差一段时先垫伪造幸运币、再点杀；鬼魅攻击收最后一只 1 血；
    // 致聋术沉默攻最高的威胁。萨满牌表按快攻分类。
    private static void TheDefendBranchClearsTheFlood(DeckList rogue, DeckList aggro)
    {
        var game = Runner.NewGame(new GameSpec(rogue, aggro, 11, 1));
        Controller me = game.Player1, foe = game.Player2;
        AdvanceToTurn(game, 3);
        Check(MiracleRogueLinePolicy.OpponentKind(me) == MiracleRogueLinePolicy.OppKind.Aggro,
            "the Shaman list is classified as aggro");
        LeagueCardsProof.SetHand(game, me, FakeCoin, Plunderer, Ghostly);
        MechanicProof.Mana(me, 6);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        var line = new MiracleRogueLinePolicy(new GreedyPolicy(21));
        var stats = new int[SampleWriter.Stats];

        PlayerTask coin = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseDefend, "the defend coin");
        Check(coin.Source?.Card.Id == FakeCoin, "the Plunderer is one segment short: the defend phase floats a coin first (got "
            + coin.Source?.Card.Id + ")");
        PlayerTask clear = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseDefend, "the defend clear");
        Check(clear.Source?.Card.Id == Plunderer && clear.Target is Minion,
            "then the Plunderer's segment kills a wisp (got " + clear.Source?.Card.Id + ")");
        Check(foe.BoardZone.Count == 1, "one wisp died to the floated segment");
        PlayerTask finish = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseDefend, "the defend finish");
        Check(finish.Source?.Card.Id == Ghostly && finish.Target is Minion,
            "the Ghostly Strike finishes the last wisp (got " + finish.Source?.Card.Id + " on " + finish.Target?.Card?.Id + ")");
        Check(foe.BoardZone.Count == 0, "the flood is cleared");

        Minion ogre = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        LeagueCardsProof.SetHand(game, me, Deafen);
        PlayerTask silence = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseDefend, "the silence");
        Check(silence.Source?.Card.Id == Deafen && silence.Target == ogre,
            "the Deafen silences the biggest attacker (got " + silence.Source?.Card.Id + " on " + silence.Target?.Card?.Id + ")");

        // 清杂纪律（重开一局到第 3 回合，控制已用牌数）：6 攻 ogre 挂着时解件不点 1/1 杂毛——掠夺者按攻击
        // 下限留牌（差一段时连垫币凑段也不做，那段救不来下限之下的目标）；ogre 离场后全场只剩杂毛，纯铺场的
        // 清场例外放行，掠夺者照点（快攻一路的活命清场不受下限影响）。
        game = Runner.NewGame(new GameSpec(rogue, aggro, 11, 1));
        me = game.Player1;
        foe = game.Player2;
        AdvanceToTurn(game, 3);
        Minion big = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.SetHand(game, me, FakeCoin, Plunderer);
        MechanicProof.Mana(me, 6);
        for (int guard = 0; guard < 3 && MechanicProof.Hand(me).Contains(Plunderer); guard++)
        {
            PlayerTask floor = Move(game, me, line, stats, 0, "the removal floor");
            Check(floor.Source?.Card?.Id != Plunderer, "the removal floor keeps the Plunderer off the 1/1 while the ogre stands (got "
                + floor.Source?.Card?.Id + ")");
        }
        Check(MechanicProof.Hand(me).Contains(Plunderer), "the Plunderer stayed held over a killable wisp with a real threat up");
        big.Destroy();
        game.DeathProcessingAndAuraUpdate();
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        Check(foe.BoardZone.Count > 0 && foe.BoardZone.All(minion => minion.AttackDamage < MiracleRogueLinePolicy.RemovalMinAttack),
            "the fixture now holds a pure flood under the removal floor");
        int clearsBefore = stats[6];
        for (int guard = 0; guard < 6 && stats[6] == clearsBefore; guard++)
            Move(game, me, line, stats, 0, "the flood clear");
        Check(stats[6] > clearsBefore, "the pure-flood exception returns the clear once every real threat is gone");
    }

    // 断言 4（计划层重心，逐对手时钟表 × 统一评估）：无威胁的组合技一路停在抽滤（Race），巨人没减费进度时按住
    // 不砸、抽牌推进减费；对面威胁过线 → BoardControl，清场门对组合技一路也开（致聋术在抽滤之前沉默）；
    // 到达量不足 → 提前转 Pressure（牌库还在停抽线之上、巨人按放宽线落地压场逼解）；常驻威胁下场面差占优
    // → 压制可达全打脸，场面差不够 → 清场重心照旧；牌库过停抽线 → Finish（巨人按放宽线落地，不再等 ≤3 严门）。
    private static void ThePlanLayerShiftsTheWeights()
    {
        // ① Race 默认：安静盘面 + 手里巨人 12 费、行骗 2 费预算——抽滤先行，巨人按住。
        var game = NewFixture();
        Controller me = game.Player1;
        var line = new MiracleRogueLinePolicy(new GreedyPolicy(41));
        var stats = new int[SampleWriter.Stats];
        AdvanceToTurn(game, 4);
        Check(line.EvaluatePlan(me, MiracleRogueLinePolicy.OppKind.Combo) == MiracleRogueLinePolicy.PlanFocus.Race,
            "a quiet combo-class board past the mulligan sits at the race default");
        LeagueCardsProof.SetHand(game, me, Giant, Swindle);
        MechanicProof.Mana(me, 2);
        PlayerTask dig = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseDig, "the race dig");
        Check(dig.Source?.Card.Id == Swindle && MechanicProof.InHand(me, Giant) != null,
            "the giant short of the strict gate stays held while the dig advances the discount (got "
            + dig.Source?.Card?.Id + ")");

        // ② 威胁度开门：6 攻 Ogre 挂对面 → 重心=BoardControl，致聋术在抽滤之前沉默它（组合技一路的清场门按威胁度开）。
        game = NewFixture();
        me = game.Player1;
        Controller foe = game.Player2;
        line = new MiracleRogueLinePolicy(new GreedyPolicy(43));
        AdvanceToTurn(game, 4);
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        LeagueCardsProof.SetHand(game, me, Deafen, Swindle);
        MechanicProof.Mana(me, 10);
        Check(line.EvaluatePlan(me, MiracleRogueLinePolicy.OppKind.Combo) == MiracleRogueLinePolicy.PlanFocus.BoardControl,
            "the threat over the clock line flips the combo-class seat to board control");
        PlayerTask silence = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseDefend, "the threat gate");
        Check(silence.Source?.Card.Id == Deafen && silence.Target == foe.BoardZone[0],
            "the defend gate opens for the combo-class seat and silences before the dig (got "
            + silence.Source?.Card?.Id + " on " + silence.Target?.Card?.Id + ")");

        // ③ 停抽线 → Finish：牌库削到停抽线、巨人按施法数压到放宽线内 → 终结重心放宽落地（不再等 ≤3 严门）。
        game = NewFixture();
        me = game.Player1;
        line = new MiracleRogueLinePolicy(new GreedyPolicy(45));
        AdvanceToTurn(game, 8);
        LeagueCardsProof.SetHand(game, me, Giant);
        while (me.DeckZone.Count > MiracleRogueLinePolicy.PlanDeckHold)
            me.SetasideZone.Add(me.DeckZone.Remove(me.DeckZone.First()));
        me.NumSpellsPlayedThisGame = 6;
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(me, 10);
        int giantCost = MechanicProof.InHand(me, Giant)?.Cost ?? -1;
        Check(line.EvaluatePlan(me, MiracleRogueLinePolicy.OppKind.Combo) == MiracleRogueLinePolicy.PlanFocus.Finish,
            "the deck under the hold flips the plan to the finish dump");
        Check(giantCost > MiracleRogueLinePolicy.GiantMaxCost && giantCost <= MiracleRogueLinePolicy.RelaxMaxCost,
            "the fixture prices the giant past the strict gate and inside the relaxed one (cost " + giantCost + ")");
        PlayerTask giant = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseCombo, "the finish giant");
        Check(giant.Source?.Card.Id == Giant, "the finish focus lands the giant at its relaxed price (got "
            + giant.Source?.Card?.Id + ")");
        Check(me.BoardZone.Any(minion => minion.Card.Id == Giant), "the giant is on the board past the strict gate");

        // ④ 到达量钟：窗口开着而竞速收入（空刀、两鬼魅、空场 = 2 伤）到不了对面有效血 30 → 提前转压制，
        //   此时牌库还在停抽线之上；巨人按放宽线落地（6 费 > 严门 3）压场逼解。
        game = NewFixture();
        me = game.Player1;
        line = new MiracleRogueLinePolicy(new GreedyPolicy(47));
        AdvanceToTurn(game, 8);
        LeagueCardsProof.SetHand(game, me, Ghostly, Ghostly, Giant);
        me.NumSpellsPlayedThisGame = 6;
        game.DeathProcessingAndAuraUpdate();
        int pressureGiantCost = MechanicProof.InHand(me, Giant)?.Cost ?? -1;
        Check(line.EvaluatePlan(me, MiracleRogueLinePolicy.OppKind.Combo) == MiracleRogueLinePolicy.PlanFocus.Pressure,
            "the race income short of the foe's effective health flips the open window to pressure");
        Check(me.DeckZone.Count > MiracleRogueLinePolicy.PlanDeckHold,
            "the arrival flip fires before the deck reaches the hold (" + me.DeckZone.Count + " left)");
        Check(pressureGiantCost > MiracleRogueLinePolicy.GiantMaxCost && pressureGiantCost <= MiracleRogueLinePolicy.RelaxMaxCost,
            "the fixture prices the pressure giant past the strict gate and inside the relaxed one (cost "
            + pressureGiantCost + ")");
        MechanicProof.Mana(me, 10);
        PlayerTask pressureGiant = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseCombo, "the pressure giant");
        Check(pressureGiant.Source?.Card.Id == Giant, "the pressure focus lands the giant at its relaxed price (got "
            + pressureGiant.Source?.Card?.Id + ")");
        Check(me.BoardZone.Any(minion => minion.Card.Id == Giant), "the giant is on the board as the pressure body");

        // ⑤ 常驻威胁下压制可达：两只 6 攻 Ogre（威胁 12）挂着、我方双巨人 16 场攻——窗口开着、场面差占优 →
        //   压制放行、全打脸；第三只 Ogre 把场面差翻负 → 清场重心照旧（防御先于压制）。
        game = NewFixture();
        me = game.Player1;
        foe = game.Player2;
        line = new MiracleRogueLinePolicy(new GreedyPolicy(49));
        AdvanceToTurn(game, 7);
        LeagueCardsProof.Summon(me, Giant);
        LeagueCardsProof.Summon(me, Giant);
        AdvanceToTurn(game, 8);
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        Check(line.EvaluatePlan(me, MiracleRogueLinePolicy.OppKind.Combo) == MiracleRogueLinePolicy.PlanFocus.Pressure,
            "pressure is reachable under a persistent threat once the board lead is dominant");
        PlayerTask leadFace = Move(game, me, line, stats, MiracleRogueLinePolicy.PhasePressure, "the lead face");
        Check(leadFace.PlayerTaskType == PlayerTaskType.MINION_ATTACK && leadFace.Target == foe.Hero,
            "the dominant board goes face under the persistent threat (got " + leadFace.PlayerTaskType
            + " on " + leadFace.Target?.Card?.Id + ")");
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        Check(line.EvaluatePlan(me, MiracleRogueLinePolicy.OppKind.Combo) == MiracleRogueLinePolicy.PlanFocus.BoardControl,
            "a board lead under the difference line keeps the defend focus under the persistent threat");

        // ⑥ 断供降级：过断供线（第 13 回合）而巨怪引擎不在手也不在场上（牌库还在停抽线之上）→ 终结倾泻——
        //    挖牌停手（行骗不落）、直伤不零敲（鬼魅的指脸留给斩杀线一起交）；线前一刻到达量钟照走，引擎
        //    在手不判断供（巨怪还可能落地，组合路径没断）。
        game = NewFixture();
        me = game.Player1;
        line = new MiracleRogueLinePolicy(new GreedyPolicy(51));
        AdvanceToTurn(game, 12);
        LeagueCardsProof.SetHand(game, me, Ghostly, Swindle);
        MechanicProof.Mana(me, 10);
        Check(me.DeckZone.Count > MiracleRogueLinePolicy.PlanDeckHold, "the cut fixture keeps its deck above the hold");
        Check(line.EvaluatePlan(me, MiracleRogueLinePolicy.OppKind.Combo) == MiracleRogueLinePolicy.PlanFocus.Pressure,
            "the turn before the supply line still runs the arrival clock (pressure, not the finish dump)");
        AdvanceToTurn(game, 13);
        Check(line.EvaluatePlan(me, MiracleRogueLinePolicy.OppKind.Combo) == MiracleRogueLinePolicy.PlanFocus.Finish,
            "past the supply line with the engine gone the seat flips to the finish dump (deck still above the hold)");
        PlayerTask cut = Move(game, me, line, stats, 0, "the cut hold");
        Check(cut.Source?.Card?.Id != Swindle && cut.Source?.Card?.Id != Ghostly,
            "the cut holds the dig and the face chip (got " + cut.Source?.Card?.Id + ")");
        Check(MechanicProof.Hand(me).Contains(Swindle) && MechanicProof.Hand(me).Contains(Ghostly),
            "the Swindle draw and the Ghostly strike stayed held at the cut");
        LeagueCardsProof.SetHand(game, me, Goliath, Swindle);
        Check(line.EvaluatePlan(me, MiracleRogueLinePolicy.OppKind.Combo) != MiracleRogueLinePolicy.PlanFocus.Finish,
            "the engine still in hand keeps the seat off the cut");

        // ⑦ 威胁门单怪兜底：一只 6 攻大件独自站场就过清场门（不论总数——总攻门对大件漏网的补口）。
        game = NewFixture();
        me = game.Player1;
        foe = game.Player2;
        line = new MiracleRogueLinePolicy(new GreedyPolicy(53));
        AdvanceToTurn(game, 6);
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        Check(MiracleRogueLinePolicy.BigThreatOnBoard(me),
            "a lone six-attack piece clears the single-minion floor of the defend gate");
        Check(line.EvaluatePlan(me, MiracleRogueLinePolicy.OppKind.Combo) == MiracleRogueLinePolicy.PlanFocus.BoardControl,
            "the lone big threat opens the defend gate on its own");
    }

    // 断言 4（贪心护栏，防归因三死法）：武器按 Setup 的换装闸走（弯刀先装、单张弯刀不交易、矿锄换装、武器在场时
    // 第二把刀被扣住）、币不白垫；大件、暗影步、伺机待发、殒命暗影、币全被扣住时手里只剩英雄技能和结束回合
    // （禁完不空）；伤害法术从不指自己人。
    private static void TheFallbackGuardsHold(DeckList rogue, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(rogue, control, 13, 1));
        Controller me = game.Player1, foe = game.Player2;
        AdvanceToTurn(game, 4);
        Check(MiracleRogueLinePolicy.OpponentKind(me) == MiracleRogueLinePolicy.OppKind.Combo,
            "the Priest list is classified as combo");
        var line = new MiracleRogueLinePolicy(new GreedyPolicy(31));
        var stats = new int[SampleWriter.Stats];

        // ① 武器：弯刀先装；武器在场时第二把刀与币被扣住（禁完不空）；单张弯刀不是废刀，不交易；矿锄换装。
        LeagueCardsProof.SetHand(game, me, Cutlass, Cutlass, FakeCoin);
        MechanicProof.Mana(me, 10);
        PlayerTask cutlass = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseSetup, "the cutlass equip");
        Check(cutlass.Source?.Card.Id == Cutlass, "the Cutlass equips while no weapon is up (got " + cutlass.Source?.Card.Id + ")");
        PlayerTask held = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseOrdinary, "the weapon guard");
        Check(held.PlayerTaskType != PlayerTaskType.PLAY_CARD && held.PlayerTaskType != PlayerTaskType.TRADE_CARD,
            "with the Cutlass up the fallback keeps the second weapon and the idle coin away (got " + held.Source?.Card?.Id
            + ", " + held.PlayerTaskType + ")");
        Check(MechanicProof.Hand(me).Any(card => card == Cutlass) && MechanicProof.Hand(me).Any(card => card == FakeCoin),
            "the second Cutlass and the coin stayed in the hand");
        LeagueCardsProof.SetHand(game, me, Cutlass);
        PlayerTask lone = Move(game, me, line, stats, 0, "the lone cutlass guard");
        Check(lone.PlayerTaskType != PlayerTaskType.TRADE_CARD,
            "a lone Cutlass over the same weapon is not traded away (got " + lone.PlayerTaskType + ")");
        LeagueCardsProof.SetHand(game, me, Pickaxe);
        PlayerTask pickaxe = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseSetup, "the pickaxe swap");
        Check(pickaxe.Source?.Card.Id == Pickaxe, "the Pickaxe swaps in over the Cutlass (got " + pickaxe.Source?.Card.Id + ")");
        Check(me.Hero.Weapon?.Card.Id == Pickaxe, "the Pickaxe is the equipped weapon");

        // ② 自伤闸：自己的和对面各一只淡水怪，鬼魅攻击只许指对面（要在组合件段之前跑——那一段会把英雄技能
        //    和攻击耗尽、只剩结束回合，回合翻到对面之后这里判到的就是对面的动作表了）。
        LeagueCardsProof.Summon(me, MechanicProof.Wisp);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.SetHand(game, me, Ghostly);
        MechanicProof.Mana(me, 10);
        PlayerTask hit = Move(game, me, line, stats, 0, "the self-damage guard");
        Check(hit.Source?.Card.Id == Ghostly
            && (hit.Target == foe.Hero || hit.Target is Minion victim && victim.Controller != me),
            "the Ghostly Strike never points at our own side (got " + hit.Target?.Card?.Id + ")");

        // 清杂纪律（致聋术的贪心漏口）：真威胁（3 攻 raptor）在场时致聋术不点下限之下的杂毛——防守门自己
        // 只开 ≥4 攻的威胁，这条堵的是门没开时贪心的目标选择。
        LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        LeagueCardsProof.SetHand(game, me, Deafen);
        MechanicProof.Mana(me, 10);
        PlayerTask mute = Move(game, me, line, stats, 0, "the deafen floor");
        Check(!(mute.Source?.Card?.Id == Deafen && mute.Target is Minion trash && trash.Card.Id == MechanicProof.Wisp),
            "the Deafen never lands on a sub-floor token while a real threat stands (got "
            + mute.Source?.Card?.Id + " on " + mute.Target?.Card?.Id + ")");

        // ③ 手里的组合件全被扣住（2 费预算）：巨怪（8 费且垫料不在——没得垫的例外只在付得起时放行）、
        //    巨人（12 费）、一件不留（8 费）、暗影步（场上没有巨怪）、伺机待发、殒命暗影、币（没有连击牌可喂）
        //    ——禁完不空，只剩技能/结束回合。
        LeagueCardsProof.SetHand(game, me, Giant, Leave, Goliath, Shadowstep, Prep, Demise, FakeCoin);
        MechanicProof.Mana(me, 2);
        PlayerTask robbed = Move(game, me, line, stats, MiracleRogueLinePolicy.PhaseOrdinary, "the piece guard");
        Check(robbed.PlayerTaskType != PlayerTaskType.PLAY_CARD && robbed.PlayerTaskType != PlayerTaskType.TRADE_CARD,
            "with a two-mana budget the fallback keeps the Giant, the Leave, the Goliath, the Shadowstep, the Prep,"
            + " the Demise and the coin away (got " + robbed.Source?.Card?.Id + ", " + robbed.PlayerTaskType + ")");
        Check(MechanicProof.Hand(me).Length == 7, "nothing was played out of the guarded hand");
    }

    // 断言 5（真实联赛对局冒烟）：对快攻、控制、镜像各两个种子、两个座位，「线名的动作必须合法」在每个决定上；
    // 阶段计数与每局统计照录音策略那样记并查范围。
    private static (int[] Phases, int Games, int Unfinished, int Goliaths, int Bounces, int Plunders)
        RealGames(DeckList rogue, DeckList aggro, DeckList control)
    {
        var phases = new int[9];
        int games = 0, unfinished = 0, goliaths = 0, bounces = 0, plunders = 0;
        foreach (DeckList other in new[] { aggro, control, rogue })
            for (int seed = 1; seed <= 2; seed++)
                for (int seat = 1; seat <= 2; seat++)
                {
                    var watching = new Watching(new MiracleRogueLinePolicy(new GreedyPolicy(seed * 5 + seat)), phases);
                    var spec = seat == 1 ? new GameSpec(rogue, other, seed + 20, seat) : new GameSpec(other, rogue, seed + 20, seat % 2 + 1);
                    var greedy = new GreedyPolicy(seed * 5 + 3 - seat);
                    GameResult result = Runner.Play(spec, seat == 1 ? watching : greedy, seat == 2 ? watching : greedy, check: true);
                    games++;
                    if (!result.Finished)
                    {
                        unfinished++;
                        Console.WriteLine("  note: " + other.Archetype + " seat " + seat + " not finished: "
                            + (result.Error ?? "-").Split('\n')[0]);
                    }
                    Check(!result.Crashed, "the line plays a whole game without crashing: " + (result.Error ?? "ok"));
                    int[] stats = watching.Stats;
                    Check(stats[0] == 0 || stats[0] <= result.Turns, "the Goliath's turn is a real turn (" + stats[0] + ")");
                    Check(stats[1] == 0 || stats[1] <= result.Turns, "the Giant's turn is a real turn (" + stats[1] + ")");
                    Check(stats[2] == 0 || stats[2] <= result.Turns, "the Leave's turn is a real turn (" + stats[2] + ")");
                    Check(stats[3] >= 0 && stats[6] >= 0, "the counts are never negative (bounces " + stats[3]
                        + ", clears " + stats[6] + ")");
                    Check(stats[4] >= 0 && stats[5] >= 0, "the peaks are never negative (played " + stats[4]
                        + ", drawn " + stats[5] + ")");
                    Check(stats[7] >= 0, "the spell count is never negative (" + stats[7] + ")");
                    if (stats[0] > 0) goliaths++;
                    bounces += stats[3];
                    plunders += stats[6];
                }
        Check(phases[MiracleRogueLinePolicy.PhaseMulligan] >= 6, $"{phases[MiracleRogueLinePolicy.PhaseMulligan]} mulligan decisions");
        Check(phases[MiracleRogueLinePolicy.PhaseDig] >= 1 && phases[MiracleRogueLinePolicy.PhaseSetup] >= 1,
            $"the line reaches the dig and the setup: dig {phases[MiracleRogueLinePolicy.PhaseDig]},"
            + $" setup {phases[MiracleRogueLinePolicy.PhaseSetup]}");
        Check(phases[MiracleRogueLinePolicy.PhaseDefend] + phases[MiracleRogueLinePolicy.PhaseCombo] >= 1,
            $"an opponent or win-engine branch is reached in the real games: defend {phases[MiracleRogueLinePolicy.PhaseDefend]},"
            + $" combo {phases[MiracleRogueLinePolicy.PhaseCombo]}");
        return (phases, games, unfinished, goliaths, bounces, plunders);
    }

    // 线策略加上记账：每个决定它挑的动作必须在合法清单里，按阶段计数，每局的统计照录音策略那样记。
    private sealed class Watching : IPolicy
    {
        private readonly MiracleRogueLinePolicy _line;
        private readonly int[] _phases;
        public int[] Stats { get; } = new int[SampleWriter.Stats];
        public Watching(MiracleRogueLinePolicy line, int[] phases) { _line = line; _phases = phases; }
        public string Name => "watching " + _line.Name;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            (PlayerTask task, int phase) = _line.Judge(game, player, legal);
            Proof.Check(task != null && legal.Contains(task), $"the line names a legal action (phase {phase}, turn {game.Turn})");
            _phases[phase]++;
            _line.Watch(game, player, task, Stats);
            return task;
        }
    }
}
