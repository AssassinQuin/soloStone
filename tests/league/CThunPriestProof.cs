using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 克苏恩牧的线策略（sim/league/CThunPriestLinePolicy.cs）：换牌照指导 hsmonk 296+1373 局留牌表逐张钉（快攻一路、
// 组合技/控场一路）；大哥组合按真实口径钉——巴内斯从只剩克苏恩的牌库里拉 1/1、暗影精华必出 5/5、坟里有克苏恩
// 才走安息/永恒奴役、灵质复活牌抓着克苏恩才打、对面坟场有大件时安息被扣；技能机先点满四技能（进度 15=×4）、
// 凝视只指对面随从；感知宝珠把顶上的克苏恩按回牌库底；贪心的护栏（组合件/流光之赐/麦迪文的胜利/真爱永恒/
// 沉默/焚火/噬/自愈向的英雄技能/激活）逐条钉。
// 引擎口径差异（与 guide 文本不一致处，均以引擎为准，guide 待改）：
// ① 大地坠饰 DEEP_026 发现的是把选中的牌库随从「原件抽进手」（LeagueDiscover.DrawChosen；guide §1/§4 说
//    「复制进手、牌库原件不离开」不成立）——选克苏恩=亲手把 12 费牌抽上手、毁掉暗影精华的必中，线的坠饰闸
//    只在缺血时才选克苏恩；
// ② 麦迪文的胜利 CATA_308 的 4 伤杀不动 12/12 的克苏恩本体（guide §4「自清场送克苏恩进坟场喂复活」只对
//    巴内斯 1/1、精华 5/5 的复制成立）；1 费条件是控任意传奇卡（MedivhsTriumph.ControlsLegendary——巴内斯
//    也算，武器/奥秘/任务都查）；
// ③ 灵质处决 CAP_805 给双方的「3 费复活牌」抓的是「被浆糊时各自的场面」（SlimeEm.GiveSpell 按 BoardZone
//    快照挂 CAP_805e；guide §4/错误 7 说它复活「坟场亡者」不准确——它复活的可能是对面当场的大件，也可能
//    是空抓）；
// ④ 安息 VAC_457 双方各召唤自己「死时费用最高」的死亡事件（先施法者后对手；并列随机）。死时是 1/1 的克苏恩
//    复制复活出来是 12/12 全身材（SummonRecordedDeath：实体不在墓地里就按死时定义重建）——「哪只克苏恩死了」
//    不重要，坟里有 dbf 132339 的死亡事件就够；
// ⑤ 克苏恩的凝视 BE_013t6 只开「敌方随从」的指名（SelectEntityThenContinueTask 限敌方 BOARD MINION）——
//    对面没场面时点凝视是白费一跳进度（进度位在指名前已记），线的技能挑选给空场凝视 0 分；
// ⑥ 克苏恩的激活不耗蓝、计入攻击次数（一体一回合只能点一次）；四技能没点满时引擎自己禁它攻击
//    （OldGodRules.BlocksAttack），攻击分支根本不进合法清单，线不用也不能替贪心收攻击；
// ⑦ 金光闪耀 TSC_210 的 −3 费只作用于被探底选中的那一张、且它还得是法术（CostRules 永久修正）；探底看的是
//    牌库底三张（DredgeRules.Choose → DeckZone.Take(3)），选中的放上顶；
// ⑧ 感知宝珠 SCH_259 的埋回底是回合开始的选择（TurnStartChoiceRules：答完才抽），顶牌进牌库底、武器 −1
//    耐久，这个回合抽到的是下一张；
// ⑨ 真爱永恒 ETC_335 打出它自己那一跳也算「本回合用过法术」——光环当回合关、下回合开局再开；回合结束一张
//    法术都没打就摘附魔（引擎在回合结束触发之后才清计数）；挂第二张不叠加；
// ⑩ 巴内斯 KAR_114 与暗影精华 ICC_235 的卡表费用是 5/7（引擎数据 facts/violet-hold-2026-09.json，与 guide 的
//    费用列一致；上游 KaraCardsGen/IcecrownCardsGen 注释里的 4/6 是过时文本）——「T5 巴内斯、T7 精华」的节奏
//    表按引擎费用成立。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CThunPriestProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string CthunId = "3f56c41beaa3";
    private const string Cthun = "BE_013", Wrath = "BE_013t1", Glare = "BE_013t6";
    private const string Barnes = "KAR_114", Essence = "ICC_235", Servitude = "ICC_213", Rest = "VAC_457", Pendant = "DEEP_026";
    private const string Sphere = "SCH_259", NewFate = "SCH_259t", Illuminate = "TSC_210", Visions = "UNG_029";
    private const string Palm = "DMF_187", Luminance = "SCH_302", Love = "ETC_335", Ascent = "FIR_916";
    private const string Potion = "CFM_603", Devour = "AV_324", Shard = "SW_441", Triumph = "CATA_308";
    private const string Slime = "CAP_805", Ectoplasm = "CAP_805t", Coin = "GAME_005";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static DeckList Implemented(IReadOnlyList<DeckList> decks, string archetype) =>
        decks.FirstOrDefault(candidate => candidate.Archetype.Contains(archetype, StringComparison.OrdinalIgnoreCase)
            && candidate.Cards.All(card => card.Implemented));

    [GroupProof("cthun-priest-line")]
    internal static void Run()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList cthun = decks.First(deck => deck.Id == CthunId);
        DeckList aggro = Implemented(decks, "Shaman");
        DeckList control = Implemented(decks, "Priest");
        Check(cthun.Cards.All(card => card.Implemented), "all 30 cards of the c'thun priest list are implemented");
        Check(aggro != null && control != null, "the meta file has implemented Shaman and Priest lists to branch against");
        MulliganKeepsTheGuideTable(cthun, aggro);
        TheCarryLineRunsTheEngine();
        TheSphereBuriesTheTopCthun();
        TheDefendBranchClearsTheFlood(cthun, aggro);
        TheComboGatesHold(cthun, control);
        TheFallbackGuardsHold();
        (int[] phases, int games, int unfinished, int bodies, int revives) = RealGames(cthun, aggro, control);
        Console.WriteLine($"PASS league c'thun priest line policy: the mulligan follows the guide's hsmonk table card by card"
            + $" per opponent kind, the carry line runs for real (Barnes pulls the deck's lone C'Thun as a 1/1, the machine"
            + $" clicks all four abilities up to progress 15, the Shadow Essence grows a 5/5, the Rest in Peace resurrects the"
            + $" full 12/12 only while the enemy graveyard stays cheap and the x4 window then deals 24), the sphere buries the"
            + $" top C'Thun for one durability and keeps every other top card, the aggro branch floats the ascent, the potion"
            + $" and the devour, the combo gates hold the Rest, the full-price Triumph, the Slime and the empty-captures"
            + $" Ectoplasm away, and the fallback keeps every engine piece and the enemy-side healing away from the greedy;"
            + $" in {games} real games against greedy ({unfinished} not finished): mulligan"
            + $" {phases[CThunPriestLinePolicy.PhaseMulligan]}, dig {phases[CThunPriestLinePolicy.PhaseDig]},"
            + $" defend {phases[CThunPriestLinePolicy.PhaseDefend]}, combo {phases[CThunPriestLinePolicy.PhaseCombo]},"
            + $" loop {phases[CThunPriestLinePolicy.PhaseLoop]}, finish {phases[CThunPriestLinePolicy.PhaseFinish]} decisions,"
            + $" a C'Thun body hit the board in {bodies} games and the revival spells fired {revives} times");
    }

    // 克苏恩牧（一号玩家）对牧师（二号玩家）的固定局：不洗牌、跳过换牌，职业定死（对手分类认对面职业）。
    // deckCthun 为假时牌库不含克苏恩（30 张暗影视界），用来摆「牌库没有随从」的护栏局面。
    private static Game NewFixture(bool deckCthun, params string[] hand)
    {
        IEnumerable<Card> cards = Enumerable.Repeat(Cards.FromId(Visions), deckCthun ? 29 : 30);
        if (deckCthun) cards = cards.Append(Cards.FromId(Cthun));   // 克苏恩压在牌库底：引擎不洗牌时把列表倒序装填（Game 构造器 Reverse），列表末尾=牌库底、开头=顶
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroClass = CardClass.PRIEST, Player2HeroClass = CardClass.PRIEST,
            Player1StartingHand = hand.ToList(), Player1Deck = cards.ToList(), Player2Deck = cards.ToList() });
        game.StartGame();
        return game;
    }

    // 把一局推到克苏恩牧（一号玩家）的第 turn 个回合：两边都只出结束回合，挂着的选择随手答一个。手牌要先摆好。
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
        Check(game.CurrentPlayer == game.Player1, "the fixture stopped on the priest's turn");
    }

    // 断言 1（换牌，指导第 3 节）：留牌表 20 张逐张钉（快攻一路、组合技/控场一路），再打一局真实换牌对一遍。
    private static void MulliganKeepsTheGuideTable(DeckList cthun, DeckList aggro)
    {
        foreach ((string cardId, bool aggroKeep, bool comboKeep, bool controlKeep) in new[] {
            (Sphere, true, true, true), (Barnes, true, true, true), (Illuminate, true, true, true),
            (Love, true, true, true), ("LEG_CS3_028", true, true, true), (Pendant, true, true, true),
            (Ascent, true, true, true), (Visions, true, true, true), (Palm, true, true, true), (Coin, true, true, true),
            (Potion, true, false, false), (Shard, true, false, false), (Essence, false, true, true),
            (Rest, false, false, false), ("TLC_816", false, false, false), (Devour, false, false, false),
            (Slime, false, false, false), (Cthun, false, false, false), (Triumph, false, false, false),
            (Luminance, false, false, false), (Servitude, false, false, false), (Ectoplasm, false, false, false),
        })
            Check(CThunPriestLinePolicy.Keeps(cardId, CardClass.SHAMAN) == aggroKeep
                && CThunPriestLinePolicy.Keeps(cardId, CardClass.PRIEST) == comboKeep
                && CThunPriestLinePolicy.Keeps(cardId, CardClass.WARLOCK) == controlKeep,
                cardId + " is kept exactly when the guide's hsmonk table keeps it");
        var line = new CThunPriestLinePolicy(new GreedyPolicy(1));
        var greedy = new GreedyPolicy(3);
        var game = Runner.NewGame(new GameSpec(cthun, aggro, 7, 1));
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
            Check(phase == CThunPriestLinePolicy.PhaseMulligan && legal.Contains(task) && task is ChooseTask,
                "the mulligan decision is a legal keep list with the mulligan phase");
            var kept = (ChooseTask)task;
            foreach (int id in mulligan.Choice.Choices)
            {
                string card = game.IdEntityDic.TryGetValue(id, out IPlayable dealt) ? dealt.Card.Id : null;
                Check(kept.Choices.Contains(id) == CThunPriestLinePolicy.Keeps(card, mulligan.Opponent.HeroClass),
                    card + " is kept exactly when the line keeps it in a real mulligan");
            }
            judged++;
            Runner.Act(game, task);
        }
        Check(judged == 1 && game.Step != Step.BEGIN_MULLIGAN, "the priest seat judged one mulligan and the game went on");
    }

    // 断言 2（大哥组合与计数器，指导 §2/§4）：巴内斯从只剩克苏恩的牌库拉 1/1；技能机激活后按次序挑技能
    // （对面空场凝视 0 分、愤怒第一），凝视只指对面随从并吸血；暗影精华必出 5/5；四技能点满到进度 15（×4）；
    // 杀掉两只克苏恩后安息拉回 12/12 全身材（对面坟场只有廉价亡者才放行），对面也拉回它的亡者；×4 窗口里
    // 愤怒升到 24 点。Watch 的计数逐项对。
    private static void TheCarryLineRunsTheEngine()
    {
        var game = NewFixture(true, Barnes);
        Controller me = game.Player1, foe = game.Player2;
        var line = new CThunPriestLinePolicy(new GreedyPolicy(11));
        var stats = new int[SampleWriter.Stats];
        Check(CThunPriestLinePolicy.OpponentKind(me) == CThunPriestLinePolicy.OppKind.Control,
            "the fixture's Priest seat is classified as control");

        // ① 巴内斯：牌库随从只剩克苏恩 → 组合阶段先下它，战吼拉出 1/1 克苏恩。
        MechanicProof.Mana(me, 10);
        (PlayerTask barnes, int barnesPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(barnesPhase == CThunPriestLinePolicy.PhaseCombo && barnes.Source?.Card.Id == Barnes,
            "with only C'Thun in the deck the combo phase opens with Barnes (got " + barnes.Source?.Card.Id
            + ", phase " + barnesPhase + ")");
        Check(game.Process(barnes), "Barnes resolves");
        Minion small = me.BoardZone.FirstOrDefault(minion => minion.Card.Id == Cthun);
        Check(small != null && small.AttackDamage == 1 && small.Health == 1,
            "Barnes pulled the deck's lone C'Thun as a 1/1 copy");
        line.Watch(game, me, barnes, stats);
        Check(stats[0] == game.Turn && stats[5] == game.Turn, "the watch saw the body and the Barnes on the same turn");

        // ② 技能机：激活 → 技能挑选里愤怒第一（对面没场面：凝视 0 分）→ 6 伤全在对面英雄。
        (PlayerTask activate, int loopPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(loopPhase == CThunPriestLinePolicy.PhaseLoop && activate.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD,
            "the machine activates the 1/1 C'Thun (phase " + loopPhase + ")");
        Check(game.Process(activate), "the activation resolves");
        (PlayerTask pick, int pickPhase) = line.Judge(game, me, Runner.Legal(game));
        IPlayable picked = pick is ChooseTask choose && choose.Choices.Count != 0
            && game.IdEntityDic.TryGetValue(choose.Choices[0], out IPlayable offer) ? offer : null;
        Check(pickPhase == CThunPriestLinePolicy.PhaseLoop && picked?.Card.Id == Wrath,
            "wrath ranks first on an empty enemy board (got " + picked?.Card.Id + ", phase " + pickPhase + ")");
        Check(Runner.Act(game, pick), "the ability pick resolves");
        Check(foe.Hero.Damage == 6, "wrath dealt its 6 to the enemy hero (the enemy board is empty)");
        line.Watch(game, me, activate, stats);
        Check(stats[2] == 1 && stats[3] == 0 && stats[1] == 0, "the watch counted one x1 activation");

        // ③ 暗影精华：先让技能机把 1/1 本回合还能点的第二跳点掉（引擎口径 OldGodRules.Recipe 的 FreeTurn 位：
        //   每回合首点不占攻击、同回合第二跳才耗攻击并进疲劳），点完技能机才轮到组合阶段；牌库随从仍是
        //   克苏恩一根独苗（巴内斯的复制不回牌库，原件没动）→ 必出 5/5 克苏恩。
        for (int guard = 0; guard < 4; guard++)
        {
            (PlayerTask machine, int machinePhase) = line.Judge(game, me, Runner.Legal(game));
            if (machinePhase != CThunPriestLinePolicy.PhaseLoop) break;
            Check(Runner.Act(game, machine), "the machine's same-turn second click resolves");
            List<PlayerTask> clickAnswers = Runner.Legal(game);
            while (clickAnswers.Count > 0 && clickAnswers.All(option => option is ChooseTask))
            {
                (PlayerTask clickAnswer, int clickAnswerPhase) = line.Judge(game, me, clickAnswers);
                Check(clickAnswerPhase == CThunPriestLinePolicy.PhaseLoop, "the click's follow-up stays in the loop phase");
                Check(Runner.Act(game, clickAnswer), "the click's follow-up choice resolves");
                clickAnswers = Runner.Legal(game);
            }
        }
        LeagueCardsProof.SetHand(game, me, Essence);
        MechanicProof.Mana(me, 10);
        (PlayerTask essence, int essencePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(essencePhase == CThunPriestLinePolicy.PhaseCombo && essence.Source?.Card.Id == Essence,
            "the deck still holds only C'Thun: the Shadow Essence fires (got " + essence.Source?.Card.Id
            + ", phase " + essencePhase + ")");
        Check(game.Process(essence), "the Shadow Essence resolves");
        Minion body = me.BoardZone.FirstOrDefault(minion => minion.Card.Id == Cthun && minion.Health == 5);
        Check(body != null && body.AttackDamage == 5, "the essence grew a 5/5 C'Thun");
        line.Watch(game, me, essence, stats);
        Check(stats[6] == 1, "the watch counted one Shadow Essence");

        // ④ 凝视：对面有 1 血随从能点杀 → 挑凝视；指名只开敌方随从，点杀最高攻的那只，吸 5 血。
        MechanicProof.Damage(game, me.Hero, 8);
        int faceBefore = me.Hero.Health;
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.Mana(me, 10);
        (PlayerTask activate2, int loopPhase2) = line.Judge(game, me, Runner.Legal(game));
        Check(loopPhase2 == CThunPriestLinePolicy.PhaseLoop && activate2.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD,
            "the machine activates the 5/5 next (phase " + loopPhase2 + ")");
        Check(game.Process(activate2), "the second activation resolves");
        (PlayerTask glarePick, int glarePhase) = line.Judge(game, me, Runner.Legal(game));
        IPlayable glare = glarePick is ChooseTask glareChoose && glareChoose.Choices.Count != 0
            && game.IdEntityDic.TryGetValue(glareChoose.Choices[0], out IPlayable glareOffer) ? glareOffer : null;
        Check(glarePhase == CThunPriestLinePolicy.PhaseLoop && glare?.Card.Id == Glare,
            "a killable enemy minion puts the glare first (got " + glare?.Card.Id + ", phase " + glarePhase + ")");
        Check(Runner.Act(game, glarePick), "the glare pick resolves");
        (PlayerTask glareTarget, int glareTargetPhase) = line.Judge(game, me, Runner.Legal(game));
        Minion wisp = foe.BoardZone.FirstOrDefault(minion => minion.Card.Id == MechanicProof.Wisp);
        Check(glareTargetPhase == CThunPriestLinePolicy.PhaseLoop && glareTarget is ChooseTask glareNaming
            && glareNaming.Choices.Contains(wisp.Id),
            "the glare names the enemy minion (got " + (glareTarget is ChooseTask glarePickTask && glarePickTask.Choices.Count != 0
                && game.IdEntityDic.TryGetValue(glarePickTask.Choices[0], out IPlayable glareNamed) ? glareNamed.Card.Id : "-")
            + ", phase " + glareTargetPhase + ")");
        Check(Runner.Act(game, glareTarget), "the glare resolves");
        Check(foe.BoardZone.Count == 0, "the glare killed the one-health wisp");
        Check(me.Hero.Health == faceBefore + 5, "the glare's lifesteal healed the hero for 5");
        line.Watch(game, me, activate2, stats);

        // ⑤ 点满四技能：每回合各点一次，进度位涨到 15（×4 解锁，指导决策点 4）。
        for (int guard = 0; guard < 24 && CthunRules.Progress(me) != 15; guard++)
        {
            if (game.CurrentPlayer != me)
                Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the fixture passes the opponent's turn");
            else
            {
                if (foe.BoardZone.Count == 0) LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
                List<PlayerTask> legal = Runner.Legal(game);
                PlayerTask next = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD
                    && task.Source?.Card.Id == Cthun);
                if (next == null)
                    Check(game.Process(EndTurnTask.Any(me)), "the fixture passes the priest's turn between activations");
                else
                {
                    Check(game.Process(next), "an ability activation resolves");
                    List<PlayerTask> answers = Runner.Legal(game);
                    while (answers.Count > 0 && answers.All(option => option is ChooseTask))
                    {
                        (PlayerTask answer, int answerPhase) = line.Judge(game, me, answers);
                        Check(answerPhase == CThunPriestLinePolicy.PhaseLoop, "the ability answer stays in the loop phase");
                        Check(Runner.Act(game, answer), "the ability's follow-up choice resolves");
                        answers = Runner.Legal(game);
                    }
                    line.Watch(game, me, next, stats);
                }
            }
        }
        Check(CthunRules.Progress(me) == 15, "all four abilities have fired (progress 15, the x4 window)");
        Check(stats[1] > 0, "the watch recorded the x4 unlock turn");
        for (int guard = 0; guard < 4 && game.CurrentPlayer != me; guard++)
            Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the fixture passes back to the priest's turn");

        // ⑥ 安息：杀掉两只克苏恩，对面坟场只有 1 费亡者 → 放行，拉回 12/12 全身材，对面也拉回它的亡者。
        foreach (Minion dead in me.BoardZone.Where(minion => minion.Card.Id == Cthun).ToList())
            MechanicProof.Damage(game, dead, 99);
        LeagueCardsProof.SetHand(game, me, Rest);
        MechanicProof.Mana(me, 10);
        (PlayerTask rest, int restPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(restPhase == CThunPriestLinePolicy.PhaseCombo && rest.Source?.Card.Id == Rest,
            "with C'Thun dead and a cheap enemy graveyard the Rest fires (got " + rest.Source?.Card.Id
            + ", phase " + restPhase + ")");
        Check(game.Process(rest), "the Rest resolves");
        Minion revived = me.BoardZone.FirstOrDefault(minion => minion.Card.Id == Cthun && minion.Health == 12);
        Check(revived != null && revived.AttackDamage == 12, "the resurrected C'Thun is the full 12/12 body");
        Check(foe.BoardZone.Any(minion => minion.Card.Id == MechanicProof.Wisp), "the enemy side resurrected its own cheap dead");
        line.Watch(game, me, rest, stats);
        Check(stats[4] == 1, "the watch counted one revival spell");

        // ⑦ ×4 窗口：对面场面清空，激活复活的克苏恩，愤怒按 24 点结算（对面脸兜底）。
        foreach (Minion clear in foe.BoardZone.ToList())
            MechanicProof.Damage(game, clear, 99);
        Check(foe.BoardZone.Count == 0, "the fixture cleared the enemy board for the x4 wrath");
        MechanicProof.Mana(me, 10);
        (PlayerTask activate4, int loopPhase4) = line.Judge(game, me, Runner.Legal(game));
        Check(loopPhase4 == CThunPriestLinePolicy.PhaseLoop && activate4.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD,
            "the machine activates the revived body in the x4 window (phase " + loopPhase4 + ")");
        int faceBefore4 = foe.Hero.Damage;
        Check(game.Process(activate4), "the x4 activation resolves");
        (PlayerTask pick4, int pickPhase4) = line.Judge(game, me, Runner.Legal(game));
        IPlayable picked4 = pick4 is ChooseTask choose4 && choose4.Choices.Count != 0
            && game.IdEntityDic.TryGetValue(choose4.Choices[0], out IPlayable offer4) ? offer4 : null;
        Check(pickPhase4 == CThunPriestLinePolicy.PhaseLoop && picked4?.Card.Id == Wrath,
            "x4 wrath ranks first (got " + picked4?.Card.Id + ", phase " + pickPhase4 + ")");
        Check(Runner.Act(game, pick4), "the x4 wrath resolves");
        int dealt4 = foe.Hero.Damage - faceBefore4;
        Check(dealt4 >= 19 && game.State == State.COMPLETE,
            "the quadrupled wrath is the finisher: the hero only had nineteen health left (six from the first wrath,"
            + " five from the machine's mid-turn wrath) and the split burns until lethal (dealt " + dealt4 + ")");
        line.Watch(game, me, activate4, stats);
        Check(stats[3] > 0, "the watch saw an activation in the x4 window (the completing click also reads 15 after processing)");
    }

    // 断言 3（感知宝珠的回合开始选择，指导 §4 布局期）：顶牌不是克苏恩 → 照常抽（选顶牌那支）；顶牌是克苏恩
    // → 新的命运埋回底（−1 耐久、这回合抽到的是下一张，克苏恩留在牌库）。
    private static void TheSphereBuriesTheTopCthun()
    {
        var game = NewFixture(true, Sphere, Illuminate);
        Controller me = game.Player1;
        var line = new CThunPriestLinePolicy(new GreedyPolicy(21));

        // ① 装宝珠（抽滤阶段）。
        MechanicProof.Mana(me, 10);
        (PlayerTask equip, int equipPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(equipPhase == CThunPriestLinePolicy.PhaseDig && equip.Source?.Card.Id == Sphere,
            "with no weapon the dig phase equips the sphere (got " + equip.Source?.Card.Id + ", phase " + equipPhase + ")");
        Check(game.Process(equip), "the sphere equips");

        // ② 顶牌不是克苏恩：照常抽（答案选顶牌那支，不选新的命运）。
        LeagueCardsProof.PutOnTop(me, Illuminate);
        Check(me.DeckZone.TopCard.Card.Id == Illuminate, "the fixture put the Illuminate on top");
        Check(game.Process(EndTurnTask.Any(me)), "the fixture ends the priest's turn");
        for (int guard = 0; guard < 4 && game.CurrentPlayer != me; guard++)
            Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the fixture passes to the priest's turn");
        (PlayerTask keep, int keepPhase) = line.Judge(game, me, Runner.Legal(game));
        IPlayable keepPicked = keep is ChooseTask keepChoose && keepChoose.Choices.Count != 0
            && game.IdEntityDic.TryGetValue(keepChoose.Choices[0], out IPlayable keepOffer) ? keepOffer : null;
        Check(keepPhase == CThunPriestLinePolicy.PhaseDig && keepPicked?.Card.Id != NewFate,
            "a non-C'Thun top card is drawn normally (got " + keepPicked?.Card.Id + ", phase " + keepPhase + ")");
        Check(Runner.Act(game, keep), "the keep answer resolves and the turn goes on");
        Check(MechanicProof.Hand(me).Any(card => card == Illuminate), "the top card was drawn into the hand");

        // ③ 顶牌是克苏恩：新的命运埋回底（−1 耐久），克苏恩留在牌库，这个回合抽到的是下一张。
        LeagueCardsProof.PutOnTop(me, Cthun);
        Check(me.DeckZone.TopCard.Card.Id == Cthun, "the fixture put the C'Thun on top");
        int durability = me.Hero.Weapon.Durability;
        Check(game.Process(EndTurnTask.Any(me)), "the fixture ends the priest's turn again");
        for (int guard = 0; guard < 4 && game.CurrentPlayer != me; guard++)
            Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the fixture passes to the priest's turn again");
        (PlayerTask bury, int buryPhase) = line.Judge(game, me, Runner.Legal(game));
        IPlayable buryPicked = bury is ChooseTask buryChoose && buryChoose.Choices.Count != 0
            && game.IdEntityDic.TryGetValue(buryChoose.Choices[0], out IPlayable buryOffer) ? buryOffer : null;
        Check(buryPhase == CThunPriestLinePolicy.PhaseDig && buryPicked?.Card.Id == NewFate,
            "a top C'Thun is buried with A New Fate (got " + buryPicked?.Card.Id + ", phase " + buryPhase + ")");
        Check(Runner.Act(game, bury), "the bury answer resolves");
        Check(me.Hero.Weapon.Durability == durability - 1, "the bury cost one durability");
        Check(me.DeckZone.TopCard.Card.Id != Cthun && me.DeckZone.Any(card => card.Card.Id == Cthun),
            "the C'Thun went to the bottom and stayed in the deck");
        Check(!MechanicProof.Hand(me).Any(card => card == Cthun), "the C'Thun did not come to the hand");
    }

    // 断言 4（对快攻防守，指导 §3 快攻一路）：对面铺 2+ 随从先挂焚火飞升；疯狂药水抢 ≤2 攻的打手；
    // 暗言术：噬垫在自己最能吃的随从上清一波；纳鲁碎片留到对面有圣盾/亡语才打。萨满牌表按快攻分类。
    private static void TheDefendBranchClearsTheFlood(DeckList cthun, DeckList aggro)
    {
        var game = Runner.NewGame(new GameSpec(cthun, aggro, 11, 1));
        Controller me = game.Player1, foe = game.Player2;
        AdvanceToTurn(game, 3);
        Check(CThunPriestLinePolicy.OpponentKind(me) == CThunPriestLinePolicy.OppKind.Aggro,
            "the Shaman list is classified as aggro");
        var line = new CThunPriestLinePolicy(new GreedyPolicy(21));

        // ① 焚火飞升：对面 2+ 随从就挂（引擎口径：伤害 1 起、攥在手里每回合升档）。
        LeagueCardsProof.SetHand(game, me, Ascent, Potion, Devour);
        MechanicProof.Mana(me, 6);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        (PlayerTask ascent, int ascentPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(ascentPhase == CThunPriestLinePolicy.PhaseDefend && ascent.Source?.Card.Id == Ascent,
            "two enemy minions open the defend phase with the ascent (got " + ascent.Source?.Card.Id
            + ", phase " + ascentPhase + ")");
        Check(game.Process(ascent), "the ascent resolves");
        Check(foe.BoardZone.Count == 0, "the flood of one-health minions died to the ascent");

        // ② 疯狂药水：抢 ≤2 攻的打手（需要一个随从位）。
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.SetHand(game, me, Potion);
        MechanicProof.Mana(me, 6);
        (PlayerTask potion, int potionPhase) = line.Judge(game, me, Runner.Legal(game));
        Minion stolen = foe.BoardZone.FirstOrDefault(minion => minion.Card.Id == MechanicProof.Wisp);
        Check(potionPhase == CThunPriestLinePolicy.PhaseDefend && potion.Source?.Card.Id == Potion && potion.Target == stolen,
            "the potion steals the two-or-less attacker (got " + potion.Source?.Card.Id + " on "
            + potion.Target?.Card?.Id + ", phase " + potionPhase + ")");
        Check(game.Process(potion), "the potion resolves");
        Check(me.BoardZone.Any(minion => minion.Card.Id == MechanicProof.Wisp), "the stolen wisp fights on our side this turn");

        // ③ 暗言术：噬：对面 3+ 随从时垫在自己最能吃的随从身上，全场其他随从各掉 1 血。
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        Minion carrier = LeagueCardsProof.Summon(me, MechanicProof.Ogre);
        LeagueCardsProof.SetHand(game, me, Devour);
        MechanicProof.Mana(me, 6);
        (PlayerTask devour, int devourPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(devourPhase == CThunPriestLinePolicy.PhaseDefend && devour.Source?.Card.Id == Devour && devour.Target == carrier,
            "the devour rides our tankiest minion (got " + devour.Source?.Card.Id + " on " + devour.Target?.Card?.Id
            + ", phase " + devourPhase + ")");
        Check(game.Process(devour), "the devour resolves");
        Check(foe.BoardZone.Count == 0, "the devour's chip killed every one-health enemy");
    }

    // 断言 5（组合闸，指导决策点 3/5、错误 3/6/7）：对面坟场有大件时安息被扣（我坟有克苏恩也不放）；
    // 麦迪文的胜利 5 费对面满场才打、传奇在场 1 费才放开；灵质处决对面满 3 随从才打，打完双方的复活牌
    // 到手、抓着克苏恩的那张把 12/12 拉回来；大地坠饰把巴内斯原件抽进手（引擎口径）。
    private static void TheComboGatesHold(DeckList cthun, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(cthun, control, 13, 1));
        Controller me = game.Player1, foe = game.Player2;
        AdvanceToTurn(game, 4);
        Check(CThunPriestLinePolicy.OpponentKind(me) == CThunPriestLinePolicy.OppKind.Control,
            "the Priest list is classified as control");
        var line = new CThunPriestLinePolicy(new GreedyPolicy(31));

        // ① 安息闸：我坟有克苏恩 + 对面坟有 6 费亡者 → 被扣（贪心剩结束回合/英雄技能，没有死闸）。
        Minion body = LeagueCardsProof.Summon(me, Cthun);
        MechanicProof.Damage(game, body, 99);
        Minion ogre = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        MechanicProof.Damage(game, ogre, 99);
        LeagueCardsProof.SetHand(game, me, Rest);
        MechanicProof.Mana(me, 10);
        (PlayerTask held, int heldPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(held.Source?.Card.Id != Rest && heldPhase == CThunPriestLinePolicy.PhaseOrdinary
            && (held.PlayerTaskType == PlayerTaskType.END_TURN || held.PlayerTaskType == PlayerTaskType.HERO_POWER),
            "the Rest is held while the enemy graveyard holds a six-cost ogre (got " + held.Source?.Card.Id
            + ", " + held.PlayerTaskType + ", phase " + heldPhase + ")");

        // ② 麦迪文的胜利：没传奇在场（5 费）对面不满 3 随从不打；对面满 3 随从放开；传奇在场 1 费连一只也清。
        LeagueCardsProof.SetHand(game, me, Triumph);
        MechanicProof.Mana(me, 10);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        (PlayerTask heldTriumph, int heldTriumphPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(heldTriumph.Source?.Card.Id != Triumph && heldTriumphPhase == CThunPriestLinePolicy.PhaseOrdinary,
            "a full-price Triumph is held while the enemy board is thin (got " + heldTriumph.Source?.Card.Id
            + ", phase " + heldTriumphPhase + ")");
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        (PlayerTask triumph, int triumphPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(triumphPhase == CThunPriestLinePolicy.PhaseCombo && triumph.Source?.Card.Id == Triumph,
            "a full-price Triumph fires on a full enemy board (got " + triumph.Source?.Card.Id + ", phase " + triumphPhase + ")");
        Check(game.Process(triumph), "the Triumph resolves");
        Check(foe.BoardZone.Count == 0, "the Triumph cleared the flood");
        LeagueCardsProof.Summon(me, Barnes);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.SetHand(game, me, Triumph);
        MechanicProof.Mana(me, 10);
        (PlayerTask cheap, int cheapPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(cheapPhase == CThunPriestLinePolicy.PhaseCombo && cheap.Source?.Card.Id == Triumph && cheap.Source.Cost == 1,
            "a legendary on the board drops the Triumph to one mana and it fires (got " + cheap.Source?.Card.Id
            + " at cost " + cheap.Source.Cost + ", phase " + cheapPhase + ")");
        Check(game.Process(cheap), "the one-mana Triumph resolves");
        Check(foe.BoardZone.Count == 0, "the one-mana Triumph cleared the lone wisp");

        // ③ 灵质处决与它的复活牌：对面满 3 随从才打；打完灵质复活牌直接进手（抓着克苏恩的那张把它拉回 12/12，
        // 不用 SetHand 重摆——抓捕的附魔长在复活牌实体上，换一张新的就没抓捕了）。
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.SetHand(game, me, Slime);
        MechanicProof.Mana(me, 10);
        (PlayerTask slime, int slimePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(slimePhase == CThunPriestLinePolicy.PhaseCombo && slime.Source?.Card.Id == Slime,
            "three enemy minions open the Slime (got " + slime.Source?.Card.Id + ", phase " + slimePhase + ")");
        // 克苏恩在判定之后、结算之前进场：Decide 的次序里技能机的免费点击（Loop）先于组合闸——场上有一只
        // 没点完的古神时线先点它再打 3 费的浆糊（真实对局如此）；闸本身只读对面随从数，本体挪到判定后照样可判。
        LeagueCardsProof.Summon(me, Cthun);
        Check(game.Process(slime), "the Slime resolves");
        Check(me.BoardZone.Count == 0 && foe.BoardZone.Count == 0, "the Slime cleared both boards");
        Check(MechanicProof.Hand(me).Any(card => card == Ectoplasm), "our Ectoplasm captured our own board (the C'Thun)");
        MechanicProof.Mana(me, 10);
        (PlayerTask ecto, int ectoPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(ectoPhase == CThunPriestLinePolicy.PhaseCombo && ecto.Source?.Card.Id == Ectoplasm,
            "the Ectoplasm holding the C'Thun capture fires (got " + ecto.Source?.Card.Id + ", phase " + ectoPhase + ")");
        Check(game.Process(ecto), "the Ectoplasm resolves");
        Minion recaptured = me.BoardZone.FirstOrDefault(minion => minion.Card.Id == Cthun);
        Check(recaptured != null && recaptured.AttackDamage == 12 && recaptured.Health == 12,
            "the captured C'Thun came back as the full 12/12 body");
    }

    // 断言 6（贪心护栏，防归因三死法）：组合件与时机件全被扣住时手里一张不出（禁完不空，剩英雄技能和结束回合；
    // 真爱永恒不在手里——抽滤会按时机打它，护栏局不放）；英雄技能不许指对面（牧师的技能是恢复——给对面回血
    // =送血），指自己的照打。
    private static void TheFallbackGuardsHold()
    {
        // 起手只放法术（暗影视界）：SetHand 会把旧手牌挪去牌库底——六张组件若开局在手，SetHand 后一张多余的
        // 克苏恩落进牌库，牌库随从只剩克苏恩（DeckAllCthun）为真，暗影精华的闸按设计就该放行，护栏局测不到扣牌。
        var game = NewFixture(false, Visions);
        Controller me = game.Player1, foe = game.Player2;
        AdvanceToTurn(game, 4);
        var line = new CThunPriestLinePolicy(new GreedyPolicy(41));

        LeagueCardsProof.SetHand(game, me, Cthun, Essence, Triumph, Luminance, Devour, Rest);
        MechanicProof.Mana(me, 10);
        (PlayerTask robbed, int robbedPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(robbedPhase == CThunPriestLinePolicy.PhaseOrdinary && robbed.PlayerTaskType != PlayerTaskType.PLAY_CARD,
            "the fallback keeps every engine piece and every timing piece away (got " + robbed.Source?.Card.Id
            + ", " + robbed.PlayerTaskType + ", phase " + robbedPhase + ")");
        Check(MechanicProof.Hand(me).Length == 6, "nothing was played out of the guarded hand");

        // 英雄技能：对面有伤可治时也不许指对面；自己这边有伤才放开。（食人魔扛得住 1 伤——1/1 的小精灵
        // 会被这一下打死，可治目标没了，护栏就测空了。）
        Minion hurt = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        MechanicProof.Damage(game, hurt, 1);
        (PlayerTask noHeal, int noHealPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(noHeal.PlayerTaskType != PlayerTaskType.HERO_POWER || noHeal.Target == me.Hero,
            "the hero power never points at the enemy side (got " + noHeal.PlayerTaskType + " on " + noHeal.Target?.Card?.Id
            + ", phase " + noHealPhase + ")");
        Minion ours = LeagueCardsProof.Summon(me, MechanicProof.Ogre);
        MechanicProof.Damage(game, ours, 1);
        (PlayerTask heal, int healPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(healPhase == CThunPriestLinePolicy.PhaseOrdinary && heal.PlayerTaskType == PlayerTaskType.HERO_POWER
            && (heal.Target == ours || heal.Target == me.Hero),
            "healing our own side stays open to the greedy (the line only guards the side, the greedy picks the target;"
            + " got " + heal.Target?.Card?.Id + ", phase " + healPhase + ")");
        Check(game.Process(heal), "the heal resolves");

        // 僵局兜底（高胜探针的四败全是 t37 之后的僵局疲劳死）：停手线以下贪心想空过时，有产出动作就不许
        // 空过——组合件被禁也要开发（裸打克苏恩胜过疲劳死）、能攻先攻、有法术施法；停手线以上贪心照旧
        //（上面的护栏局牌库还满，裸打克苏恩照样被拦，两条不相扰）。
        LeagueCardsProof.SetHand(game, me, Cthun, Servitude);
        MechanicProof.Mana(me, 10);
        while (me.DeckZone.Count > CThunPriestLinePolicy.FatigueHold)
            me.DeckZone.Remove(me.DeckZone[me.DeckZone.Count - 1]);
        (PlayerTask stall, int stallPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(stallPhase == CThunPriestLinePolicy.PhaseOrdinary && stall.PlayerTaskType == PlayerTaskType.PLAY_CARD
                && stall.Source?.Card.Id == Cthun,
            "below the fatigue hold a stalled hand develops the naked C'Thun instead of passing (got "
            + stall.Source?.Card.Id + ", " + stall.PlayerTaskType + ", phase " + stallPhase + ")");
        AdvanceToTurn(game, 6);
        PlayerTask breakerAttack = CThunPriestLinePolicy.StallBreaker(me, Runner.Legal(game));
        Check(breakerAttack != null && breakerAttack.PlayerTaskType is (PlayerTaskType.MINION_ATTACK
                or PlayerTaskType.HERO_ATTACK),
            "the stall breaker attacks with a ready minion instead of passing (got " + breakerAttack?.PlayerTaskType + ")");
        LeagueCardsProof.SetHand(game, me, Ascent);
        while (me.DeckZone.Count > CThunPriestLinePolicy.FatigueHold)
            me.DeckZone.Remove(me.DeckZone[me.DeckZone.Count - 1]);
        me.BoardZone.Remove(ours);
        game.DeathProcessingAndAuraUpdate();
        PlayerTask breakerSpell = CThunPriestLinePolicy.StallBreaker(me, Runner.Legal(game));
        Check(breakerSpell != null && breakerSpell.PlayerTaskType == PlayerTaskType.PLAY_CARD
                && breakerSpell.Source?.Card.Id == Ascent,
            "the stall breaker casts a spell when nothing can attack (got " + breakerSpell?.Source?.Card.Id + ")");
    }

    // 断言 7（真实联赛对局冒烟）：对快攻、控制、镜像各两个种子、两个座位，「线名的动作必须合法」在每个决定上；
    // 阶段计数与每局统计照录音策略那样记并查范围。
    private static (int[] Phases, int Games, int Unfinished, int Bodies, int Revives) RealGames(DeckList cthun, DeckList aggro, DeckList control)
    {
        var phases = new int[10];
        int games = 0, unfinished = 0, bodies = 0, revives = 0;
        foreach (DeckList other in new[] { aggro, control, cthun })
            for (int seed = 1; seed <= 2; seed++)
                for (int seat = 1; seat <= 2; seat++)
                {
                    var watching = new Watching(new CThunPriestLinePolicy(new GreedyPolicy(seed * 5 + seat)), phases);
                    var spec = seat == 1 ? new GameSpec(cthun, other, seed + 20, seat) : new GameSpec(other, cthun, seed + 20, seat % 2 + 1);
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
                    Check(stats[0] == 0 || stats[0] <= result.Turns, "the body's turn is a real turn (" + stats[0] + ")");
                    Check(stats[1] == 0 || stats[1] <= result.Turns, "the x4 unlock turn is a real turn (" + stats[1] + ")");
                    Check(stats[3] == 0 || stats[3] <= result.Turns, "the x4 click's turn is a real turn (" + stats[3] + ")");
                    Check(stats[5] == 0 || stats[5] <= result.Turns, "the Barnes turn is a real turn (" + stats[5] + ")");
                    Check(stats[2] >= 0 && stats[4] >= 0 && stats[6] >= 0 && stats[7] >= 0,
                        "the counts are never negative (activations " + stats[2] + ", revivals " + stats[4]
                        + ", essences " + stats[6] + ", slimes " + stats[7] + ")");
                    if (stats[0] > 0) bodies++;
                    if (stats[4] > 0) revives++;
                }
        Check(phases[CThunPriestLinePolicy.PhaseMulligan] >= 6, $"{phases[CThunPriestLinePolicy.PhaseMulligan]} mulligan decisions");
        Check(phases[CThunPriestLinePolicy.PhaseDig] >= 1, $"{phases[CThunPriestLinePolicy.PhaseDig]} dig decisions");
        Check(phases[CThunPriestLinePolicy.PhaseDefend] + phases[CThunPriestLinePolicy.PhaseCombo]
            + phases[CThunPriestLinePolicy.PhaseLoop] >= 1,
            $"an opponent or win-engine branch is reached in the real games: defend {phases[CThunPriestLinePolicy.PhaseDefend]},"
            + $" combo {phases[CThunPriestLinePolicy.PhaseCombo]}, loop {phases[CThunPriestLinePolicy.PhaseLoop]}");
        return (phases, games, unfinished, bodies, revives);
    }

    // 线策略加上记账：每个决定它挑的动作必须在合法清单里，按阶段计数，每局的统计照录音策略那样记。
    private sealed class Watching : IPolicy
    {
        private readonly CThunPriestLinePolicy _line;
        private readonly int[] _phases;
        public int[] Stats { get; } = new int[SampleWriter.Stats];
        public Watching(CThunPriestLinePolicy line, int[] phases) { _line = line; _phases = phases; }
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
