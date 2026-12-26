using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// XL Seedlock（亡语种子术）的线策略（sim/league/SeedlockLinePolicy.cs）：换牌照指导 hsmonk 留牌表逐张钉
// （铺场一路、慢速一路）；任务线按真实口径钉——恶魔之种进任务位、自伤泵推三段（每段 12 点、只数本方来源、
// 超额不结转）、每段完成当场结算吸血打 3、第三段把塔姆辛送进手；巨人收割按引擎的减费现值钉（熔核 5 费=
// 累计 15 伤、血肉 9 费=本回合 1 次变动、恐魔 0 费=累计自伤 15）、塔姆辛的战吼安全闸与恐魔的休眠赌闸逐条钉；
// 转嫁后的自伤泵真的打到对面脸（线自身毫发无损）；斩杀倾泻、亵渎链/地狱烈焰/子弹幕残片/火焰灾祸祭换/
// 掩息海星、治疗石兜底、灵界/咒怨之墓/芬利的抽滤闸、贪心的护栏（时机件/自伤方向件/指自己人的目标）逐条钉。
// 引擎口径差异（与 guide 文本不一致处，均以引擎为准，guide 待改）：
// ① 任务线的「吸血：对敌方英雄打 3」只在每段完成当场结算（TheDemonSeed.DamageStep），第三段之后英雄能力
//    仍是生命分流——guide §2/§4 T6+「任务线完成后英雄能力变成对敌方英雄 3 点吸血无限续航」在引擎不成立；
//    塔姆辛之后的每回合输出靠自伤转嫁 + 转向后的生命分流，线按此写。
// ② 熔核巨人的减费是「全对局累计已受生命伤害」（HofCardsGen 的 AdaptiveCostEffect p => Hero.Damage），
//    不是 guide 附录说的「每缺 1 血减 1 费」——回血不恢复折扣；40 血开局是容错不是折扣基数。线读实体现值。
// ③ 超光子弹幕是 6+法强点伤害在敌方全体（含对面英雄）间随机均摊（TachyonBarrage 的 SplitHits），
//    guide 决策点 7 的「优先打 3 个 2 血以上目标的分配」没有这个决策点；线只在对面 ≥2 随从时开它。
// ④ 血肉巨人按「本回合英雄生命变动次数」减费（SCH_140 的 HistoryFacts 口径，自伤和回血都算）——治疗石
//    的兜底回血也在给血肉巨人打折（guide 附录一致）；线读实体现值不自己估。另：开局的雷纳索尔 40 血授予
//    本身也是一条 HeroHealthChangedFact（30→40@T1，行动方=先手），血肉巨人把开局授予也数进去——先手的
//    血肉天生便宜 1 费（后手不受，行动方不是他），引擎口径按现状钉，线上读现值所以无感。
// ⑤ 被禁锢的恐魔按「本局自己回合累计受伤」减费（全对局累计，不是本回合）；落地先休眠一回合
//    （guide 决策点 6 一致，线按「下回合才有身材」写安全闸）。
// ⑥ 烂苹果回 12 后的延迟自伤挂在附魔的回合结束触发上（EDR_482e），第一跳在施放当回合的回合结束就落——
//    不是 guide 说的「之后两回合」；延迟自伤也是本方回合本方来源，照记任务进度、塔姆辛后转嫁给对面。
// ⑦ 咒怨之墓的发现是「牌库按卡分随机三组」的 offer（CursedCatacombs 分组后 Take(3)），线只能在 offer 里挑——
//    决策点 4 的「优先发现自伤卡/巨人」落在挑选排序上（巨人只在剩余法力付得起基础费时拿高分；offer 复本
//    不带动态减费光环）。
// ⑧ 乐队经理 ETC_080 的乐队在牌表没有备牌数据时是空的（DeckbuildingRules.Remaining 空 → 战吼无事发生）；
//    本牌表条目没带乐队数据，线把它当普通 4/4 身体。
// ⑨ 任务进度只数本方来源对自己英雄的伤害、疲劳与对方来源不给进度、超额不结转（TheDemonSeed 文件头，
//    guide §2 与附录一致）；护甲吃掉的部分不算「受到的伤害」（GDB_125 的同一口径）——晶化师先叠甲时，
//    后续自伤被甲挡掉的部分不给进度。
// 指导缺口：恐魔 TTN_462 没进指导第 3 节的留牌表，线按「换」处理（起手 9 费打不出，折扣随自伤长大）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SeedlockProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string SeedId = "926f2d2f6f02";
    private const string Seed = "SW_091", Tamsin = "SW_091t4";
    private const string Librarian = "LOOT_014", MassProd = "MIS_707", Crystallizer = "BOT_447", SpiritBomb = "BOT_222";
    private const string Geode = "DEEP_030", RaiseDead = "SCH_514", Backfire = "YOP_033", Hellfire = "CS2_062";
    private const string Soulfreeze = "DEEP_032", Broom = "SCH_311", DarkPact = "LOOT_017", Plague = "ULD_717";
    private const string Defile = "ICC_041", Soularium = "BOT_568", Catacombs = "TLC_451", Apple = "EDR_482";
    private const string Stone = "GDB_125", Barrage = "TIME_027", Finley = "TSC_908", Starfish = "TSC_926";
    private const string Manager = "ETC_080", Renathal = "REV_018", Horror = "TTN_462", FleshGiant = "SCH_140";
    private const string MoltenGiant = "EX1_620", Coin = "GAME_005", TimeShard = "TIME_025t";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static DeckList Implemented(IReadOnlyList<DeckList> decks, string archetype) =>
        decks.FirstOrDefault(candidate => candidate.Archetype.Contains(archetype, StringComparison.OrdinalIgnoreCase)
            && candidate.Cards.All(card => card.Implemented));

    [GroupProof("seedlock-line")]
    internal static void Run()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList seed = decks.Where(deck => deck.Archetype.Contains("Seedlock", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(deck => deck.Games).First();
        Check(seed.Id == SeedId, "the seedlock list is the guide's games-heaviest version " + SeedId);
        Check(seed.Hero.Class == CardClass.WARLOCK, "the seedlock list is a warlock list");
        Check(seed.Cards.Count == 40, "the seedlock list is the 40-card XL build (got " + seed.Cards.Count + ")");
        Check(seed.Cards.All(card => card.Implemented), "all 40 cards of the seedlock list are implemented");
        DeckList aggro = Implemented(decks, "Shaman");
        DeckList control = Implemented(decks, "Priest");
        Check(aggro != null && control != null, "the meta file has implemented Shaman and Priest lists to branch against");
        MulliganKeepsTheGuideTable(seed, aggro);
        TheSeedQuestProgresses();
        TheGiantsLandBeforeTamsin();
        TheSafetyGatesHold();
        TheDefendBranchClearsTheFlood(seed, aggro);
        TheHealBranchBanksTheHealthstone();
        TheDigAndTheDiscoverPick();
        TheFallbackGuardsHold();
        (int[] phases, int games, int unfinished, int quests, int tamsins) = RealGames(seed, aggro, control);
        Console.WriteLine($"PASS league xl seedlock line policy: the mulligan follows the guide's hsmonk table card by card"
            + $" per opponent kind, the quest line runs for real (the seed goes to the quest slot, the self-damage pumps"
            + $" walk all three 12-damage stages whose completion rewards hit the foe for lifesteal 3+3+3 and put Tamsin into"
            + $" the hand, Tamsin's battlecry turns every later self-damage onto the foe while our damage counter stays"
            + $" still, and the redirected crystallizer finishes the foe), the giants land before Tamsin at their engine"
            + $" costs (molten 5 after 15 cumulative damage, flesh 9 on the opening health grant alone and 8 after the"
            + $" next change, the horror free) and the"
            + $" safety gates hold both of them while the foe board holds lethal, the clear branch floats the defile chain,"
            + $" the hellfire, the barrage's time shards, the plague sacrifice and the starfish, the heal branch banks the"
            + $" healthstone, the dig branch opens the soularium, answers the catacombs discover and swaps the junk hand"
            + $" with Finley, and the fallback keeps every gated piece and every self-pointing target away from the greedy;"
            + $" in {games} real games against greedy ({unfinished} not finished): mulligan"
            + $" {phases[SeedlockLinePolicy.PhaseMulligan]}, dig {phases[SeedlockLinePolicy.PhaseDig]},"
            + $" defend {phases[SeedlockLinePolicy.PhaseDefend]}, seed {phases[SeedlockLinePolicy.PhaseSeed]},"
            + $" giants {phases[SeedlockLinePolicy.PhaseGiants]}, finish {phases[SeedlockLinePolicy.PhaseFinish]}"
            + $" decisions, the quest was played in {quests} games and Tamsin was played in {tamsins}");
    }

    // XL Seedlock（一号玩家）对术士（二号玩家）的固定局：不洗牌、跳过换牌，职业定死（对手分类认对面职业）。
    // 牌库 40 张：39 张草垛垫着、雷纳索尔王子压底（40 血开局认的是牌库里的王子，DeckbuildingRules 的口径）。
    // 引擎不洗牌时把列表倒序装填（Game 构造器 Reverse），列表末尾=牌库底、开头=顶。
    private static Game NewFixture(params string[] hand)
    {
        List<Card> cards = Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 39).ToList();
        cards.Add(Cards.FromId(Renathal));
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroClass = CardClass.WARLOCK, Player2HeroClass = CardClass.WARLOCK,
            Player1StartingHand = hand.ToList(), Player1Deck = cards.ToList(), Player2Deck = cards.ToList() });
        game.StartGame();
        return game;
    }

    // 把一局推到 XL Seedlock（一号玩家）的第 turn 个回合：两边都只出结束回合，挂着的选择随手答一个。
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
        Check(game.CurrentPlayer == game.Player1, "the fixture stopped on the warlock's turn");
    }

    // 断言 1（换牌，指导第 3 节）：留牌表逐张钉（铺场一路、慢速一路），再打一局真实换牌对一遍。
    private static void MulliganKeepsTheGuideTable(DeckList seed, DeckList aggro)
    {
        foreach ((string cardId, bool aggroKeep, bool slowKeep) in new[] {
            (Seed, true, true), (MassProd, true, true), (Librarian, true, true), (Geode, true, true),
            (Crystallizer, true, true), (Hellfire, true, true), (Backfire, true, true), (Catacombs, true, true),
            (Coin, true, true), (Defile, true, false), (Barrage, true, false), (SpiritBomb, true, false),
            (MoltenGiant, false, true), (Renathal, false, false), (Soularium, false, false), (Manager, false, false),
            (DarkPact, false, false), (Apple, false, false), (FleshGiant, false, false), (Soulfreeze, false, false),
            (Broom, false, false), (Stone, false, false), (RaiseDead, false, false), (Finley, false, false),
            (Starfish, false, false), (Horror, false, false),
        })
            Check(SeedlockLinePolicy.Keeps(cardId, CardClass.SHAMAN) == aggroKeep
                && SeedlockLinePolicy.Keeps(cardId, CardClass.PRIEST) == slowKeep
                && SeedlockLinePolicy.Keeps(cardId, CardClass.WARLOCK) == slowKeep,
                cardId + " is kept exactly when the guide's hsmonk table keeps it");
        var line = new SeedlockLinePolicy(new GreedyPolicy(1));
        var greedy = new GreedyPolicy(3);
        var game = Runner.NewGame(new GameSpec(seed, aggro, 7, 1));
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
            Check(phase == SeedlockLinePolicy.PhaseMulligan && legal.Contains(task) && task is ChooseTask,
                "the mulligan decision is a legal keep list with the mulligan phase");
            var kept = (ChooseTask)task;
            foreach (int id in mulligan.Choice.Choices)
            {
                string card = game.IdEntityDic.TryGetValue(id, out IPlayable dealt) ? dealt.Card.Id : null;
                Check(kept.Choices.Contains(id) == SeedlockLinePolicy.Keeps(card, mulligan.Opponent.HeroClass),
                    card + " is kept exactly when the line keeps it in a real mulligan");
            }
            judged++;
            Runner.Act(game, task);
        }
        Check(judged == 1 && game.Step != Step.BEGIN_MULLIGAN, "the warlock seat judged one mulligan and the game went on");
    }

    // 断言 2（任务线全程，指导 §2/§4）：恶魔之种进任务位；自伤泵推完三段（每段 12 点），前两段的完成奖励
    // 各打对面 3 点（吸血回自己）；第三段把塔姆辛送进手；塔姆辛战吼后的自伤真的转向对面（自己的伤害计数
    // 一点不动）；斩杀窗口里的转嫁倾泻收掉对面。Watch 的计数逐项对。
    private static void TheSeedQuestProgresses()
    {
        var game = NewFixture(Seed, Librarian, MassProd, Geode, Stone);
        Controller me = game.Player1, foe = game.Player2;
        var line = new SeedlockLinePolicy(new GreedyPolicy(11));
        var stats = new int[SampleWriter.Stats];
        Check(SeedlockLinePolicy.OpponentKind(me) == SeedlockLinePolicy.OppKind.Control,
            "the fixture's warlock seat is classified as control");
        Check(me.Hero.Health == 40, "the Renathal deck opens the XL game at 40 health");

        // ① T1 恶魔之种：任务线分支唯一优先级，任务牌进任务位。
        (PlayerTask seed, int seedPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(seedPhase == SeedlockLinePolicy.PhaseSeed && seed.Source?.Card.Id == Seed,
            "turn one opens with the demon seed (got " + seed.Source?.Card.Id + ", phase " + seedPhase + ")");
        Check(game.Process(seed), "the demon seed resolves");
        line.Watch(game, me, seed, stats);
        Spell quest = me.SecretZone.ModernQuests.FirstOrDefault();
        Check(quest != null && quest.Card.Id == Seed, "the demon seed sits in the quest slot");
        Check(stats[0] == game.Turn, "the watch saw the quest on the same turn");

        // ② 自伤泵推三段：每步重发驱动手（治疗石常备——预算闸因兜底在手而放开），泵→兜底→泵交替，
        // 直到塔姆辛进手。对面的奖励是三段完成各打 3 点（吸血）、共 9 点，别无来路。驱动手=赛车回火+治疗石：纯法术自伤件不站场
        // （图书管理员/源质晶簇是随从，逐回合连打会挤爆 7 格）、不洗牌库（批量生产洗 2 副本会顶爆 40 上限，
        // SetHand 回手即溢出）、不打对面（地狱烈焰会脏掉「对面伤害恰为 9」的断言）。
        for (int guard = 0; guard < 120 && !MechanicProof.Hand(me).Contains(Tamsin); guard++)
        {
            if (game.CurrentPlayer != me)
            {
                Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the fixture passes the opponent's turn");
                continue;
            }
            MechanicProof.Mana(me, 10);
            // SetHand 把整手挪回牌库，先腾位再回手（泵件每 iteration 净抽 1，不腾就顶爆 40 上限）。
            while (me.DeckZone.Count + me.HandZone.Count >= me.DeckZone.MaxSize)
                me.SetasideZone.Add(me.DeckZone.Remove(me.DeckZone[me.DeckZone.Count - 1]));
            LeagueCardsProof.SetHand(game, me, Backfire, Stone);
            List<PlayerTask> legal = Runner.Legal(game);
            Check(legal.Count > 0, $"the seed drive ran out of legal actions on turn {game.Turn}");
            (PlayerTask task, int stepPhase) = line.Judge(game, me, legal);
            Check(legal.Contains(task), "the line names a legal action in the seed drive (phase " + stepPhase + ")");
            if (stepPhase == SeedlockLinePolicy.PhaseOrdinary && task.PlayerTaskType == PlayerTaskType.END_TURN)
            {
                Check(game.Process(task), "the seed drive passes when the line is out of actions");
                continue;
            }
            Check(game.Process(task), "the seed drive resolves a phase-" + stepPhase + " action");
            line.Watch(game, me, task, stats);
        }
        Check(MechanicProof.Hand(me).Contains(Tamsin),
            "the third stage put Blightborn Tamsin into the hand (progress "
            + (quest?[GameTag.QUEST_PROGRESS] ?? -1) + "/" + (quest?[GameTag.QUEST_PROGRESS_TOTAL] ?? -1)
            + ", quests " + me.SecretZone.ModernQuests.Count + ", foe dmg " + foe.Hero.Damage
            + ", my dmg " + me.Hero.Damage + ", deck " + me.DeckZone.Count + ", hand "
            + string.Join(",", MechanicProof.Hand(me)) + ")");
        Check(me.SecretZone.ModernQuests.Count == 0, "the quest line is done");
        Check(foe.Hero.Damage == 9, "the three completion rewards dealt their lifesteal 3 each to the foe (got " + foe.Hero.Damage + ")");
        Check(stats[1] > 0, "the watch recorded Tamsin entering the hand");
        Check(stats[3] >= 10, "the watch counted the self-damage pumps (" + stats[3] + ")");
        Check(stats[4] >= 3, "the watch counted the healthstone banks (" + stats[4] + ")");

        // ③ 塔姆辛战吼：巨人分支先下她（对面没场面是安全回合）；先重发一手只剩她（自伤攒下的治疗石兜底
        // 不在手里，回血分支不会抢先）。
        LeagueCardsProof.SetHand(game, me, Tamsin);
        MechanicProof.Mana(me, 10);
        (PlayerTask tamsin, int tamsinPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(tamsinPhase == SeedlockLinePolicy.PhaseGiants && tamsin.Source?.Card.Id == Tamsin,
            "the giants branch plays Tamsin on a safe board (got " + tamsin.Source?.Card.Id + ", phase " + tamsinPhase + ")");
        Check(game.Process(tamsin), "Tamsin resolves");
        line.Watch(game, me, tamsin, stats);
        Check(stats[2] == game.Turn, "the watch saw the Tamsin play");

        // ④ 转嫁：灵魂炸弹的 4 点自伤落在对面脸上，自己的伤害计数一点不动；杂毛照死。
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.SetHand(game, me, SpiritBomb);
        MechanicProof.Mana(me, 10);
        int foeBefore = foe.Hero.Damage, meBefore = me.Hero.Damage;
        (PlayerTask burn, int burnPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(burnPhase == SeedlockLinePolicy.PhaseSeed && burn.Source?.Card.Id == SpiritBomb && burn.Target is Minion,
            "with Tamsin up the pump opens on a foe minion (got " + burn.Source?.Card.Id + ", phase " + burnPhase + ")");
        Check(game.Process(burn), "the redirected spirit bomb resolves");
        line.Watch(game, me, burn, stats);
        Check(foe.Hero.Damage == foeBefore + 4 && me.Hero.Damage == meBefore,
            "Tamsin turned the self-damage onto the foe and left us untouched (foe " + (foe.Hero.Damage - foeBefore)
            + ", us " + (me.Hero.Damage - meBefore) + ")");
        Check(foe.BoardZone.Count == 0, "the bomb's direct four also killed the wisp");

        // ⑤ 斩杀倾泻：对面 3 点有效血、手里晶化师转嫁 5 → 倾泻收尾，对局结束。
        LeagueCardsProof.SetHand(game, me, Crystallizer);
        MechanicProof.Mana(me, 10);
        MechanicProof.Damage(game, foe.Hero, 24);
        Check(foe.Hero.Health + foe.Hero.Armor == 3, "the fixture put the foe at three effective health");
        (PlayerTask kill, int killPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(killPhase == SeedlockLinePolicy.PhaseFinish && kill.Source?.Card.Id == Crystallizer,
            "the burn hand dumps when the foe is in lethal range (got " + kill.Source?.Card.Id + ", phase " + killPhase + ")");
        Check(game.Process(kill), "the finishing crystallizer resolves");
        Check(game.State == State.COMPLETE, "the redirected crystallizer finished the foe");
    }

    // 断言 3（巨人收割，指导 §4 T3-T6、决策点 5、错误条）：引擎减费现值——熔核 20−15 伤=5 费、
    // 血肉 10−1 次变动=9 费、恐魔 9−15=0 费；收割次序熔核→血肉→塔姆辛→恐魔（塔姆辛之前把巨人打完）。
    private static void TheGiantsLandBeforeTamsin()
    {
        var game = NewFixture(MoltenGiant, FleshGiant, Tamsin, Horror);
        Controller me = game.Player1;
        var line = new SeedlockLinePolicy(new GreedyPolicy(21));
        var stats = new int[SampleWriter.Stats];
        AdvanceToTurn(game, 2);
        // 开局的 40 血授予本身就是一条生命变动事实（头注④），只带着开局授予时是 10−1=9。
        Check(MechanicProof.InHand(me, FleshGiant).Cost == 9,
            "the flesh giant costs nine with only the opening health grant on the books (got "
            + MechanicProof.InHand(me, FleshGiant).Cost + ")");
        MechanicProof.Damage(game, me.Hero, 15);
        Check(MechanicProof.InHand(me, MoltenGiant).Cost == 5, "the molten giant costs five after fifteen cumulative damage");
        Check(MechanicProof.InHand(me, FleshGiant).Cost == 8,
            "the fifteen damage adds the second health change and the flesh giant costs eight (got "
            + MechanicProof.InHand(me, FleshGiant).Cost + ")");
        Check(MechanicProof.InHand(me, Horror).Cost == 0, "the horror is free after fifteen self-inflicted damage");
        MechanicProof.Mana(me, 25);
        foreach (string giant in new[] { MoltenGiant, FleshGiant, Tamsin, Horror })
        {
            (PlayerTask task, int phase) = line.Judge(game, me, Runner.Legal(game));
            Check(phase == SeedlockLinePolicy.PhaseGiants && task.Source?.Card.Id == giant,
                "the giants branch lands " + giant + " in order (got " + task.Source?.Card.Id + ", phase " + phase + ")");
            Check(game.Process(task), giant + " resolves");
            line.Watch(game, me, task, stats);
        }
        Check(me.BoardZone.Any(minion => minion.Card.Id == MoltenGiant)
            && me.BoardZone.Any(minion => minion.Card.Id == FleshGiant)
            && me.BoardZone.Any(minion => minion.Card.Id == Tamsin)
            && me.BoardZone.Any(minion => minion.Card.Id == Horror),
            "both giants, Tamsin and the horror all landed before the turn ended");
        Check(stats[5] == game.Turn && stats[6] == game.Turn && stats[2] == game.Turn,
            "the watch recorded the giants, the horror and Tamsin on the same turn");
    }

    // 断言 4（安全闸，指导 §4 T6+、决策点 6）：对面场面斩杀贴脸时塔姆辛不出战吼、恐魔不赌休眠回合；
    // 面一清两支都放开。恐魔的闸与塔姆辛的闸分开钉。
    private static void TheSafetyGatesHold()
    {
        var game = NewFixture(Tamsin);
        Controller me = game.Player1, foe = game.Player2;
        var line = new SeedlockLinePolicy(new GreedyPolicy(31));
        AdvanceToTurn(game, 6);
        for (int i = 0; i < 5; i++) LeagueCardsProof.Summon(foe, MoltenGiant);
        (PlayerTask held, int heldPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(heldPhase == SeedlockLinePolicy.PhaseOrdinary && held.Source?.Card.Id != Tamsin,
            "Tamsin is held while the foe board holds lethal (got " + held.Source?.Card.Id + ", phase " + heldPhase + ")");
        foreach (Minion giant in foe.BoardZone.ToList()) MechanicProof.Damage(game, giant, 99);
        (PlayerTask open, int openPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(openPhase == SeedlockLinePolicy.PhaseGiants && open.Source?.Card.Id == Tamsin,
            "a cleared board opens the Tamsin battlecry (got " + open.Source?.Card.Id + ", phase " + openPhase + ")");
        Check(game.Process(open), "Tamsin resolves");

        // 恐魔：塔姆辛已转向、手里只剩恐魔——对面 5 只 8 支巨人（40 点斩杀 ≥ 40−2）时按休眠赌闸扣住。
        LeagueCardsProof.SetHand(game, me, Horror);
        MechanicProof.Mana(me, 25);
        for (int i = 0; i < 5; i++) LeagueCardsProof.Summon(foe, MoltenGiant);
        (PlayerTask heldHorror, int heldHorrorPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(heldHorror.Source?.Card.Id != Horror,
            "the horror is held while its dormant turn faces lethal (got " + heldHorror.Source?.Card.Id + ")");
        foreach (Minion threat in foe.BoardZone.ToList()) MechanicProof.Damage(game, threat, 99);
        (PlayerTask openHorror, int openHorrorPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(openHorrorPhase == SeedlockLinePolicy.PhaseGiants && openHorror.Source?.Card.Id == Horror,
            "a cleared board lands the horror (got " + openHorror.Source?.Card.Id + ", phase " + openHorrorPhase + ")");
        Check(game.Process(openHorror), "the horror resolves into its dormant state");
        Check(me.BoardZone.Any(minion => minion.Card.Id == Horror), "the horror is on the board");
    }

    // 断言 5（清场与回血，指导 §4 T2-T3、决策点 1/2、错误条）：萨满牌表按铺场分类；亵渎要 1 血怪链
    // （自己的源质晶簇垫链）、地狱烈焰对面 3+ 才连自己打、子弹幕对面 2+ 开且洗时间残片、火焰灾祸在
    // 对面更多且己方全是杂毛时整场祭换、掩息海星对面大件才沉默；治疗石攒够 6 点自伤就兜底。
    private static void TheDefendBranchClearsTheFlood(DeckList seed, DeckList aggro)
    {
        var game = Runner.NewGame(new GameSpec(seed, aggro, 11, 1));
        Controller me = game.Player1, foe = game.Player2;
        AdvanceToTurn(game, 3);
        // 分类是看场面动态升级的（空场按职业=慢速，铺满 3+ 升铺场路）——两头都钉。
        Check(SeedlockLinePolicy.OpponentKind(me) == SeedlockLinePolicy.OppKind.Control,
            "an empty Shaman board is control by class");
        List<Minion> flooders = new List<Minion>();
        for (int i = 0; i < 3; i++) flooders.Add(LeagueCardsProof.Summon(foe, MechanicProof.Raptor));
        Check(SeedlockLinePolicy.OpponentKind(me) == SeedlockLinePolicy.OppKind.Aggro,
            "a flooded Shaman board upgrades to aggro");
        foreach (Minion flooder in flooders) MechanicProof.Damage(game, flooder, 99);
        var line = new SeedlockLinePolicy(new GreedyPolicy(21));

        // ① 亵渎：全场 1 血怪链（自己的源质晶簇 + 对面两只杂毛）→ 扫。
        LeagueCardsProof.SetHand(game, me, Defile);
        LeagueCardsProof.Summon(me, Geode);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.Mana(me, 6);
        (PlayerTask defile, int defilePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(defilePhase == SeedlockLinePolicy.PhaseDefend && defile.Source?.Card.Id == Defile,
            "a one-health chain opens the defile (got " + defile.Source?.Card.Id + ", phase " + defilePhase + ")");
        Check(game.Process(defile), "the defile resolves");
        Check(foe.BoardZone.Count == 0, "the defile chain killed the one-health flood");

        // ② 地狱烈焰：对面 3+ 随从（2 血的猛禽凑不出 1 血链）→ 连自己一起打（任务进度也记）。
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        LeagueCardsProof.SetHand(game, me, Hellfire);
        MechanicProof.Mana(me, 6);
        int damageBefore = me.Hero.Damage;
        (PlayerTask hellfire, int hellfirePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(hellfirePhase == SeedlockLinePolicy.PhaseDefend && hellfire.Source?.Card.Id == Hellfire,
            "a three-minion flood opens the hellfire (got " + hellfire.Source?.Card.Id + ", phase " + hellfirePhase + ")");
        Check(game.Process(hellfire), "the hellfire resolves");
        Check(foe.BoardZone.Count == 0, "the hellfire cleared the raptors");
        Check(me.Hero.Damage == damageBefore + 3, "the hellfire took its own three too (progress fuel)");

        // ③ 超光子弹幕：对面 2 随从（地狱烈焰闸不开）→ 开炮，两张时间残片进牌库。
        LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        LeagueCardsProof.SetHand(game, me, Barrage);
        MechanicProof.Mana(me, 6);
        (PlayerTask barrage, int barragePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(barragePhase == SeedlockLinePolicy.PhaseDefend && barrage.Source?.Card.Id == Barrage,
            "a two-minion board opens the barrage (got " + barrage.Source?.Card.Id + ", phase " + barragePhase + ")");
        Check(game.Process(barrage), "the barrage resolves");
        Check(me.DeckZone.Any(card => card.Card.Id == TimeShard), "the barrage shuffled time shards into the deck");

        // ④ 火焰灾祸：自己 1 只杂毛、对面 2 只 → 整场祭换（对面随从更多）。子弹幕的随机均摊可能已经把
        // 猛禽打死了，先清掉残血再摆两只新的，场面才钉得住。
        foreach (Minion leftover in foe.BoardZone.ToList()) MechanicProof.Damage(game, leftover, 99);
        LeagueCardsProof.Summon(me, MechanicProof.Wisp);
        LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        LeagueCardsProof.SetHand(game, me, Plague);
        MechanicProof.Mana(me, 6);
        (PlayerTask plague, int plaguePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(plaguePhase == SeedlockLinePolicy.PhaseDefend && plague.Source?.Card.Id == Plague,
            "a losing board opens the plague sacrifice (got " + plague.Source?.Card.Id + ", phase " + plaguePhase + ")");
        Check(game.Process(plague), "the plague resolves");
        Check(me.BoardZone.Count == 0 && foe.BoardZone.Count == 1,
            "the plague traded our wisp for one enemy minion");

        // ⑤ 掩息海星：对面大件（6 支石巨人）→ 沉默全场其他随从。
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        LeagueCardsProof.SetHand(game, me, Starfish);
        MechanicProof.Mana(me, 6);
        (PlayerTask starfish, int starfishPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(starfishPhase == SeedlockLinePolicy.PhaseDefend && starfish.Source?.Card.Id == Starfish,
            "a big threat opens the starfish (got " + starfish.Source?.Card.Id + ", phase " + starfishPhase + ")");
        Check(game.Process(starfish), "the starfish resolves");
    }

    // 断言 5b（治疗石兜底，指导决策点 1、错误条）：本回合已受伤害攒过兜底线（6）就回满——固定局单独开，
    // 本回合的受伤恰好是手动这 8 点，回上去的正是这一整笔（伤害计数归零）。
    private static void TheHealBranchBanksTheHealthstone()
    {
        var game = NewFixture(Stone);
        Controller me = game.Player1;
        var line = new SeedlockLinePolicy(new GreedyPolicy(61));
        AdvanceToTurn(game, 3);
        LeagueCardsProof.SetHand(game, me, Stone);
        MechanicProof.Mana(me, 6);
        MechanicProof.Damage(game, me.Hero, 8);
        Check(me.Hero.DamageTakenThisTurn == 8, "the fixture put eight damage on this turn's counter");
        (PlayerTask stone, int stonePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(stonePhase == SeedlockLinePolicy.PhaseDefend && stone.Source?.Card.Id == Stone,
            "banked self-damage opens the healthstone (got " + stone.Source?.Card.Id + ", phase " + stonePhase + ")");
        Check(game.Process(stone), "the healthstone resolves");
        Check(me.Hero.Damage == 0 && me.Hero.Health == 40, "the healthstone restored every point taken this turn");
    }

    // 断言 6（抽滤与发现挑选，指导 §4 T3、决策点 3/4、疲劳预案）：灵界要手牌装得下、剩蓝够打一张；
    // 咒怨之墓的发现由挑选排序回答（巨人只在付得起基础费时拿高分，治疗石最想要）；芬利只在任务线之外、
    // 手牌全是高费废牌时整手换库底；停手线按对手分级（铺场/组合技 2、慢速 4）。
    private static void TheDigAndTheDiscoverPick()
    {
        var game = NewFixture(Soularium);
        Controller me = game.Player1;
        var line = new SeedlockLinePolicy(new GreedyPolicy(41));
        AdvanceToTurn(game, 4);
        Check(SeedlockLinePolicy.OpponentKind(me) == SeedlockLinePolicy.OppKind.Control,
            "the fixture's warlock seat is classified as control");

        // ① 灵界：手牌钉成只剩它（起手另加的发牌杂毛会把手顶过 5 的上限，闸就闭了），剩蓝 5（≥3）→ 抽 3 张临时牌。
        LeagueCardsProof.SetHand(game, me, Soularium);
        MechanicProof.Mana(me, 5);
        (PlayerTask soularium, int soulariumPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(soulariumPhase == SeedlockLinePolicy.PhaseDig && soularium.Source?.Card.Id == Soularium,
            "the dig phase opens the soularium (got " + soularium.Source?.Card.Id + ", phase " + soulariumPhase + ")");
        Check(game.Process(soularium), "the soularium resolves");
        Check(MechanicProof.Hand(me).Length >= 3, "the soularium drew three temporary cards");

        // ② 咒怨之墓：0 费探牌库，发现的回答落在抽滤阶段（挑排序见下面的钉）。
        LeagueCardsProof.SetHand(game, me, Catacombs);
        MechanicProof.Mana(me, 5);
        (PlayerTask catacombs, int catacombsPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(catacombsPhase == SeedlockLinePolicy.PhaseDig && catacombs.Source?.Card.Id == Catacombs,
            "the dig phase opens the catacombs (got " + catacombs.Source?.Card.Id + ", phase " + catacombsPhase + ")");
        Check(game.Process(catacombs), "the catacombs resolves");
        (PlayerTask answer, int answerPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(answerPhase == SeedlockLinePolicy.PhaseDig && answer is ChooseTask,
            "the catacombs discover is answered in the dig phase (phase " + answerPhase + ")");
        Check(Runner.Act(game, answer), "the discover answer resolves");
        Check(MechanicProof.Hand(me).Any(card => card != Catacombs), "the discovered temporary copy reached the hand");

        // ③ 发现挑选排序（指导决策点 4）：巨人只在剩余法力付得起基础费时拿高分；治疗石压过烂苹果。
        MechanicProof.Mana(me, 1);
        Check(SeedlockLinePolicy.PickWanted(me, MoltenGiant) < SeedlockLinePolicy.PickWanted(me, Librarian),
            "a giant is not worth taking with no mana left");
        MechanicProof.Mana(me, 10);
        Check(SeedlockLinePolicy.PickWanted(me, FleshGiant) > SeedlockLinePolicy.PickWanted(me, Librarian),
            "a payable giant outranks the pumps");
        Check(SeedlockLinePolicy.PickWanted(me, Stone) > SeedlockLinePolicy.PickWanted(me, Apple),
            "the healthstone outranks the apple in a discover");

        // ④ 芬利：任务线没开、手牌全是高费废牌 → 整手换牌库底，废牌下去、库底的牌上来。
        LeagueCardsProof.SetHand(game, me, Finley, MechanicProof.Ogre, MechanicProof.Ogre, MechanicProof.Ogre);
        MechanicProof.Mana(me, 5);
        (PlayerTask finley, int finleyPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(finleyPhase == SeedlockLinePolicy.PhaseDig && finley.Source?.Card.Id == Finley,
            "a hand of expensive junk opens the Finley swap (got " + finley.Source?.Card.Id + ", phase " + finleyPhase + ")");
        Check(game.Process(finley), "the Finley swap resolves");
        Check(!MechanicProof.Hand(me).Contains(MechanicProof.Ogre), "the junk went to the deck bottom and deck cards came up");

        // ⑤ 停手线分级：铺场/组合技 2、慢速 4（指导 §4 疲劳预案）。
        Check(SeedlockLinePolicy.FatigueHoldFor(SeedlockLinePolicy.OppKind.Aggro) == SeedlockLinePolicy.FatigueHold
            && SeedlockLinePolicy.FatigueHoldFor(SeedlockLinePolicy.OppKind.Control) == 4
            && SeedlockLinePolicy.FatigueHoldFor(SeedlockLinePolicy.OppKind.Combo) == SeedlockLinePolicy.FatigueHold,
            "the dig hold line is two versus aggro and combo, four versus control");
    }

    // 断言 7（贪心护栏，防归因三死法）：时机件全被扣住时手里一张不出（禁完不空，剩英雄技能和结束回合）；
    // 灵魂炸弹/灵魂冻结不许指自己人；对面有活目标时才放开。
    private static void TheFallbackGuardsHold()
    {
        var game = NewFixture(Tamsin, Horror, DarkPact, Apple, Starfish, Plague, SpiritBomb, Soulfreeze);
        Controller me = game.Player1, foe = game.Player2;
        AdvanceToTurn(game, 4);
        var line = new SeedlockLinePolicy(new GreedyPolicy(51));

        LeagueCardsProof.SetHand(game, me, Tamsin, Horror, DarkPact, Apple, Starfish, Plague, SpiritBomb, Soulfreeze);
        (PlayerTask robbed, int robbedPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(robbedPhase == SeedlockLinePolicy.PhaseOrdinary && robbed.PlayerTaskType != PlayerTaskType.PLAY_CARD,
            "the fallback keeps every gated piece away (got " + robbed.Source?.Card.Id + ", " + robbed.PlayerTaskType
            + ", phase " + robbedPhase + ")");
        Check(MechanicProof.Hand(me).Length == 8, "nothing was played out of the guarded hand");

        // 自己的杂毛在场：灵魂炸弹/灵魂冻结只会有指自己人的合法项 → 全禁，还是不出牌。
        LeagueCardsProof.Summon(me, MechanicProof.Wisp);
        (PlayerTask robbed2, int robbed2Phase) = line.Judge(game, me, Runner.Legal(game));
        Check(!(robbed2.PlayerTaskType == PlayerTaskType.PLAY_CARD && robbed2.Source?.Card.Id is SpiritBomb or Soulfreeze
                && robbed2.Target is Minion own && own.Controller == me),
            "the bombs never point at our own minion (got " + robbed2.Source?.Card.Id + " on " + robbed2.Target?.Card?.Id
            + ", phase " + robbed2Phase + ")");

        // 对面也有杂毛时：指自己人的那支仍被禁，指对面的合法（贪心选哪支都行，但不许跨线）。
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        (PlayerTask robbed3, int robbed3Phase) = line.Judge(game, me, Runner.Legal(game));
        Check(!(robbed3.PlayerTaskType == PlayerTaskType.PLAY_CARD && robbed3.Source?.Card.Id is SpiritBomb or Soulfreeze
                && robbed3.Target is Minion mine && mine.Controller == me),
            "the bombs still never point at our own minion (got " + robbed3.Source?.Card.Id + " on "
            + robbed3.Target?.Card?.Id + ", phase " + robbed3Phase + ")");
    }

    // 断言 8（真实联赛对局冒烟）：对铺场、慢速、镜像各两个种子、两个座位，「线名的动作必须合法」在每个决定上；
    // 阶段计数与每局统计照录音策略那样记并查范围。
    private static (int[] Phases, int Games, int Unfinished, int Quests, int Tamsins) RealGames(DeckList seed, DeckList aggro, DeckList control)
    {
        var phases = new int[10];
        int games = 0, unfinished = 0, quests = 0, tamsins = 0;
        foreach (DeckList other in new[] { aggro, control, seed })
            for (int seedNumber = 1; seedNumber <= 2; seedNumber++)
                for (int seat = 1; seat <= 2; seat++)
                {
                    var watching = new Watching(new SeedlockLinePolicy(new GreedyPolicy(seedNumber * 5 + seat)), phases);
                    var spec = seat == 1 ? new GameSpec(seed, other, seedNumber + 20, seat)
                        : new GameSpec(other, seed, seedNumber + 20, seat % 2 + 1);
                    var greedy = new GreedyPolicy(seedNumber * 5 + 3 - seat);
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
                    Check(stats[0] == 0 || stats[0] <= result.Turns, "the quest's turn is a real turn (" + stats[0] + ")");
                    Check(stats[1] == 0 || stats[1] <= result.Turns, "the Tamsin-hand turn is a real turn (" + stats[1] + ")");
                    Check(stats[2] == 0 || stats[2] <= result.Turns, "the Tamsin play's turn is a real turn (" + stats[2] + ")");
                    Check(stats[5] == 0 || stats[5] <= result.Turns, "the giants' turn is a real turn (" + stats[5] + ")");
                    Check(stats[3] >= 0 && stats[4] >= 0 && stats[6] >= 0 && stats[7] >= 0,
                        "the counts are never negative (pumps " + stats[3] + ", healthstones " + stats[4]
                        + ", horrors " + stats[6] + ", clears " + stats[7] + ")");
                    if (stats[0] > 0) quests++;
                    if (stats[2] > 0) tamsins++;
                }
        Check(phases[SeedlockLinePolicy.PhaseMulligan] >= 6, $"{phases[SeedlockLinePolicy.PhaseMulligan]} mulligan decisions");
        Check(phases[SeedlockLinePolicy.PhaseSeed] >= 1, $"{phases[SeedlockLinePolicy.PhaseSeed]} seed-phase decisions");
        Check(phases[SeedlockLinePolicy.PhaseDig] + phases[SeedlockLinePolicy.PhaseDefend]
            + phases[SeedlockLinePolicy.PhaseGiants] + phases[SeedlockLinePolicy.PhaseFinish] >= 1,
            $"a dig, defend, giants or finish branch is reached in the real games: dig {phases[SeedlockLinePolicy.PhaseDig]},"
            + $" defend {phases[SeedlockLinePolicy.PhaseDefend]}, giants {phases[SeedlockLinePolicy.PhaseGiants]},"
            + $" finish {phases[SeedlockLinePolicy.PhaseFinish]}");
        return (phases, games, unfinished, quests, tamsins);
    }

    // 线策略加上记账：每个决定它挑的动作必须在合法清单里，按阶段计数，每局的统计照录音策略那样记。
    private sealed class Watching : IPolicy
    {
        private readonly SeedlockLinePolicy _line;
        private readonly int[] _phases;
        public int[] Stats { get; } = new int[SampleWriter.Stats];
        public Watching(SeedlockLinePolicy line, int[] phases) { _line = line; _phases = phases; }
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
