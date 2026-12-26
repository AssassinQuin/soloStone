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

// 幻觉贼（尤格贼）的线策略（sim/league/IllusionistRogueLinePolicy.cs）：换牌照指导 hsmonk 1,575 局留牌表逐张钉
// （快攻一路、组合技/控场一路）；搬运组合按真实对局钉——蹒跚者→幻术师连拍、亡语拉 1/1 尤格、暗影步收回 8 费真身
// 落地吃自主额外回合、死亡之影对尤格洗暗影（头脑的双发还在，一放洗六张）、技能机点疯狂只指对面；对快攻掠夺者垫段清场；贪心的护栏
// （组合件/暗影步/伺机待发/殒命暗影/自伤/币/武器/激活）逐条钉。
// 引擎口径差异（与 guide 文本不一致处，均以引擎为准，guide 待改）：
// ① 狗头人幻术师 LOOT_412 的亡语是 37.0.2 新文案——随机手牌随从变 1/1 离手（League/LOOT_412.cs 覆盖了上游
//    LootapaloozaCardsGen 的旧 CopyTask 登记；guide §2「引擎仍是旧文案、原牌留手」已过时，回手时 Minion.Reset
//    也把 1/1 附魔清掉，暗影步收回的是 7/5 本体）；
// ② 伺机待发 EX1_145 实际减 2 费（EX1_145o 由 CorePreparation.ConfigureDiscount 定义 ReduceCost(2)；Expert1CardsGen
//    注释里的「costs (3) less」是死注释，guide 的 4→2 口径与引擎一致）；
// ③ 尤格 BE_009 的费用按引擎卡表是 10（wild-meta-2026-12.json 的 version 行写 9 是统计源的错误数据）；
// ④ 尤格战吼的额外回合是自主回合（AutonomousTurnRules 由引擎 AI 替打，线不规划它；激活占攻击次数、四技能没用完
//    时引擎自己禁止它攻击——OldGodRules.BlocksAttack，线无需也无处收攻击分支）；
// ⑤ 奖品掠夺者的连击段数=结算时 NumCardsPlayedThisTurn−1（它自己已计入），圣盾要多垫一段；末日般口令无——
//    致聋术 JAM_022 的连击分支是先沉默后 2 伤，圣盾在沉默那一步就没了；
// ⑥ 死亡之影 ULD_286 的阴影（ULD_286t）是抽到时施放，召唤的复制走 SummonBlock——不带战吼，复制尤格不再给
//    额外回合；副本用被选实体「当前的卡」，1/1 状态不跟着走（实体本体仍是 BE_009）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class IllusionistRogueProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string RogueId = "f83b7bd5a407";
    private const string Yogg = "BE_009", Madness = "BE_009t2";
    private const string Illusionist = "LOOT_412", Shambler = "TID_078", ShambleEnchant = "TID_078e";
    private const string Shadowstep = "EX1_144", Prep = "EX1_145", Death = "ULD_286", ShadowToken = "ULD_286t";
    private const string Demise = "RLK_567", Agent = "CATA_200", Contact = "BAR_317", Plunderer = "DMF_519";
    private const string Cutlass = "DED_004", Pick = "DEEP_014", Swindle = "DMF_515", Map = "TLC_515";
    private const string Treasure = "TOY_510", Fishing = "TSC_916", Ghostly = "RLK_573", Deafen = "JAM_022";
    private const string FakeCoin = "CFM_630", Coin = "GAME_005";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static DeckList Implemented(IReadOnlyList<DeckList> decks, string archetype) =>
        decks.FirstOrDefault(candidate => candidate.Archetype.Contains(archetype, StringComparison.OrdinalIgnoreCase)
            && candidate.Cards.All(card => card.Implemented));

    [GroupProof("illusionist-rogue-line")]
    internal static void Run()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList rogue = decks.First(deck => deck.Id == RogueId);
        DeckList aggro = Implemented(decks, "Shaman");
        DeckList control = Implemented(decks, "Priest");
        Check(rogue.Cards.All(card => card.Implemented), "all 30 cards of the illusionist list are implemented");
        Check(aggro != null && control != null, "the meta file has implemented Shaman and Priest lists to branch against");
        MulliganKeepsTheGuideTable(rogue, aggro);
        TheCarryLineRunsTheCombo();
        TheDefendBranchClearsTheFlood(rogue, aggro);
        TheFallbackGuardsHold(rogue, control);
        ThePlanLayerWeighsTheBranches();
        TheStalledSeatDumpsEverything();
        (int[] phases, int games, int unfinished, int yoggs, int pulls) = RealGames(rogue, aggro, control);
        Console.WriteLine($"PASS league illusionist rogue line policy: the mulligan follows the guide's hsmonk table card by card"
            + $" per opponent kind, the carry line runs for real (Shambler into the discounted Illusionist, the deathrattle pulls"
            + $" the hand's Yogg as a 1/1, the Shadowstep bounces it back as an eight-cost real body whose battlecry grants the"
            + $" engine-played extra turn, the machine clicks Madness first and only at the enemy side, the Shadow of Death"
            + $" shuffles the doubled Death's six Shadows onto the board Yogg), the aggro branch floats the coin for the Plunderer's segments and"
            + $" the fallback keeps the combo pieces, the Shadowstep, the Prep, the Demise, the self-hits, the idle coins and the"
            + $" activations away from the greedy; the plan layer reads the opponent lane and the clock: a flooding priest"
            + $" seat is aggro and the lane sticks, the turn-8 window flips the trace's priest seat on face damage"
            + $" with threat while the window stays a bound, the XL giant formation stays a combo seat on the threat"
            + $" alone, a four-body chaff swarm lifts the growing flood into board control on the"
            + $" count alone, the removal floor keeps the Plunderer and the Deafen on the two-attack threats on either lane"
            + $" and off the one-attack chaff, the aggro lane caps the dig actions per turn, a seat gone three stranded"
            + $" turns under ten health without a lethal line dumps everything it can play at the all-in phase, a dying"
            + $" board-control seat leaves the one-attack flooder to the board trades and takes the attacks over from the"
            + $" greedy, the combo seat races the face with Madness, the discovery ranks the missing combo keys first and"
            + $" the slow lane keeps the deck deep; in {games} real games"
            + $" against greedy ({unfinished} not finished): mulligan"
            + $" {phases[IllusionistRogueLinePolicy.PhaseMulligan]}, dig {phases[IllusionistRogueLinePolicy.PhaseDig]},"
            + $" defend {phases[IllusionistRogueLinePolicy.PhaseDefend]}, carry {phases[IllusionistRogueLinePolicy.PhaseCarry]},"
            + $" loop {phases[IllusionistRogueLinePolicy.PhaseLoop]}, setup {phases[IllusionistRogueLinePolicy.PhaseSetup]},"
            + $" finish {phases[IllusionistRogueLinePolicy.PhaseFinish]} decisions, the Yogg landed in {yoggs} games"
            + $" and the deathrattle pulled it in {pulls}");
    }

    // 幻觉贼（一号玩家）对牧师（二号玩家）的固定局：不洗牌、跳过换牌，职业定死（死亡之影和防守分支认对手职业）。
    private static Game NewFixture(params string[] hand)
    {
        var deck = Enumerable.Repeat(Cards.FromId(Yogg), 30).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroClass = CardClass.ROGUE, Player2HeroClass = CardClass.PRIEST,
            Player1StartingHand = hand.ToList(), Player1Deck = deck.ToList(), Player2Deck = deck.ToList() });
        game.StartGame();
        return game;
    }

    // 把一局推到幻觉贼（一号玩家）的第 turn 个回合：两边都只出结束回合，挂着的选择随手答一个。手牌要先摆好。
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

    // 断言 1（换牌，指导第 3 节）：留牌表 19 张逐张钉（快攻一路、组合技/控制一路），再打一局真实换牌对一遍。
    private static void MulliganKeepsTheGuideTable(DeckList rogue, DeckList aggro)
    {
        foreach ((string cardId, bool aggroKeep, bool comboKeep, bool controlKeep) in new[] {
            (Shambler, true, true, true), (Yogg, true, true, true), (Treasure, true, true, true),
            (Pick, true, true, true), (Swindle, true, true, true), (Contact, true, true, true),
            (Cutlass, true, true, true), (Coin, true, true, true),
            (Plunderer, true, false, false), (Deafen, true, false, false),
            (Illusionist, false, true, true),
            (Shadowstep, false, false, false), (Fishing, false, false, false), (Ghostly, false, false, false),
            (FakeCoin, false, false, false), (Agent, false, false, false), (Death, false, false, false),
            (Demise, false, false, false), (Prep, false, false, false), (Map, false, false, false),
        })
            Check(IllusionistRogueLinePolicy.Keeps(cardId, CardClass.SHAMAN) == aggroKeep
                && IllusionistRogueLinePolicy.Keeps(cardId, CardClass.PRIEST) == comboKeep
                && IllusionistRogueLinePolicy.Keeps(cardId, CardClass.WARLOCK) == controlKeep,
                cardId + " is kept exactly when the guide's hsmonk table keeps it");
        var line = new IllusionistRogueLinePolicy(new GreedyPolicy(1));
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
            Check(phase == IllusionistRogueLinePolicy.PhaseMulligan && legal.Contains(task) && task is ChooseTask,
                "the mulligan decision is a legal keep list with the mulligan phase");
            var kept = (ChooseTask)task;
            foreach (int id in mulligan.Choice.Choices)
            {
                string card = game.IdEntityDic.TryGetValue(id, out IPlayable dealt) ? dealt.Card.Id : null;
                Check(kept.Choices.Contains(id) == IllusionistRogueLinePolicy.Keeps(card, mulligan.Opponent.HeroClass),
                    card + " is kept exactly when the line keeps it in a real mulligan");
            }
            judged++;
            Runner.Act(game, task);
        }
        Check(judged == 1 && game.Step != Step.BEGIN_MULLIGAN, "the rogue seat judged one mulligan and the game went on");
    }

    // 断言 2（搬运组合与计数器，指导 §2-1/§2-2）：蹒跚者→幻术师连拍、亡语把手里唯一随从拉上场变 1/1（引擎新文案，
    // 离手）、暗影步收回成 8 费 7/5 真身、战吼给引擎替打的自主额外回合；技能机先点疯狂、场面空时只指对面的脸
    // （选项里的自己人从不选）；四个技能烧完之后死亡之影才轮得到，对 7/5 尤格洗出暗影（头脑双发挂账，一放六张）。Watch 的计数逐项对。
    private static void TheCarryLineRunsTheCombo()
    {
        var game = NewFixture(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp);
        Controller me = game.Player1, foe = game.Player2;
        var line = new IllusionistRogueLinePolicy(new GreedyPolicy(11));
        var stats = new int[SampleWriter.Stats];
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Combo,
            "the fixture's Priest seat is classified as combo");

        // ① 连拍：蹒跚者（挂附魔）→ 幻术师（5−1=4），亡语把手里唯一随从（尤格）拉上场变 1/1。
        LeagueCardsProof.SetHand(game, me, Shambler, Illusionist, Yogg);
        MechanicProof.Mana(me, 10);
        (PlayerTask shambler, int shamblerPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(shamblerPhase == IllusionistRogueLinePolicy.PhaseCarry && shambler.Source?.Card.Id == Shambler,
            "with only Yogg beyond the Illusionist the carry phase opens with the Shambler (got " + shambler.Source?.Card.Id
            + ", phase " + shamblerPhase + ")");
        Check(game.Process(shambler), "the Shambler resolves");
        Check(me.AppliedEnchantments?.Any(enchant => enchant.Card.Id == ShambleEnchant) == true,
            "the Shambler's enchant is up (it has no turn limit in the engine)");
        Check(MechanicProof.InHand(me, Illusionist).Cost == 4, "the enchant discounts the Illusionist to 4");
        (PlayerTask illusionist, int illusionistPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(illusionistPhase == IllusionistRogueLinePolicy.PhaseCarry && illusionist.Source?.Card.Id == Illusionist,
            "then the discounted Illusionist follows (got " + illusionist.Source?.Card.Id + ", phase " + illusionistPhase + ")");
        Check(game.Process(illusionist), "the Illusionist enters play and the enchant kills it after the battlecry step");
        Minion small = me.BoardZone.FirstOrDefault(minion => minion.Card.Id == Yogg);
        Check(small != null && small.AttackDamage == 1 && small.Health == 1,
            "the deathrattle pulled the hand's Yogg as a 1/1 (the engine's post-37.0.2 text: the minion leaves the hand)");
        Check(!me.HandZone.Any(card => card.Card.Id == Yogg), "the pulled Yogg left the hand");
        line.Watch(game, me, illusionist, stats);
        Check(stats[3] == game.Turn && stats[5] == game.Turn, "the watch saw the 1/1 and the pull on the same turn");

        // ② 1/1 尤格也是一只完整的古神：技能机先点它（搬运前的免费 10 伤），然后才暗影步收回。
        (PlayerTask firstClick, int firstPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(firstPhase == IllusionistRogueLinePolicy.PhaseLoop && firstClick.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD,
            "the 1/1 Yogg is a live Old God: the machine clicks it before the bounce (phase " + firstPhase + ")");
        Check(game.Process(firstClick), "the 1/1's activation resolves");
        (PlayerTask firstAbility, int firstAbilityPhase) = line.Judge(game, me, Runner.Legal(game));
        IPlayable firstPicked = firstAbility is ChooseTask firstPick && firstPick.Choices.Count != 0
            && game.IdEntityDic.TryGetValue(firstPick.Choices[0], out IPlayable firstOffer) ? firstOffer : null;
        Check(firstAbilityPhase == IllusionistRogueLinePolicy.PhaseLoop && firstPicked?.Card.Id == Madness,
            "madness again ranks first (got " + firstPicked?.Card.Id + ", phase " + firstAbilityPhase + ")");
        Check(Runner.Act(game, firstAbility), "the ability pick resolves");
        (PlayerTask firstTarget, int firstTargetPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(firstTargetPhase == IllusionistRogueLinePolicy.PhaseLoop && firstTarget is ChooseTask firstName
            && firstName.Choices.Contains(foe.Hero.Id),
            "madness points at the enemy hero on an empty enemy board (got " + (firstTarget is ChooseTask firstNamed
                && firstNamed.Choices.Count != 0 && game.IdEntityDic.TryGetValue(firstNamed.Choices[0], out IPlayable firstVictim)
                ? firstVictim.Card.Id : "-") + ")");
        int firstFace = foe.Hero.Damage;
        Check(Runner.Act(game, firstTarget), "the madness resolves");
        Check(foe.Hero.Damage - firstFace == IllusionistRogueLinePolicy.MadnessDamage, "madness dealt its 10");

        // ③ 暗影步收回：先让技能机把 1/1 本回合还能点的第二跳点掉（引擎口径 OldGodRules.Recipe 的 FreeTurn 位：
        //   每回合首点不占攻击、同回合第二跳才耗攻击并进疲劳），点完技能机才轮到搬运段的暗影步
        //   （−2 费、回手清附魔）→ 8 费 7/5 真身落地 → 战吼给自主额外回合（引擎替打）。
        for (int guard = 0; guard < 4; guard++)
        {
            (PlayerTask machine, int machinePhase) = line.Judge(game, me, Runner.Legal(game));
            if (machinePhase != IllusionistRogueLinePolicy.PhaseLoop) break;
            Check(Runner.Act(game, machine), "the machine's same-turn second click resolves");
            List<PlayerTask> clickAnswers = Runner.Legal(game);
            while (clickAnswers.Count > 0 && clickAnswers.All(option => option is ChooseTask))
            {
                (PlayerTask clickAnswer, int clickAnswerPhase) = line.Judge(game, me, clickAnswers);
                Check(clickAnswerPhase == IllusionistRogueLinePolicy.PhaseLoop, "the click's follow-up stays in the loop phase");
                Check(Runner.Act(game, clickAnswer), "the click's follow-up choice resolves");
                clickAnswers = Runner.Legal(game);
            }
        }
        LeagueCardsProof.SetHand(game, me, Shadowstep);
        MechanicProof.Mana(me, 8);
        (PlayerTask step, int stepPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(stepPhase == IllusionistRogueLinePolicy.PhaseCarry && step.Source?.Card.Id == Shadowstep && step.Target == small,
            "with the click spent the Shadowstep bounces the 1/1 Yogg (got " + step.Source?.Card.Id + " on "
            + step.Target?.Card?.Id + ", phase " + stepPhase + ")");
        // 录音契约（RecordingPolicy.Choose 的次序）：Watch 在结算之前看刚选的任务——回手会把 1/1 清回 7/5
        // （Minion.Reset），结算后再 Watch，IsOneYogg 就读不到目标了。
        line.Watch(game, me, step, stats);
        Check(game.Process(step), "the Shadowstep resolves");
        IPlayable bounced = MechanicProof.InHand(me, Yogg);
        Check(bounced != null && bounced.Cost == 8,
            "the bounced Yogg costs 8 (10 minus 2; Minion.Reset dropped the 1/1 enchant with the return)");
        Check(stats[4] == 1, "the watch counted one Yogg bounce");
        (PlayerTask yogg, int yoggPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(yoggPhase == IllusionistRogueLinePolicy.PhaseCarry && yogg.Source?.Card.Id == Yogg,
            "the eight-cost real body goes straight back down (got " + yogg.Source?.Card.Id + ", phase " + yoggPhase + ")");
        Check(game.Process(yogg), "the Yogg enters play; its battlecry ends the turn and the engine plays the extra turn");
        Check(AutonomousTurnRules.HasUsed(me), "the autonomous extra turn was granted (the engine plays it, not the line)");
        line.Watch(game, me, yogg, stats);
        Check(stats[0] == game.Turn && stats[7] == 1, "the watch saw the Yogg land and the extra turn fire");

        // 过掉对面的回合，回到自己这里。
        for (int guard = 0; guard < 8 && game.CurrentPlayer != me; guard++)
            Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the fixture passes the opponent's turn");
        Check(game.CurrentPlayer == me, "the fixture is back on the rogue's turn");
        Minion god = me.BoardZone.FirstOrDefault(minion => minion.Card.Id == Yogg);
        Check(god != null && god.AttackDamage == 7 && god.Health == 5, "the replayed Yogg is the real 7/5 body");

        // ④ 真身技能机：激活 → 技能挑选里疯狂第一 → 指名只打对面（对面场面空 → 打脸，10 伤）。
        //   （自主回合里引擎 AI 先点掉了一个技能——它按 BE_009t4/t3 的偏好挑领域；激活占攻击次数，一体一回合一击。）
        int usedBefore = System.Numerics.BitOperations.PopCount((uint)OldGodRules.UsedAbilities(god));
        (PlayerTask activate, int loopPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(loopPhase == IllusionistRogueLinePolicy.PhaseLoop && activate.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD,
            "the machine activates the Yogg (phase " + loopPhase + ")");
        Check(game.Process(activate), "the activation resolves");
        (PlayerTask ability, int abilityPhase) = line.Judge(game, me, Runner.Legal(game));
        IPlayable picked = ability is ChooseTask pick && pick.Choices.Count != 0
            && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable offered) ? offered : null;
        Check(abilityPhase == IllusionistRogueLinePolicy.PhaseLoop && picked?.Card.Id == Madness,
            "madness is clicked first (got " + picked?.Card.Id + ", phase " + abilityPhase + ")");
        Check(Runner.Act(game, ability), "the ability pick resolves");
        (PlayerTask target, int targetPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(targetPhase == IllusionistRogueLinePolicy.PhaseLoop && target is ChooseTask madName
            && madName.Choices.Contains(foe.Hero.Id),
            "madness points at the enemy hero on an empty enemy board (got " + (target is ChooseTask madNamed
                && madNamed.Choices.Count != 0 && game.IdEntityDic.TryGetValue(madNamed.Choices[0], out IPlayable madVictim)
                ? madVictim.Card.Id : "-") + ")");
        int faceBefore = foe.Hero.Damage;
        Check(Runner.Act(game, target), "the madness resolves");
        Check(foe.Hero.Damage - faceBefore == IllusionistRogueLinePolicy.MadnessDamage, "madness dealt its 10 to the enemy hero");
        line.Watch(game, me, activate, stats);
        Check(stats[1] == game.Turn && stats[2] == 1, "the watch counted the first activation");

        // ⑤ 把剩下没用完的技能逐回合烧完（激活占攻击次数，一体一回合只能点一次），烧完才轮得到死亡之影。
        for (int guard = 0; guard < 16
            && System.Numerics.BitOperations.PopCount((uint)OldGodRules.UsedAbilities(god)) < 4; guard++)
        {
            if (game.CurrentPlayer != me)
                Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the fixture passes the opponent's turn");
            else
            {
                List<PlayerTask> legal = Runner.Legal(game);
                PlayerTask next = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD
                    && task.Source?.Card.Id == Yogg);
                if (next == null)
                    Check(game.Process(EndTurnTask.Any(me)), "the fixture passes the rogue's turn between activations");
                else
                {
                    Check(game.Process(next), "an ability activation resolves");
                    line.Watch(game, me, next, stats);
                    List<PlayerTask> answers = Runner.Legal(game);
                    while (answers.Count > 0 && answers.All(option => option is ChooseTask))
                    {
                        PlayerTask answer = answers.OfType<ChooseTask>()
                            .FirstOrDefault(pick => pick.Choices.Contains(foe.Hero.Id)) ?? answers[0];
                        Check(Runner.Act(game, answer), "the ability's follow-up choice resolves");
                        answers = Runner.Legal(game);
                    }
                }
            }
        }
        Check(System.Numerics.BitOperations.PopCount((uint)OldGodRules.UsedAbilities(god)) == 4, "all four abilities are spent");

        // ⑥ 死亡之影对 7/5 尤格洗暗影（抽到时施放，召唤不带战吼的复制；⑤ 点过的头脑双发还在，一放洗六张）。
        foe.Hero.Damage = 0;
        LeagueCardsProof.SetHand(game, me, Death);
        MechanicProof.Mana(me, 10);
        (PlayerTask shadow, int shadowPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(shadowPhase == IllusionistRogueLinePolicy.PhaseCarry && shadow.Source?.Card.Id == Death && shadow.Target == god,
            "with the abilities spent the carry phase shadows the board Yogg (got " + shadow.Source?.Card.Id + " on "
            + shadow.Target?.Card?.Id + ", phase " + shadowPhase + ")");
        Check(game.Process(shadow), "the Shadow of Death resolves");
        // ⑤ 烧技能时点了头脑：BE_009t1 的双发（BE_009t1e）挂在控制者上没被吃掉，死亡之影是下一个法术——
        // 引擎施放两次，洗 6 张暗影（每张都带着 7/5 尤格的实体号，抽到时逐张召唤）。
        Check(me.DeckZone.Count(card => card.Card.Id == ShadowToken) == 6,
            "the doubled Death shuffles six Shadows (got " + me.DeckZone.Count(card => card.Card.Id == ShadowToken) + ")");
        line.Watch(game, me, shadow, stats);
        Check(stats[6] == 1 && stats[2] == 4 - usedBefore,
            "the watch counted one Death and every line-made activation (the engine's autonomous AI took the rest)");
    }

    // 断言 3（对快攻防守，指导 §3 快攻一路）：掠夺者差一段时先垫伪造幸运币、再点杀；鬼魅攻击收 1 血；
    // 致聋术沉默攻最高的威胁；解件认 ≥2 攻的威胁、不吃 1 攻杂毛（下限同样管贪手里的解件）；
    // 快攻一路的抽滤每回合限额、下个回合清零。萨满牌表按快攻分类。
    private static void TheDefendBranchClearsTheFlood(DeckList rogue, DeckList aggro)
    {
        var game = Runner.NewGame(new GameSpec(rogue, aggro, 11, 1));
        Controller me = game.Player1, foe = game.Player2;
        AdvanceToTurn(game, 3);
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Aggro,
            "the Shaman list is classified as aggro");
        LeagueCardsProof.SetHand(game, me, FakeCoin, Plunderer, Ghostly);
        MechanicProof.Mana(me, 6);
        // 两只淡水怪里一只垫到 2 攻：解件的 ≥2 攻下限让 1 攻杂毛出局，可点杀的必须是真威胁（垫段清场的
        // 目标读不再吃杂毛），剩下的 1 攻那只归鬼魅收。
        Minion marked = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        marked.AttackDamage = 2;
        var line = new IllusionistRogueLinePolicy(new GreedyPolicy(21));

        (PlayerTask coin, int coinPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(coinPhase == IllusionistRogueLinePolicy.PhaseDefend && (coin.Source?.Card.Id == FakeCoin || coin.Source?.Card.Id == Coin),
            "the Plunderer is one segment short: the defend phase floats a coin first (got " + coin.Source?.Card.Id
            + ", phase " + coinPhase + ")");
        Check(game.Process(coin), "the coin resolves");
        (PlayerTask clear, int clearPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(clearPhase == IllusionistRogueLinePolicy.PhaseDefend && clear.Source?.Card.Id == Plunderer && clear.Target is Minion,
            "then the Plunderer's segment kills a wisp (got " + clear.Source?.Card.Id + ", phase " + clearPhase + ")");
        Check(game.Process(clear), "the Plunderer resolves");
        Check(foe.BoardZone.Count == 1, "one wisp died to the floated segment");
        (PlayerTask ghost, int ghostPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(ghostPhase == IllusionistRogueLinePolicy.PhaseDefend && ghost.Source?.Card.Id == Ghostly && ghost.Target is Minion,
            "the Ghostly Strike finishes the last wisp (got " + ghost.Source?.Card.Id + ", phase " + ghostPhase + ")");
        Check(game.Process(ghost), "the Ghostly Strike resolves");
        Check(foe.BoardZone.Count == 0, "the flood is cleared");

        Minion ogre = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        LeagueCardsProof.SetHand(game, me, Deafen);
        (PlayerTask silence, int silencePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(silencePhase == IllusionistRogueLinePolicy.PhaseDefend && silence.Source?.Card.Id == Deafen && silence.Target == ogre,
            "the Deafen silences the biggest attacker (got " + silence.Source?.Card.Id + " on " + silence.Target?.Card?.Id + ")");
        Check(game.Process(silence), "the widened silence resolves");

        // ② 解件的 ≥2 攻下限（解件打 1/1 杂毛的浪费形态）：杂毛在场、真威胁点不动时，掠夺者不出手——
        //   出口只剩裸下身板（Setup）或别的动作，贪手里的下限（Fallback）把点杂毛的那条也扣住。
        Minion chaff = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.SetHand(game, me, Plunderer);
        MechanicProof.Mana(me, 10);
        (PlayerTask hold, int holdPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(!(hold.Source?.Card.Id is Plunderer or Deafen && hold.Target == chaff),
            "the removal floor keeps the answer pieces off the one-attack chaff (got " + hold.Source?.Card.Id + " on "
            + hold.Target?.Card?.Id + ", phase " + holdPhase + ")");
        Check(game.Process(hold), "the held action resolves without touching the chaff");

        // ③ 抽滤的每回合限额（掉血期连做五笔抽滤空过一整回合的死法）：一回合只许两笔，第三笔被扣住
        //   （Dig 与贪手里的抽滤件一起扣）；下个自己的回合计数清零照常抽。
        LeagueCardsProof.SetHand(game, me, Swindle, Treasure, Fishing, Map);
        MechanicProof.Mana(me, 10);
        (PlayerTask dig1, int dig1Phase) = line.Judge(game, me, Runner.Legal(game));
        Check(dig1Phase == IllusionistRogueLinePolicy.PhaseDig && dig1.Source?.Card.Id == Swindle,
            "the first dig action of the turn goes through (got " + dig1.Source?.Card.Id + ", phase " + dig1Phase + ")");
        Check(game.Process(dig1), "the first dig resolves");
        (PlayerTask dig2, int dig2Phase) = line.Judge(game, me, Runner.Legal(game));
        Check(dig2Phase == IllusionistRogueLinePolicy.PhaseDig && dig2.Source?.Card.Id == Treasure,
            "the second dig action goes through too (got " + dig2.Source?.Card.Id + ", phase " + dig2Phase + ")");
        Check(game.Process(dig2), "the second dig resolves");
        (PlayerTask capped, int cappedPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(cappedPhase != IllusionistRogueLinePolicy.PhaseDig
            && capped.Source?.Card.Id is not (Swindle or Treasure or Fishing or Map),
            "the cap holds: no third dig action this turn (got " + capped.Source?.Card.Id + ", phase " + cappedPhase + ")");
        AdvanceToTurn(game, 4);
        LeagueCardsProof.SetHand(game, me, Swindle, Treasure);
        (PlayerTask fresh, int freshPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(freshPhase == IllusionistRogueLinePolicy.PhaseDig && fresh.Source?.Card.Id == Swindle,
            "the next own turn clears the count and digs again (got " + fresh.Source?.Card.Id + ", phase " + freshPhase + ")");
    }

    // 断言 4（贪心护栏，防归因三死法）：武器按 Setup 的换装闸走（弯刀先装、矿锄换装、第二把刀被扣住）、
    // 币不白垫；组合件、暗影步、伺机待发、殒命暗影、币全被扣住时手里只剩英雄技能和结束回合（禁完不空）；
    // 伤害法术从不指自己人。
    private static void TheFallbackGuardsHold(DeckList rogue, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(rogue, control, 13, 1));
        Controller me = game.Player1, foe = game.Player2;
        AdvanceToTurn(game, 4);
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Combo,
            "the Priest list is classified as combo");
        var line = new IllusionistRogueLinePolicy(new GreedyPolicy(31));

        // ① 武器：弯刀先装；武器在场时第二把刀与币被扣住（禁完不空）；矿锄上场换装（指导：T2 换矿锄）。
        LeagueCardsProof.SetHand(game, me, Cutlass, Cutlass, FakeCoin);
        MechanicProof.Mana(me, 10);
        (PlayerTask cutlass, int cutlassPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(cutlassPhase == IllusionistRogueLinePolicy.PhaseSetup && cutlass.Source?.Card.Id == Cutlass,
            "the Cutlass equips while no weapon is up (got " + cutlass.Source?.Card.Id + ", phase " + cutlassPhase + ")");
        Check(game.Process(cutlass), "the Cutlass resolves");
        (PlayerTask held, int heldPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(heldPhase == IllusionistRogueLinePolicy.PhaseOrdinary
            && held.PlayerTaskType != PlayerTaskType.PLAY_CARD && held.PlayerTaskType != PlayerTaskType.TRADE_CARD,
            "with the Cutlass up the fallback keeps the second weapon and the idle coin away (got " + held.Source?.Card.Id
            + ", " + held.PlayerTaskType + ")");
        Check(MechanicProof.Hand(me).Any(card => card == Cutlass) && MechanicProof.Hand(me).Any(card => card == FakeCoin),
            "the second Cutlass and the coin stayed in the hand");
        LeagueCardsProof.SetHand(game, me, Pick, FakeCoin);
        MechanicProof.Mana(me, 10);
        (PlayerTask pick, int pickPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(pickPhase == IllusionistRogueLinePolicy.PhaseSetup && pick.Source?.Card.Id == Pick,
            "the Pickaxe swaps in over the Cutlass (got " + pick.Source?.Card.Id + ", phase " + pickPhase + ")");
        Check(game.Process(pick), "the Pickaxe resolves");

        // ② 手里没有可变的冗余牌：眼线不下，其余组合件与 0 费废牌全被扣住。
        LeagueCardsProof.SetHand(game, me, Yogg, Illusionist, Demise, Prep, Shadowstep, FakeCoin);
        MechanicProof.Mana(me, 10);
        (PlayerTask robbed, int robbedPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(robbedPhase == IllusionistRogueLinePolicy.PhaseOrdinary
            && robbed.PlayerTaskType != PlayerTaskType.PLAY_CARD && robbed.PlayerTaskType != PlayerTaskType.TRADE_CARD,
            "with no transform fuel the fallback keeps the Yogg, the Illusionist, the Demise, the Prep, the Shadowstep"
            + " and the coin away (got " + robbed.Source?.Card.Id + ", " + robbed.PlayerTaskType + ")");
        Check(MechanicProof.Hand(me).Length == 6, "nothing was played out of the guarded hand");

        // ③ 自伤闸：自己的和对面各一只淡水怪，鬼魅攻击只许指对面。
        LeagueCardsProof.Summon(me, MechanicProof.Wisp);
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.SetHand(game, me, Ghostly);
        MechanicProof.Mana(me, 10);
        (PlayerTask hit, int hitPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(hit.Source?.Card.Id == Ghostly
            && (hit.Target == foe.Hero || hit.Target is Minion victim && victim.Controller != me)
            && (hitPhase == IllusionistRogueLinePolicy.PhaseDig || hitPhase == IllusionistRogueLinePolicy.PhaseOrdinary),
            "the Ghostly Strike never points at our own side (got " + hit.Target?.Card?.Id + ", phase " + hitPhase + ")");
        Check(game.Process(hit), "the strike resolves");
    }

    // 断言 5（计划层，修线轮）：影牧这类洪场牧的坐席按开局铺场翻到快攻路且盯住不回头；铺场阵按身板数读
    // （攻击和到不了线的杂毛阵也翻路、升压制）；垂死局的重心=场面压制，线接管攻击先清能杀的威胁再打脸；
    // 慢速一路的竞速重心让疯狂的指名点脸压血线；解件的出手纪律到慢速一路；发现的想要度按缺失 key 加权；
    // 抽滤停手线按对手路分级。
    private static void ThePlanLayerWeighsTheBranches()
    {
        var line = new IllusionistRogueLinePolicy(new GreedyPolicy(41));
        var game = NewFixture(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp);
        Controller me = game.Player1, foe = game.Player2;

        // ① 洪场识别：对面两只 6/7、我的脸已掉 4 血 → 快攻一路；威胁 12 ≥ 门槛 → 重心=场面压制。
        //   脸上的血和场上的威胁一起退掉之后单发识别回到慢速一路，但这一局盯住的（PlanLane）不回头——
        //   过了识别窗（T9）仍是快攻。
        Minion ogreA = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        Minion ogreB = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        me.Hero.Damage = 4;
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Aggro,
            "a flooding priest seat (two ogres, four face damage) is classified as aggro");
        Check(IllusionistRogueLinePolicy.EvaluatePlan(me, IllusionistRogueLinePolicy.OppKind.Aggro) == IllusionistRogueLinePolicy.PlanFocus.BoardControl
            && IllusionistRogueLinePolicy.EvaluatePlan(me, IllusionistRogueLinePolicy.OppKind.Combo) == IllusionistRogueLinePolicy.PlanFocus.Combo,
            "the dying aggro board plans board control and the slow lane plans the race");
        line.Judge(game, me, Runner.Legal(game));
        // 翻路触发之后「信号退掉」要连威胁一起退：脸回满、攻清零，单发识别才回到慢速一路（盯住的路线照样不回头）。
        me.Hero.Damage = 0;
        ogreA.AttackDamage = 0;
        ogreB.AttackDamage = 0;
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Combo
            && line.PlanLane(game, me) == IllusionistRogueLinePolicy.OppKind.Aggro,
            "the one-shot read returns to combo once the flood signs fade but the lane of this game sticks to aggro");
        AdvanceToTurn(game, 9);
        Check(line.PlanLane(game, me) == IllusionistRogueLinePolicy.OppKind.Aggro,
            "past the detection window the lane of this game still sticks to aggro");
        Check(IllusionistRogueLinePolicy.PlanFatigueHold(IllusionistRogueLinePolicy.OppKind.Combo) == 8
            && IllusionistRogueLinePolicy.PlanFatigueHold(IllusionistRogueLinePolicy.OppKind.Aggro)
                == IllusionistRogueLinePolicy.FatigueHold,
            "the dig stop line is graded by the lane: the slow lane keeps the deck deep, the aggro lane keeps the line's hold");

        // ② 场面压制的防守放宽：两只 3 攻的中怪进不了旧 4 攻的沉默线，重心=BoardControl 时致聋术照样点名。
        ogreA.AttackDamage = 3;
        ogreB.AttackDamage = 3;
        LeagueCardsProof.SetHand(game, me, Deafen);
        (PlayerTask silence, int silencePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(silencePhase == IllusionistRogueLinePolicy.PhaseDefend && silence.Source?.Card.Id == Deafen
            && silence.Target is Minion quiet && (quiet == ogreA || quiet == ogreB),
            "under board control the Deafen silences a three-attack flooder (got " + silence.Source?.Card.Id + " on "
            + silence.Target?.Card?.Id + ", phase " + silencePhase + ")");
        Check(game.Process(silence), "the widened silence resolves");

        // ③ 场面压制的攻击接管：能杀对面随从的攻击先杀（1 换 1 也值——每清一只，对面的脸伤时钟慢一拍），
        //   杀不动了才全部打脸。Race 重心不接管（同一局面把威胁降到门槛之下就交回贪心）。
        LeagueCardsProof.Summon(me, MechanicProof.Wisp);
        LeagueCardsProof.Summon(me, MechanicProof.Wisp);
        foreach (Minion mine in me.BoardZone) mine.IsExhausted = false;
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        (PlayerTask clear, int clearPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(clearPhase == IllusionistRogueLinePolicy.PhaseOrdinary && clear.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && clear.Target is Minion dying && dying.Controller != me,
            "board control takes the attacks over and clears a killable flooder first (got " + clear.Target?.Card?.Id
            + ", phase " + clearPhase + ")");
        Check(game.Process(clear), "the clear resolves");
        (PlayerTask race, int racePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(racePhase == IllusionistRogueLinePolicy.PhaseOrdinary
            && race.PlayerTaskType is PlayerTaskType.MINION_ATTACK or PlayerTaskType.HERO_ATTACK
            && race.Target == foe.Hero,
            "with nothing killable left the taken attacks go face (got " + race.Target?.Card?.Id + ", phase " + racePhase + ")");
        Check(game.Process(race), "the face hit resolves");

        // ④ 慢速一路的竞速（干净的固定局：对面一只 1/1、有效血压到 20 以下）→ 疯狂的指名点脸（旧分支点最大的随从）；
        //   同一干净局里空场快攻先验的重心=照表竞速。
        game = NewFixture(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp);
        me = game.Player1;
        foe = game.Player2;
        Check(IllusionistRogueLinePolicy.EvaluatePlan(me, IllusionistRogueLinePolicy.OppKind.Aggro) == IllusionistRogueLinePolicy.PlanFocus.Race,
            "an aggro seat with a light board plans the on-schedule race");
        foe.Hero.Damage = 12;
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        LeagueCardsProof.Summon(me, Yogg);
        (PlayerTask activate, int loopPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(loopPhase == IllusionistRogueLinePolicy.PhaseLoop && activate.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD,
            "the machine activates the summoned Yogg (phase " + loopPhase + ")");
        Check(game.Process(activate), "the activation resolves");
        (PlayerTask ability, _) = line.Judge(game, me, Runner.Legal(game));
        Check(ability is ChooseTask pickAbility && pickAbility.Choices.Count != 0
            && game.IdEntityDic.TryGetValue(pickAbility.Choices[0], out IPlayable offered) && offered.Card.Id == Madness,
            "madness is clicked first (got " + (ability is ChooseTask p && p.Choices.Count != 0
                && game.IdEntityDic.TryGetValue(p.Choices[0], out IPlayable o) ? o.Card.Id : "-") + ")");
        Check(Runner.Act(game, ability), "the ability pick resolves");
        (PlayerTask name, int namePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(namePhase == IllusionistRogueLinePolicy.PhaseLoop && name is ChooseTask faceName
            && faceName.Choices.Contains(foe.Hero.Id),
            "under the race focus Madness points at the enemy hero while the lone wisp is tolerable (got "
            + (name is ChooseTask named && named.Choices.Count != 0 && game.IdEntityDic.TryGetValue(named.Choices[0], out IPlayable victim)
                ? victim.Card.Id : "-") + ")");

        // ⑤ 缺失 key 加权：搬运线 key 缺一件上提、已到手压下（重复件是废牌），守场件提一半，别的牌不动。
        Check(IllusionistRogueLinePolicy.PlanKeyBonus(me, Shadowstep) == 12 && IllusionistRogueLinePolicy.PlanKeyBonus(me, Illusionist) == 12,
            "missing carry keys are lifted in the discovery ranking");
        LeagueCardsProof.SetHand(game, me, Shadowstep, Illusionist);
        Check(IllusionistRogueLinePolicy.PlanKeyBonus(me, Shadowstep) == -20 && IllusionistRogueLinePolicy.PlanKeyBonus(me, Illusionist) == -20
            && IllusionistRogueLinePolicy.PlanKeyBonus(me, Swindle) == 0 && IllusionistRogueLinePolicy.PlanKeyBonus(me, Plunderer) == 6,
            "keys already in hand sink and the defense keys get the half bonus");

        // ⑥ T8 的翻路窗（诊断局的影牧死法：两只 6 攻随从 T8 成阵、脸已掉血，识别窗却已关门，整局按慢速打）：
        //   翻路要脸伤前置——T8 脸伤加威胁一起过线才翻（纯威胁不翻：XL 巨人阵场攻过线但脸伤 0，翻过去
        //   就走错了路）、带脸伤的阵照翻、翻过就盯住；窗外 T9 同一阵不再翻（窗是边界，不是开关）。
        game = NewFixture(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp);
        me = game.Player1;
        foe = game.Player2;
        AdvanceToTurn(game, 8);
        Check((game.Turn + 1) / 2 == 8, "the fixture stands on the rogue's own turn 8");
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Combo,
            "two six-attack flooders stay combo on the threat alone (the face precondition holds)");
        me.Hero.Damage = 4;
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Aggro,
            "the turn-8 flooding priest seat (two flooders, face damage) is inside the window and flips to aggro");
        line.Judge(game, me, Runner.Legal(game));
        me.Hero.Damage = 0;
        Check(line.PlanLane(game, me) == IllusionistRogueLinePolicy.OppKind.Aggro,
            "a seat flipped at turn 8 stays aggro for the rest of the game");
        // XL 巨人形态：3 只 ≥5 攻大件、脸伤 0——场攻过威胁线，但脸伤和只数都进不了两路判据，窗内不翻。
        game = NewFixture(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp);
        me = game.Player1;
        foe = game.Player2;
        AdvanceToTurn(game, 8);
        for (int giant = 0; giant < 3; giant++)
            LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Combo,
            "the XL giant formation (three big bodies, no face damage) stays combo inside the window");
        game = NewFixture(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp);
        me = game.Player1;
        foe = game.Player2;
        AdvanceToTurn(game, 9);
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        me.Hero.Damage = 4;
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Combo,
            "past the window the same flood reads as combo again (the window is a bound, not a switch)");

        // ⑦ 铺场阵的只数项（Lynessa 类成长铺场的死法：杂毛攻击和永远过不了威胁线，压制整局升不起来，
        //   线全程 Race 零交换）：窗内四只身板（攻击和压到线下的杂毛阵）靠只数翻路、升场面压制；
        //   同样的阵过了识别窗不再翻（窗是边界）。解件的出手纪律两路通用：翻路前的慢速坐席也出手换掉威胁源。
        game = NewFixture(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp);
        me = game.Player1;
        foe = game.Player2;
        AdvanceToTurn(game, 5);
        for (int body = 0; body < 3; body++)
            LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        Minion drained = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        drained.AttackDamage = 0;
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Aggro,
            "four low-attack bodies flip the growing-flood seat on the count alone (attack sum stays under the line)");
        Check(IllusionistRogueLinePolicy.EvaluatePlan(me, IllusionistRogueLinePolicy.OppKind.Aggro)
            == IllusionistRogueLinePolicy.PlanFocus.BoardControl,
            "the swarm count lifts the growing flood into board control before the burst lands");
        game = NewFixture(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp);
        me = game.Player1;
        foe = game.Player2;
        AdvanceToTurn(game, 9);
        for (int body = 0; body < 3; body++)
            LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        drained = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        drained.AttackDamage = 0;
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Combo,
            "past the window the body count alone does not flip the seat (the window is the bound)");
        Minion threat = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        LeagueCardsProof.SetHand(game, me, Deafen);
        (PlayerTask answer, int answerPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(IllusionistRogueLinePolicy.OpponentKind(me) == IllusionistRogueLinePolicy.OppKind.Combo
            && answerPhase == IllusionistRogueLinePolicy.PhaseDefend && answer.Source?.Card.Id == Deafen
            && answer.Target == threat,
            "the removal discipline reaches the combo lane: the seat answers the threat instead of holding the"
            + " piece until it dies (got " + answer.Source?.Card.Id + " on " + answer.Target?.Card?.Id
            + ", phase " + answerPhase + ")");
    }

    // 断言 6（断供降级，全下）：有效血压到 AllInHealth 以下、连续三个自己回合手里加场上的脸伤都够不到对面的
    // 有效血（只磨血不涨进度）→ 断供僵死，转全下：可打的牌逐张倒出去，计满之前与恢复之后都走正常线；
    // 打了也白打的件（伺机待发/殒命暗影/暗影步/死亡之影/眼线）在全下里也照旧扣住。
    private static void TheStalledSeatDumpsEverything()
    {
        var line = new IllusionistRogueLinePolicy(new GreedyPolicy(51));
        var game = NewFixture(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp);
        Controller me = game.Player1, foe = game.Player2;
        AdvanceToTurn(game, 4);
        me.Hero.Damage = 22;
        // 三个自己回合都压在 8 点有效血、没有斩杀线：前两回合断供计数还在爬，线照常抽。
        for (int turn = 4; turn <= 5; turn++)
        {
            LeagueCardsProof.SetHand(game, me, Swindle);
            MechanicProof.Mana(me, 10);
            (PlayerTask normal, int normalPhase) = line.Judge(game, me, Runner.Legal(game));
            Check(normalPhase == IllusionistRogueLinePolicy.PhaseDig && normal.Source?.Card.Id == Swindle,
                "the seat keeps its normal line while the stall counter is still building (turn " + turn
                + ", got " + normal.Source?.Card.Id + ", phase " + normalPhase + ")");
            Check(game.Process(normal), "the still-counting turn resolves");
            Check(game.Process(EndTurnTask.Any(me)), "the fixture ends its turn");
            while (game.CurrentPlayer != me)
                Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the fixture passes the opponent's turn");
        }
        // 计数到线：全下开闸——先倒可打的牌（鬼魅/联络人/抽滤件都算资源），脸伤远不够斩也照倒。
        LeagueCardsProof.SetHand(game, me, Contact, Ghostly, Swindle);
        MechanicProof.Mana(me, 10);
        (PlayerTask dump, int dumpPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(dumpPhase == IllusionistRogueLinePolicy.PhaseFinish && dump.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && dump.Source?.Card.Id is Contact or Ghostly or Swindle,
            "after the stranded turns the seat dumps a card at the all-in phase (got " + dump.Source?.Card.Id
            + ", phase " + dumpPhase + ")");
        Check(game.Process(dump), "the dump resolves");
        (PlayerTask dump2, int dump2Phase) = line.Judge(game, me, Runner.Legal(game));
        Check(dump2Phase == IllusionistRogueLinePolicy.PhaseFinish && dump2.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && dump2.Source?.Card.Id is Contact or Ghostly or Swindle,
            "the all-in turn keeps dumping (got " + dump2.Source?.Card.Id + ", phase " + dump2Phase + ")");
        // 打了也白打的件照旧扣住：手里只剩这四张时全下也倒不出去——剩下的是英雄技能和结束回合。
        LeagueCardsProof.SetHand(game, me, Prep, Demise, Shadowstep, Death);
        (PlayerTask held, int heldPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(heldPhase == IllusionistRogueLinePolicy.PhaseOrdinary && held.PlayerTaskType != PlayerTaskType.PLAY_CARD
            && MechanicProof.Hand(me).Length == 4,
            "the all-in still holds the Prep, the Demise, the Shadowstep and the Death back (got "
            + held.Source?.Card.Id + ", " + held.PlayerTaskType + ")");
        // 计数复位：满血恢复后的第一个自己回合回到正常线。
        me.Hero.Damage = 0;
        Check(game.Process(EndTurnTask.Any(me)), "the fixture passes the all-in turn");
        while (game.CurrentPlayer != me)
            Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the fixture passes the opponent's turn");
        LeagueCardsProof.SetHand(game, me, Swindle);
        (PlayerTask resumed, int resumedPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(resumedPhase == IllusionistRogueLinePolicy.PhaseDig && resumed.Source?.Card.Id == Swindle,
            "the counter resets on the first healthy turn: back to the normal line (got " + resumed.Source?.Card.Id
            + ", phase " + resumedPhase + ")");
    }

    // 断言 7（真实联赛对局冒烟）：对快攻、控制、镜像各两个种子、两个座位，「线名的动作必须合法」在每个决定上；
    // 阶段计数与每局统计照录音策略那样记并查范围。
    private static (int[] Phases, int Games, int Unfinished, int Yoggs, int Pulls) RealGames(DeckList rogue, DeckList aggro, DeckList control)
    {
        var phases = new int[10];
        int games = 0, unfinished = 0, yoggs = 0, pulls = 0;
        foreach (DeckList other in new[] { aggro, control, rogue })
            for (int seed = 1; seed <= 2; seed++)
                for (int seat = 1; seat <= 2; seat++)
                {
                    var watching = new Watching(new IllusionistRogueLinePolicy(new GreedyPolicy(seed * 5 + seat)), phases);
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
                    Check(stats[0] == 0 || stats[0] <= result.Turns, "the Yogg's turn is a real turn (" + stats[0] + ")");
                    Check(stats[1] == 0 || stats[1] <= result.Turns, "the first activation turn is a real turn (" + stats[1] + ")");
                    Check(stats[3] == 0 || stats[3] <= result.Turns, "the 1/1 Yogg's turn is a real turn (" + stats[3] + ")");
                    Check(stats[5] == 0 || stats[5] <= result.Turns, "the pull's turn is a real turn (" + stats[5] + ")");
                    Check(stats[2] >= 0 && stats[4] >= 0 && stats[6] >= 0,
                        "the counts are never negative (activations " + stats[2] + ", bounces " + stats[4]
                        + ", deaths " + stats[6] + ")");
                    Check(stats[7] is 0 or 1, "the extra-turn flag is 0/1 (" + stats[7] + ")");
                    if (stats[0] > 0) yoggs++;
                    if (stats[3] > 0) pulls++;
                }
        Check(phases[IllusionistRogueLinePolicy.PhaseMulligan] >= 6, $"{phases[IllusionistRogueLinePolicy.PhaseMulligan]} mulligan decisions");
        Check(phases[IllusionistRogueLinePolicy.PhaseDig] >= 1 && phases[IllusionistRogueLinePolicy.PhaseSetup] >= 1,
            $"the line reaches the dig and the setup: dig {phases[IllusionistRogueLinePolicy.PhaseDig]},"
            + $" setup {phases[IllusionistRogueLinePolicy.PhaseSetup]}");
        Check(phases[IllusionistRogueLinePolicy.PhaseDefend] + phases[IllusionistRogueLinePolicy.PhaseCarry]
            + phases[IllusionistRogueLinePolicy.PhaseLoop] >= 1,
            $"an opponent or win-engine branch is reached in the real games: defend {phases[IllusionistRogueLinePolicy.PhaseDefend]},"
            + $" carry {phases[IllusionistRogueLinePolicy.PhaseCarry]}, loop {phases[IllusionistRogueLinePolicy.PhaseLoop]}");
        return (phases, games, unfinished, yoggs, pulls);
    }

    // 线策略加上记账：每个决定它挑的动作必须在合法清单里，按阶段计数，每局的统计照录音策略那样记。
    private sealed class Watching : IPolicy
    {
        private readonly IllusionistRogueLinePolicy _line;
        private readonly int[] _phases;
        public int[] Stats { get; } = new int[SampleWriter.Stats];
        public Watching(IllusionistRogueLinePolicy line, int[] phases) { _line = line; _phases = phases; }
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
