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

// XL 高地血死骑的线策略（sim/league/BloodDkLinePolicy.cs）：换牌照指导第 3 节三路逐张钉；武器轴走引擎真实路径——
// 感知宝珠（SCH_259）是回合开始的二选一（保留顶牌照常抽 / 新的命运 SCH_259t 沉底换抽、掉 1 耐久），杖（TLC_EVENT_402）
// 一装顶掉宝珠、线只在费用回合 5+ 换装，杖的亡语 DestroyTask(ALLMINIONS) 双方全灭——对面 ≥4 且自己 ≤1 时故意把
// 耐久打完；残骸走 CorpseRules：吸血鬼之血（RLK_051）第二段、鲜血邪魔（BE_283）的 AoE、符文熔铸（LEG_RLK_715）
// 的减费都是引擎自动「试着花」——余额不足时动作照常合法、只掉增益。模拟器按开局职业记账，
// 另用 EnableCorpses 验证双方都记账的对局；萨鲁法尔（LEG_RLK_082）亡语回手后用生命支付（AuraEffects.CardCostHealth），
// 血线 ≤12 停买；孤胆游侠雷诺（WW_0700）的移出对局不触发亡语、不算死亡（坟场不加）；构造区（NX2_036）的激活只吃
// 线认的一次性 token 清单。注册行 Policies.Create/SeatPolicies.SourceOf 照钉。
// 引擎口径与 guide 的出入以引擎为准（花残骸是自动试、宝珠滤顶是发现式二选一、血支付在 AuraEffects 上读）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BloodDkLineProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string XlBloodDk = "648eb9c45aac";   // XL HL Blood DK 局数最多的版本牌表（330 局，40 卡全不重复）
    private const string Orb = "SCH_259", NewFate = "SCH_259t", Staff = "TLC_EVENT_402";
    private const string Runeforging = "LEG_RLK_715", VampiricBlood = "RLK_051", Stitched = "BE_285";
    private const string Breath = "EDR_814", Mining = "DEEP_017", Despair = "TOY_826", Saurfang = "LEG_RLK_082";
    private const string Magma = "VAC_323", Devour = "CORE_CATA_007", Bloodfiend = "BE_283", Construct = "NX2_036";
    private const string Kerrigan = "SC_004", RenoLoneRanger = "WW_0700", Reno = "LOE_011", Marin = "VAC_702";
    private const string OldGods = "BE_EVENT_100", Curator = "KAR_061", Button = "VAC_437", FaeTrickster = "EDR_571";
    private const string DirtyRat = "CFM_790", Patchwerk = "LEG_RLK_071", Brann = "LOE_077", Frostwalk = "JAM_006";
    private const string Razorscale = "TTN_924", Etc = "ETC_080", Doctor = "JAIL_442", Spider = "WW_300";
    private const string Goremaw = "BE_287", Sitadel = "REV_238", Ysera = "EDR_000";
    private const string Coin = "GAME_005", Recruit = "CS2_101t", BroodQueen = "SC_003", Wisp = "CS2_231", Ogre = "CS2_200";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    // 带出处的结束回合：MechanicProof.EndTurn 的固定文案分不出是哪一处，fixtures 里一律走这里；
    // 拒收时把引擎的挂起状态带上（挂起效果 / 当前决策者）。
    private static void PassTurn(Controller player, string where)
    {
        bool accepted = player.Game.Process(EndTurnTask.Any(player));
        Check(accepted, where + ": end turn is accepted (current " + player.Game.CurrentPlayer.Id
            + ", suspended " + player.Game.Resolution.HasSuspendedEffect + ")");
    }

    // 把一局推到血 DK 玩家（一号玩家）的第 turn 个回合：两边都只出结束回合，挂着的选择随手答一个（答发现类的
    // 第一个选项）。手牌要先摆好。
    private static void AdvanceToMyTurn(Game game, int turn)
    {
        for (int i = 0; i < 4; i++)
        {
            if (game.Player1.Choice?.ChoiceType != ChoiceType.MULLIGAN && game.Player2.Choice?.ChoiceType != ChoiceType.MULLIGAN) break;
            List<PlayerTask> options = Runner.Legal(game);
            Runner.Act(game, options.OfType<ChooseTask>().OrderByDescending(task => task.Choices.Count).First());
        }
        for (int guard = 0; guard < 60 && (game.Turn + 1) / 2 < turn; guard++)
        {
            List<PlayerTask> legal = Runner.Legal(game);
            Check(legal.Count > 0, $"the fixture ran out of legal actions on turn {game.Turn}"
                + $" (complete: {game.State == State.COMPLETE}, player {game.CurrentPlayer.Id} health {(game.CurrentPlayer.Hero?.Health ?? -1)},"
                + $" opponent health {(game.CurrentPlayer.Opponent.Hero?.Health ?? -1)})");
            PlayerTask pass = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN) ?? legal[0];
            Check(Runner.Act(game, pass), "the fixture turn passes cleanly");
        }
        Check(game.CurrentPlayer == game.Player1, "the fixture stopped on the blood DK player's turn");
    }

    // 答掉挂着的选择（advance 路上的宝珠二选一这类）：线的 Judge 挑、Runner.Act 答待答。
    private static void AnswerPending(Game game, Controller me, BloodDkLinePolicy line)
    {
        for (int guard = 0; guard < 4; guard++)
        {
            List<PlayerTask> legal = Runner.Legal(game);
            if (legal.Count == 0 || !legal.All(task => task is ChooseTask)) return;
            (PlayerTask answer, _) = line.Judge(game, me, legal);
            Check(Runner.Act(game, answer), "the pending pick resolves");
        }
    }

    // 牌库削到 count 张（僵局兜底的停手线场景；先 SetHand 再削——SetHand 把手牌塞回牌库）。
    private static void TrimDeck(Controller me, int count)
    {
        while (me.DeckZone.Count > count) me.DeckZone.Remove(me.DeckZone.TopCard);
    }

    // 牌库里的武器全拿走（符文熔铸抽的是随机武器，抽谁要钉死时先把库里的武器清空，再摆一张进去）。
    private static void StripWeapons(Controller me)
    {
        foreach (IPlayable weapon in me.DeckZone.Where(card => card.Card.Type == CardType.WEAPON).ToArray())
            me.DeckZone.Remove(weapon);
    }

    // 残骸账开着的对局（Runner 的对局不开 EnableCorpses，花残骸的断言在它上面钉）。英雄卡照 Runner 的路子传：
    // 乐队彩带的构筑校验按英雄职业走，缺了它 sideboard 直接被判非法。
    private static Game CorpseGame(DeckList dkDeck, DeckList other)
    {
        var game = new Game(new GameConfig {
            RandomSeed = 7, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true, EnableCorpses = true,
            Player1HeroCard = dkDeck.Hero, Player1HeroClass = dkDeck.Hero.Class,
            Player2HeroCard = other.Hero, Player2HeroClass = other.Hero.Class,
            Player1Deck = dkDeck.Cards.ToList(), Player2Deck = other.Cards.ToList(),
            Player1Sideboards = dkDeck.Sideboards, Player2Sideboards = other.Sideboards });
        game.StartGame();
        return game;
    }

    // 残骸账摆账：Available 读的是 CORPSES − CORPSES_SPENT_THIS_GAME，摆账时把已花计数一并归零，
    // 不然上一段花掉的残骸会把这一段的账吃掉。
    private static void SetCorpses(Controller me, int amount)
    {
        me[GameTag.CORPSES] = amount;
        me[GameTag.CORPSES_SPENT_THIS_GAME] = 0;
    }

    private static void Die(Minion minion)
    {
        minion.ToBeDestroyed = true;
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    private static DeckList Implemented(IReadOnlyList<DeckList> decks, string archetype) =>
        decks.FirstOrDefault(candidate => candidate.Archetype.Contains(archetype, StringComparison.OrdinalIgnoreCase)
            && candidate.Cards.All(card => card.Implemented));

    private static void CheckNativeCorpses(DeckList dk, DeckList warrior)
    {
        foreach (bool first in new[] { true, false })
        {
            var game = Runner.NewGame(first ? new GameSpec(dk, warrior, 7, 1) : new GameSpec(warrior, dk, 7, 1));
            var owner = first ? game.Player1 : game.Player2;
            CorpseRules.Gain(owner, 2);
            CorpseRules.Gain(owner.Opponent, 2);
            Check(CorpseRules.Available(owner) == 2 && CorpseRules.Available(owner.Opponent) == 0,
                "only the starting Death Knight gets a native ledger, in either seat");
            var clone = game.CloneExact();
            Check(CorpseRules.TrySpend(first ? clone.Player1 : clone.Player2, 2)
                && CorpseRules.Available(owner) == 2, "cloned searches spend independently");
        }
    }

    [GroupProof("blood-dk-line")]
    internal static void Run()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList dk = decks.First(deck => deck.Key == XlBloodDk);
        DeckList aggro = Implemented(decks, "Warrior");
        DeckList control = Implemented(decks, "Priest") ?? Implemented(decks, "Paladin") ?? Implemented(decks, "Warlock");
        DeckList combo = Implemented(decks, "Druid") ?? Implemented(decks, "Mage") ?? Implemented(decks, "Rogue");
        Check(dk.Sideboards.Count > 0, "the XL blood DK list carries its ETC band sideboard");
        Check(dk.Cards.All(card => card.Implemented), "all 40 cards of the XL highlander blood DK list are implemented");
        Check(aggro != null && control != null && combo != null, "the meta file has implemented Warrior/Priest/Druid lists to branch against");
        CheckNativeCorpses(dk, aggro);
        MulliganKeepsTheGuideTable(dk, aggro);
        TheWeaponLineRunsTheOrbAndTheStaff(dk, control);
        TheBloodLedgerPaysUnderCorpses(dk, control);
        TheClearDetonatesTheStaffAndClears(dk, control);
        TheHeroRelayAndTheDefendHold(dk, control);
        TheDisruptAndTheGuardrailsHold(dk, control, combo);
        (int[] phases, int games, int unfinished) = RealGames(dk, aggro, control, combo);
        Console.WriteLine($"PASS league XL highlander blood DK line policy: the mulligan follows the guide's three branch tables,"
            + $" the weapon line equips the Sphere of Sapience, buries the expensive top card through the A New Fate pick and swaps to the"
            + $" Staff of the Endbringer at mana turn five, the corpse ledger pays the second Vampiric Blood stage, the Bloodfiend waves and"
            + $" the Runeforging discount under EnableCorpses, the deliberate staff detonation wipes both boards, the Malted Magma and the"
            + $" Devour clear, the Despair Lines web rides a wisp death, Kerrigan lands her two brood queens before Lone Ranger Reno removes"
            + $" the enemy board without a single death, Reno heals from 12, and the fallback withholds the gated cards; in {games} real"
            + $" games against greedy ({unfinished} not finished): mulligan {phases[BloodDkLinePolicy.PhaseMulligan]},"
            + $" dig {phases[BloodDkLinePolicy.PhaseDig]}, defend {phases[BloodDkLinePolicy.PhaseDefend]},"
            + $" weapon {phases[BloodDkLinePolicy.PhaseWeapon]}, clear {phases[BloodDkLinePolicy.PhaseClear]},"
            + $" hero {phases[BloodDkLinePolicy.PhaseHero]}, finish {phases[BloodDkLinePolicy.PhaseFinish]},"
            + $" disrupt {phases[BloodDkLinePolicy.PhaseDisrupt]}, ordinary {phases[BloodDkLinePolicy.PhaseOrdinary]} decisions");
    }

    // 断言 1（换牌）：指导第 3 节三路留牌表逐张钉（快攻一路、组合技一路、控场一路），再打一局真实换牌对一遍。
    private static void MulliganKeepsTheGuideTable(DeckList dk, DeckList aggro)
    {
        foreach ((string cardId, bool aggroKeep, bool comboKeep, bool controlKeep) in new[] {
            (Coin, true, true, true),
            (Stitched, true, false, false), (Breath, true, false, false), (Mining, true, false, false),
            (Spider, true, false, false), (Doctor, true, false, false), (Magma, true, false, false),
            (VampiricBlood, true, false, false),
            (DirtyRat, false, true, false), (Patchwerk, false, true, false), (Frostwalk, false, true, false),
            (Razorscale, false, true, false), (Brann, false, true, false),
            (Orb, false, true, true), (Runeforging, false, false, true), (FaeTrickster, false, false, true),
            (Curator, false, false, true), (Button, false, false, true),
            (Kerrigan, false, false, false), (RenoLoneRanger, false, false, false), (Ysera, false, false, false),
            (Marin, false, false, false), (Goremaw, false, false, false), (Sitadel, false, false, false),
            (Staff, false, false, false),
        })
            Check(BloodDkLinePolicy.Keeps(cardId, CardClass.WARRIOR) == aggroKeep
                && BloodDkLinePolicy.Keeps(cardId, CardClass.DRUID) == comboKeep
                && BloodDkLinePolicy.Keeps(cardId, CardClass.PRIEST) == controlKeep,
                cardId + " is kept exactly when the guide's branch table keeps it");
        var line = new BloodDkLinePolicy(new GreedyPolicy(1));
        var greedy = new GreedyPolicy(3);
        var game = Runner.NewGame(new GameSpec(dk, aggro, 7, 1));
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
            Check(phase == BloodDkLinePolicy.PhaseMulligan && legal.Contains(task) && task is ChooseTask,
                "the mulligan decision is a legal keep list with the mulligan phase");
            var kept = (ChooseTask)task;
            foreach (int id in mulligan.Choice.Choices)
            {
                string card = game.IdEntityDic.TryGetValue(id, out IPlayable dealt) ? dealt.Card.Id : null;
                Check(kept.Choices.Contains(id) == BloodDkLinePolicy.Keeps(card, mulligan.Opponent.HeroClass),
                    card + " is kept exactly when the line keeps it in a real mulligan");
            }
            judged++;
            Runner.Act(game, task);
        }
        Check(judged == 1 && game.Step != Step.BEGIN_MULLIGAN, "the blood DK seat judged one mulligan and the game went on");
    }

    // 断言 2（武器轴）：宝珠无武器就装；回合开始的二选一——便宜的顶牌照常抽（耐久不掉），贵的顶牌选「新的命运」
    // 沉底（耐久掉 1、这回合抽到的是下一张、被沉的那张躺在牌库底）；费用回合 5+ 杖换装顶掉宝珠；符文熔铸从
    // 牌库抽武器（残骸不足的局减费段缺席照常合法——减费那条在残骸局钉）。
    private static void TheWeaponLineRunsTheOrbAndTheStaff(DeckList dk, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(dk, control, 9, 1));
        Controller me = game.Player1;
        AdvanceToMyTurn(game, 1);
        var line = new BloodDkLinePolicy(new GreedyPolicy(2));
        LeagueCardsProof.SetHand(game, me, Orb);
        MechanicProof.Mana(me, 1);
        (PlayerTask equip, int equipPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(equipPhase == BloodDkLinePolicy.PhaseWeapon && equip.Source?.Card.Id == Orb,
            "with no weapon the line equips the Sphere of Sapience first (got " + equip.Source?.Card.Id + ", phase " + equipPhase + ")");
        Check(Runner.Act(game, equip), "the orb equips");
        Check(me.Hero.Weapon?.Card.Id == Orb, "the Sphere of Sapience is the equipped weapon");
        me.DeckZone.Add(Entity.FromCard(me, Cards.FromId(Wisp)), -1);   // 下个回合开始的顶牌：便宜的 wisp

        // 费用回合 2：便宜的顶牌留着照常抽，耐久不掉，抽上来的就是它。
        PassTurn(me, "the orb fixture ends mana turn one");
        PassTurn(game.Player2, "the orb fixture ends the opponent's first turn");
        List<PlayerTask> cheapPick = Runner.Legal(game);
        Check(game.CurrentPlayer == me && cheapPick.Count != 0 && cheapPick.All(task => task is ChooseTask),
            "the orb opens its start-of-turn pick on the second mana turn");
        (PlayerTask keep, int keepPhase) = line.Judge(game, me, cheapPick);
        var keepPick = (ChooseTask)keep;
        string keepId = keepPick.Choices.Count > 0 && game.IdEntityDic.TryGetValue(keepPick.Choices[0], out IPlayable keepEntity)
            ? keepEntity.Card.Id : null;
        Check(keepPhase == BloodDkLinePolicy.PhaseWeapon && keepId == Wisp,
            "a cheap top card is kept (got " + keepId + ", phase " + keepPhase + ")");
        Check(Runner.Act(game, keep), "the keep pick resolves");
        Check(me.HandZone.Any(card => card.Card.Id == Wisp), "the cheap top card was drawn as usual");
        Check(me.Hero.Weapon.Damage == 0, $"keeping the top card costs no durability (damage {me.Hero.Weapon.Damage})");
        me.DeckZone.Add(Entity.FromCard(me, Cards.FromId(Ogre)), -1);   // 下个回合开始的顶牌：贵的 ogre

        // 费用回合 3：贵的顶牌走「新的命运」沉底——耐久掉 1，抽到的是下一张，ogre 躺在牌库底。
        PassTurn(me, "the orb fixture ends mana turn two");
        PassTurn(game.Player2, "the orb fixture ends the opponent's second turn");
        (PlayerTask bury, int buryPhase) = line.Judge(game, me, Runner.Legal(game));
        var buryPick = (ChooseTask)bury;
        string buryId = buryPick.Choices.Count > 0 && game.IdEntityDic.TryGetValue(buryPick.Choices[0], out IPlayable buryEntity)
            ? buryEntity.Card.Id : null;
        Check(buryPhase == BloodDkLinePolicy.PhaseWeapon && buryId == NewFate,
            "an expensive top card goes to the A New Fate pick (got " + buryId + ", phase " + buryPhase + ")");
        Check(Runner.Act(game, bury), "the bury pick resolves");
        Check(me.HandZone.All(card => card.Card.Id != Ogre), "the ogre was not drawn this turn");
        Check(me.DeckZone.Count > 0 && me.DeckZone[0].Card.Id == Ogre, "the buried ogre sits at the deck's bottom");
        Check(me.Hero.Weapon.Damage == 1, $"the A New Fate pick costs one durability (damage {me.Hero.Weapon.Damage})");

        // 费用回合 5：杖换装顶掉宝珠（宝珠已滤的顶牌质量已在库底）。
        AdvanceToMyTurn(game, 5);
        AnswerPending(game, me, line);
        LeagueCardsProof.SetHand(game, me, Staff);
        MechanicProof.Mana(me, 5);
        (PlayerTask swap, int swapPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(swapPhase == BloodDkLinePolicy.PhaseWeapon && swap.Source?.Card.Id == Staff,
            "at mana turn five the line swaps to the Staff of the Endbringer (got " + swap.Source?.Card.Id + ")");
        Check(Runner.Act(game, swap), "the staff equips");
        Check(me.Hero.Weapon?.Card.Id == Staff, "the Staff of the Endbringer is the equipped weapon");

        // 符文熔铸：牌库里的武器清干净再摆一把宝珠进去，抽谁钉死（残骸不足，减费段缺席照常抽）。
        LeagueCardsProof.SetHand(game, me, Runeforging);
        StripWeapons(me);
        me.DeckZone.Add(Entity.FromCard(me, Cards.FromId(Orb)), -1);
        MechanicProof.Mana(me, 1);
        (PlayerTask forge, int forgePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(forgePhase == BloodDkLinePolicy.PhaseWeapon && forge.Source?.Card.Id == Runeforging,
            "with a weapon in the deck the line plays the Runeforging to pull it (got " + forge.Source?.Card.Id + ")");
        Check(Runner.Act(game, forge), "the Runeforging resolves");
        Check(me.HandZone.Any(card => card.Card.Id == Orb), "the Runeforging pulled the orb into hand");
    }

    // 断言 3（残骸账，EnableCorpses）：吸血鬼之血第一段 +5、残骸够 3 第二段再 +5 抽 1（残骸账清零）；
    // 鲜血邪魔残骸 ≥2 时花到 2 份全场（除自身）各 1 点两波；符文熔铸花 1 残骸给抽到的武器减 1 费；
    // 萨鲁法尔亡语回手后带 CardCostHealth——血线 ≤12 线不再买回。
    private static void TheBloodLedgerPaysUnderCorpses(DeckList dk, DeckList control)
    {
        var game = CorpseGame(dk, control);
        Controller me = game.Player1;
        var line = new BloodDkLinePolicy(new GreedyPolicy(3));

        // 吸血鬼之血：英雄打到 25（BloodLine 触发），3 残骸 → +10 与抽 1。
        LeagueCardsProof.SetHand(game, me, VampiricBlood);
        MechanicProof.Mana(me, 2);
        SetCorpses(me, 3);
        int handBefore = me.HandZone.Count;
        MechanicProof.Damage(game, me.Hero, 40 - 25);
        Check(me.Hero.Health == 25, $"the hero sits at 25 health (health {me.Hero.Health})");
        (PlayerTask heal, int healPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(healPhase == BloodDkLinePolicy.PhaseDefend && heal.Source?.Card.Id == VampiricBlood,
            "at 25 health the Vampiric Blood is the top priority (got " + heal.Source?.Card.Id + ", phase " + healPhase + ")");
        Check(Runner.Act(game, heal), "the Vampiric Blood resolves");
        Check(me.Hero.Health == 35, $"both stages paid out (health {me.Hero.Health})");
        Check(CorpseRules.Available(me) == 0, $"the second stage spent the three corpses (available {CorpseRules.Available(me)})");
        Check(me.HandZone.Count == handBefore, $"the second stage drew its card (hand {me.HandZone.Count} was {handBefore})");

        // 鲜血邪魔：2 残骸 → 两波全场 1 点（除自身），对面的 wisp 和我方的新兵全灭，邪魔自己活着。
        LeagueCardsProof.SetHand(game, me, Bloodfiend);
        MechanicProof.Mana(me, 4);
        SetCorpses(me, 2);
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(game.Player2, Wisp);
        Minion recruit = LeagueCardsProof.Summon(me, Recruit);
        (PlayerTask wave, int wavePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(wavePhase == BloodDkLinePolicy.PhaseClear && wave.Source?.Card.Id == Bloodfiend,
            "with two corpses and a full enemy board the Bloodfiend converts them to AoE (got "
            + wave.Source?.Card.Id + ", phase " + wavePhase + ")");
        Check(Runner.Act(game, wave), "the Bloodfiend resolves");
        Check(game.Player2.BoardZone.Count == 0, "the three wisps died to the two AoE waves");
        Check(recruit.Zone != me.BoardZone, "my own recruit died to the waves as well");
        Check(me.BoardZone.Any(minion => minion.Card.Id == Bloodfiend), "the Bloodfiend itself survives (the waves spare the source)");
        Check(CorpseRules.Available(me) == 1, $"the waves spent both corpses and my recruit's death restocked one (available {CorpseRules.Available(me)})");

        // 符文熔铸：1 残骸 → 抽到的武器减 1 费（宝珠 1 费 → 0 费）。
        LeagueCardsProof.SetHand(game, me, Runeforging);
        StripWeapons(me);
        me.DeckZone.Add(Entity.FromCard(me, Cards.FromId(Orb)), -1);
        MechanicProof.Mana(me, 1);
        SetCorpses(me, 1);
        (PlayerTask forge, int forgePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(forgePhase == BloodDkLinePolicy.PhaseWeapon && forge.Source?.Card.Id == Runeforging,
            "the corpse ledger pays the Runeforging discount branch too (got " + forge.Source?.Card.Id + ")");
        Check(Runner.Act(game, forge), "the Runeforging resolves");
        IPlayable discounted = me.HandZone.FirstOrDefault(card => card.Card.Id == Orb);
        Check(discounted != null && discounted.Cost == 0,
            $"the drawn orb carries the one-corpse discount (cost {discounted?.Cost ?? -1})");
        Check(CorpseRules.Available(me) == 0, $"the discount spent the corpse (available {CorpseRules.Available(me)})");

        // 萨鲁法尔的血买护栏：亡语回手带 CardCostHealth，血线 10 ≤ 12 → 线不买回（回手实体直接留在手里）。
        Minion summonedBody = LeagueCardsProof.Summon(me, Saurfang);
        Die(summonedBody);
        IPlayable returned = me.HandZone.FirstOrDefault(card => card.Card.Id == Saurfang);
        Check(returned != null && returned.AuraEffects?.CardCostHealth == true,
            "the returned Saurfang pays with health (CardCostHealth set)");
        foreach (IPlayable stray in me.HandZone.Where(card => card.Card.Id == Orb).ToArray())
            me.HandZone.Remove(stray);   // 手里的宝珠拿走：不装它，后面的拒绝断言才真钉在萨鲁法尔上
        MechanicProof.Damage(game, me.Hero, 40 - 10);
        MechanicProof.Mana(me, 5);
        (PlayerTask refuse, _) = line.Judge(game, me, Runner.Legal(game));
        Check(refuse.Source?.Card.Id != Saurfang,
            "at 10 health the line refuses the health-priced Saurfang (got " + refuse.Source?.Card.Id + ")");
    }

    // 断言 4（清场与杖的择时全灭）：杖挂着、对面 ≥4 且自己 ≤1 → 英雄攻击把耐久打完，亡语双方全灭；
    // 麦芽岩浆对面 ≥4 全脸扫+下一杯进牌库；吞噬 ≥2 随机两个各 3 点；绝望线缕挂 1 血网（死一只全吃 1）；
    // 构造区献祭一次性 token 换突袭亡灵。
    private static void TheClearDetonatesTheStaffAndClears(DeckList dk, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(dk, control, 11, 1));
        Controller me = game.Player1;
        AdvanceToMyTurn(game, 5);
        var line = new BloodDkLinePolicy(new GreedyPolicy(4));
        LeagueCardsProof.SetHand(game, me, Staff);
        MechanicProof.Mana(me, 3);
        (PlayerTask equip, int equipPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(equipPhase == BloodDkLinePolicy.PhaseWeapon && equip.Source?.Card.Id == Staff,
            "the staff swap runs at mana turn five (got " + equip.Source?.Card.Id + ", phase " + equipPhase + ")");
        Check(Runner.Act(game, equip), "the staff equips");
        for (int i = 0; i < 5; i++) LeagueCardsProof.Summon(game.Player2, Wisp);
        // 耐久 6，英雄一回合只砍一刀 → 每回合一刀打脸，六刀打完亡语把两边场面全灭（自己这边故意空场）。
        int strikes = 0;
        for (int cycle = 0; cycle < 12 && me.Hero.Weapon != null; cycle++)
        {
            LeagueCardsProof.SetHand(game, me);   // 手牌清空：抽上来的清场件别抢在亡语前把 wisp 收走
            MechanicProof.Mana(me, 2);
            (PlayerTask strike, int strikePhase) = line.Judge(game, me, Runner.Legal(game));
            Check(strikePhase == BloodDkLinePolicy.PhaseClear && strike.PlayerTaskType == PlayerTaskType.HERO_ATTACK
                && strike.Target == game.Player2.Hero,
                $"strike {strikes + 1} of the deliberate detonation is a face hero attack in the clear phase (got "
                + strike.PlayerTaskType + ", phase " + strikePhase + ")");
            Check(Runner.Act(game, strike), "the detonation strike resolves");
            strikes++;
            for (int action = 0; action < 8; action++)
            {
                List<PlayerTask> tail = Runner.Legal(game);
                if (tail.Count == 0) break;
                (PlayerTask rest, _) = line.Judge(game, me, tail);
                if (!tail.Contains(rest) || rest.PlayerTaskType == PlayerTaskType.END_TURN) break;
                Check(Runner.Act(game, rest), "the turn tail resolves");
            }
            PassTurn(me, "the detonation cycle ends its turn");
            PassTurn(game.Player2, "the detonation cycle ends the opponent's turn");
        }
        Check(strikes >= 6, $"the staff broke after one strike per turn (strikes {strikes})");
        Check(me.Hero.Weapon == null, "the staff ran out of durability");
        Check(game.Player2.BoardZone.Count == 0, "the enemy board died to the staff's deathrattle");

        // 麦芽岩浆：对面 4 个 wisp 的全脸扫，下一杯进手牌。
        LeagueCardsProof.SetHand(game, me, Magma);
        MechanicProof.Mana(me, 2);
        for (int i = 0; i < 4; i++) LeagueCardsProof.Summon(game.Player2, Wisp);
        (PlayerTask magma, int magmaPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(magmaPhase == BloodDkLinePolicy.PhaseClear && magma.Source?.Card.Id == Magma,
            "with four enemies the Malted Magma sweeps them all (got " + magma.Source?.Card.Id + ", phase " + magmaPhase + ")");
        Check(Runner.Act(game, magma), "the Magma resolves");
        Check(game.Player2.BoardZone.Count == 0, "the wisps died to the first cup");
        Check(me.HandZone.Any(card => card.Card.Id == "VAC_323t"), "the next cup went into the hand");

        // 吞噬：对面 ≥2 的随机两个各 3 点（wisp 一击死）。
        LeagueCardsProof.SetHand(game, me, Devour);
        MechanicProof.Mana(me, 4);
        LeagueCardsProof.Summon(game.Player2, Wisp);
        LeagueCardsProof.Summon(game.Player2, Wisp);
        (PlayerTask devour, int devourPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(devourPhase == BloodDkLinePolicy.PhaseClear && devour.Source?.Card.Id == Devour,
            "with two enemies the Devour picks both off (got " + devour.Source?.Card.Id + ", phase " + devourPhase + ")");
        Check(Runner.Act(game, devour), "the Devour resolves");
        Check(game.Player2.BoardZone.Count == 0, "the two wisps died to the Devour");

        // 绝望线缕：对面 4 个 wisp + 自己 1 个 wisp 时挂网——自己的 wisp 一死，全场的 1 点把对面的全收走。
        LeagueCardsProof.SetHand(game, me, Despair);
        MechanicProof.Mana(me, 2);
        for (int i = 0; i < 4; i++) LeagueCardsProof.Summon(game.Player2, Wisp);
        Minion mine = LeagueCardsProof.Summon(me, Wisp);
        (PlayerTask web, int webPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(webPhase == BloodDkLinePolicy.PhaseClear && web.Source?.Card.Id == Despair,
            "against a full board the Despair Lines hangs the one-damage web (got " + web.Source?.Card.Id + ")");
        Check(Runner.Act(game, web), "the Despair Lines resolves");
        Die(mine);
        Check(game.Player2.BoardZone.Count == 0, "the web carried my wisp's deathrattle through the enemy board");

        // 构造区：拍地标 → 激活献祭一次性的新兵（线认的 token 清单）→ 突袭亡灵落位。
        LeagueCardsProof.SetHand(game, me, Construct);
        MechanicProof.Mana(me, 3);
        LeagueCardsProof.Summon(me, Recruit);
        (PlayerTask play, int playPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(playPhase == BloodDkLinePolicy.PhaseDig && play.Source?.Card.Id == Construct,
            "the Construct Quarter is played in the dig phase (got " + play.Source?.Card.Id + ", phase " + playPhase + ")");
        Check(Runner.Act(game, play), "the Construct Quarter lands");
        (PlayerTask use, int usePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(usePhase == BloodDkLinePolicy.PhaseDig && use.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION
            && use.Source?.Card.Id == Construct && (use.Target as Minion)?.Card.Id == Recruit,
            "the activation sacrifices the disposable recruit (got " + use.PlayerTaskType + " on " + use.Target?.Card?.Id + ")");
        Check(Runner.Act(game, use), "the activation resolves");
        Check(me.BoardZone.Any(minion => minion.Card.Id == "NX2_036t"), "the sacrificed recruit returns as the rushing undead");
    }

    // 断言 5（英雄牌接力与防守）：凯瑞甘 7 费双虫后+全场 3 点；孤胆游侠雷诺把对面全场移出对局
    // （坟场不加——不算死亡）、自己的虫后不陪葬；雷诺 12 血回满；吸血鬼之血没残骸只 +5。
    private static void TheHeroRelayAndTheDefendHold(DeckList dk, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(dk, control, 13, 1));
        Controller me = game.Player1;
        AdvanceToMyTurn(game, 7);
        var line = new BloodDkLinePolicy(new GreedyPolicy(5));
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(game.Player2, Wisp);
        LeagueCardsProof.SetHand(game, me, Kerrigan);
        MechanicProof.Mana(me, 7);
        (PlayerTask hero, int heroPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(heroPhase == BloodDkLinePolicy.PhaseHero && hero.Source?.Card.Id == Kerrigan,
            "at mana turn seven the line lands Kerrigan (got " + hero.Source?.Card.Id + ", phase " + heroPhase + ")");
        Check(Runner.Act(game, hero), "Kerrigan resolves");
        Check(me.BoardZone.Count(minion => minion.Card.Id == BroodQueen) == 2, "the two brood queens are on the board");
        Check(game.Player2.BoardZone.Count == 0, "the three wisps died to the battlecry's three damage");

        // 孤胆游侠雷诺：对面满场 → 全移出对局（坟场不加），刚召唤的虫后不陪葬。
        for (int i = 0; i < 5; i++) LeagueCardsProof.Summon(game.Player2, Wisp);
        LeagueCardsProof.SetHand(game, me, RenoLoneRanger);
        MechanicProof.Mana(me, 8);
        int graveyard = game.Player2.GraveyardZone.Count;
        (PlayerTask remove, int removePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(removePhase == BloodDkLinePolicy.PhaseHero && remove.Source?.Card.Id == RenoLoneRanger,
            "against a full board the Lone Ranger Reno comes down (got " + remove.Source?.Card.Id + ")");
        Check(Runner.Act(game, remove), "the Lone Ranger resolves");
        Check(game.Player2.BoardZone.Count == 0, "the enemy board is gone");
        Check(game.Player2.GraveyardZone.Count == graveyard,
            "the removal left no deaths behind (graveyard " + game.Player2.GraveyardZone.Count + " was " + graveyard + ")");
        Check(me.BoardZone.Count(minion => minion.Card.Id == BroodQueen) == 2, "my own brood queens survive the removal");

        // 雷诺：血线 12 ≤ 15 → 置顶回满。
        var renoGame = Runner.NewGame(new GameSpec(dk, control, 15, 1));
        Controller sick = renoGame.Player1;
        AdvanceToMyTurn(renoGame, 5);
        int full = sick.Hero.Health + sick.Hero.Damage;
        MechanicProof.Damage(renoGame, sick.Hero, full - 12);
        Check(sick.Hero.Health == 12, $"the hero sits at 12 health (health {sick.Hero.Health})");
        LeagueCardsProof.SetHand(renoGame, sick, Reno);
        MechanicProof.Mana(sick, 6);
        var renoLine = new BloodDkLinePolicy(new GreedyPolicy(6));
        (PlayerTask heal, int healPhase) = renoLine.Judge(renoGame, sick, Runner.Legal(renoGame));
        Check(healPhase == BloodDkLinePolicy.PhaseDefend && heal.Source?.Card.Id == Reno,
            "at 12 health the Reno is the top priority (got " + heal.Source?.Card.Id + ", phase " + healPhase + ")");
        Check(Runner.Act(renoGame, heal), "the Reno resolves");
        Check(sick.Hero.Health == full, $"the highland heal brings the hero back to full ({sick.Hero.Health}/{full})");

        // 吸血鬼之血：残骸不足 → 只有第一段的 +5（第二段的引擎自动试缺席）。
        var bloodGame = Runner.NewGame(new GameSpec(dk, control, 17, 1));
        Controller blood = bloodGame.Player1;
        AdvanceToMyTurn(bloodGame, 5);
        MechanicProof.Damage(bloodGame, blood.Hero, 40 - 24);
        Check(blood.Hero.Health == 24, $"the hero sits at 24 health (health {blood.Hero.Health})");
        LeagueCardsProof.SetHand(bloodGame, blood, VampiricBlood);
        MechanicProof.Mana(blood, 2);
        var bloodLine = new BloodDkLinePolicy(new GreedyPolicy(7));
        (PlayerTask mend, int mendPhase) = bloodLine.Judge(bloodGame, blood, Runner.Legal(bloodGame));
        Check(mendPhase == BloodDkLinePolicy.PhaseDefend && mend.Source?.Card.Id == VampiricBlood,
            "at 24 health the Vampiric Blood plays in the defend phase (got " + mend.Source?.Card.Id + ")");
        Check(Runner.Act(bloodGame, mend), "the Vampiric Blood resolves");
        Check(blood.Hero.Health == 29, $"only the free stage paid out without corpses (health {blood.Hero.Health})");
    }

    // 断言 6（打断与护栏）：德鲁伊对手归类组合技；牧师对手按铺场升档快攻；脏鼠对手手牌 ≥4 才拍；帕奇维克
    // 费用回合 4 起拍、布莱恩先站；乐队的彩带挑吸血鬼之血（游荡恶鬼压底）；线外局面交给贪心时被闸的卡一张不出；
    // 停手线以下的僵局兜底先攻脸、再开发最便宜随从、再没有就施最便宜的法术。
    private static void TheDisruptAndTheGuardrailsHold(DeckList dk, DeckList control, DeckList combo)
    {
        var game = Runner.NewGame(new GameSpec(dk, combo, 19, 1));
        Controller me = game.Player1;
        AdvanceToMyTurn(game, 3);
        Check(BloodDkLinePolicy.OpponentKind(me) == BloodDkLinePolicy.OppKind.Combo, "the Druid deck is classified as combo");

        // 影牧升档（职业内变体）：牧师被职业字段归控场，前 6 个自己回合里对面铺出 ≥2 只、合计 ≥4 攻就按快攻打；
        // 差一只或攻击合计不满都不升档（宝珠轴/清场门/防线件按快攻路走的前提是升档真的发生）。
        var shadowGame = Runner.NewGame(new GameSpec(dk, control, 23, 1));
        Controller shadow = shadowGame.Player1;
        AdvanceToMyTurn(shadowGame, 3);
        Check(BloodDkLinePolicy.OpponentKind(shadow) == BloodDkLinePolicy.OppKind.Control,
            "the priest deck starts as control before any board tell");
        LeagueCardsProof.Summon(shadow.Opponent, MechanicProof.Ogre);
        Check(BloodDkLinePolicy.OpponentKind(shadow) == BloodDkLinePolicy.OppKind.Control,
            "one body under the flood line stays control");
        LeagueCardsProof.Summon(shadow.Opponent, MechanicProof.Ogre);
        Check(BloodDkLinePolicy.OpponentKind(shadow) == BloodDkLinePolicy.OppKind.Aggro,
            "two flooded bodies with four-plus total attack upgrade the priest to the aggro route");
        var line = new BloodDkLinePolicy(new GreedyPolicy(8));

        LeagueCardsProof.SetHand(game, me, DirtyRat);
        MechanicProof.Mana(me, 2);
        while (me.Opponent.HandZone.Count < 6)   // 脏鼠的手牌线钉死：把对手手牌垫到线上
            me.Opponent.HandZone.Add(Entity.FromCard(me.Opponent, Cards.FromId(Wisp)), -1);
        (PlayerTask rat, int ratPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(ratPhase == BloodDkLinePolicy.PhaseDisrupt && rat.Source?.Card.Id == DirtyRat,
            "with a fat opponent hand the Dirty Rat pulls in the disrupt phase (got " + rat.Source?.Card.Id + ")");
        Check(Runner.Act(game, rat), "the Dirty Rat resolves");

        // 帕奇维克：费用回合 4 起、布莱恩先站。
        AdvanceToMyTurn(game, 4);
        AnswerPending(game, me, line);
        LeagueCardsProof.SetHand(game, me, Brann, Patchwerk);
        MechanicProof.Mana(me, 10);
        (PlayerTask first, _) = line.Judge(game, me, Runner.Legal(game));
        Check(first.Source?.Card.Id == Brann, "the Brann lands before the Patchwerk (got " + first.Source?.Card.Id + ")");
        Check(Runner.Act(game, first), "the Brann resolves");
        (PlayerTask second, int secondPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(secondPhase == BloodDkLinePolicy.PhaseDisrupt && second.Source?.Card.Id == Patchwerk,
            "the Patchwerk follows in the disrupt phase (got " + second.Source?.Card.Id + ")");
        Check(Runner.Act(game, second), "the Patchwerk resolves");

        // 乐队的彩带：三选一挑吸血鬼之血，游荡恶鬼压底（它烧双方 1 费法术）。
        AdvanceToMyTurn(game, 5);
        AnswerPending(game, me, line);
        LeagueCardsProof.SetHand(game, me, Etc);
        MechanicProof.Mana(me, 4);
        (PlayerTask band, int bandPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(bandPhase == BloodDkLinePolicy.PhaseDisrupt && band.Source?.Card.Id == Etc,
            "against combo in the mid window the band manager goes down (got " + band.Source?.Card.Id + ")");
        Check(Runner.Act(game, band), "the band manager resolves");
        List<PlayerTask> bandPick = Runner.Legal(game);
        Check(bandPick.Count != 0 && bandPick.All(task => task is ChooseTask), "the band opens its three-card pick");
        (PlayerTask pick, _) = line.Judge(game, me, bandPick);
        var pickTask = (ChooseTask)pick;
        string picked = pickTask.Choices.Count > 0 && game.IdEntityDic.TryGetValue(pickTask.Choices[0], out IPlayable bandCard)
            ? bandCard.Card.Id : null;
        Check(picked == VampiricBlood, "the band pick takes the Vampiric Blood over the plague doctor and the wretch (got " + picked + ")");
        Check(Runner.Act(game, pick), "the band pick resolves");

        // 护栏与僵局兜底在干净的一局里钉（打断局的场面历史不掺进来）：被闸的卡一张不出（英雄牌、清场、
        // 抽滤都等各自的窗口）；停手线以下先攻脸（随从就绪后）、没有攻就开发最便宜的随从、再没有就施最便宜的法术。
        var guardGame = Runner.NewGame(new GameSpec(dk, combo, 21, 1));
        Controller guarded = guardGame.Player1;
        AdvanceToMyTurn(guardGame, 5);
        var guardLine = new BloodDkLinePolicy(new GreedyPolicy(9));
        LeagueCardsProof.SetHand(guardGame, guarded, Reno, RenoLoneRanger, Kerrigan, Marin, Ysera, OldGods, Magma);
        MechanicProof.Mana(guarded, 10);
        (PlayerTask held, int heldPhase) = guardLine.Judge(guardGame, guarded, Runner.Legal(guardGame));
        Check(held.Source?.Card.Id is not (Reno or RenoLoneRanger or Kerrigan or Marin or Ysera or OldGods or Magma),
            "the fallback withholds the gated cards (got " + held.Source?.Card.Id + ", phase " + heldPhase + ")");
        LeagueCardsProof.Summon(guarded, Wisp);
        PassTurn(guarded, "the guardrail fixture ends its turn");
        PassTurn(guardGame.Player2, "the guardrail fixture ends the opponent's turn");
        LeagueCardsProof.SetHand(guardGame, guarded, Ogre);
        MechanicProof.Mana(guarded, 10);
        TrimDeck(guarded, 2);
        PlayerTask breaker = BloodDkLinePolicy.StallBreaker(guarded, Runner.Legal(guardGame));
        Check(breaker != null && breaker.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && breaker.Target == guarded.Opponent.Hero,
            "below the hold line the breaker attacks face first (got " + breaker?.PlayerTaskType + ")");
        foreach (Minion own in guarded.BoardZone.Where(board => board.Card.Id == Wisp).ToArray()) Die(own);
        PlayerTask developer = BloodDkLinePolicy.StallBreaker(guarded, Runner.Legal(guardGame));
        Check(developer != null && developer.Source?.Card.Id == Ogre,
            "with no attack left the breaker develops the cheapest minion (got " + developer?.Source?.Card.Id + ")");
        LeagueCardsProof.SetHand(guardGame, guarded, Frostwalk);
        TrimDeck(guarded, 2);   // SetHand 把上一手的奥戈推回了牌库：僵局兜底只在停手线以下触发
        MechanicProof.Mana(guarded, 2);
        PlayerTask caster = BloodDkLinePolicy.StallBreaker(guarded, Runner.Legal(guardGame));
        Check(caster != null && caster.Source?.Card.Id == Frostwalk,
            "with no minion to develop the breaker casts the cheapest spell (got " + caster?.Source?.Card.Id + ")");
    }

    // 断言 7（真实对局 + 注册）：对快攻、控场、组合技各两个种子、两个座位，「线名的动作必须合法」在每个决定上；
    // 数每个阶段各做了多少个决定，每局的 8 个统计照录音策略那样记并查范围；注册行照野猪术同款钉。
    private static (int[] Phases, int Games, int Unfinished) RealGames(DeckList dk, DeckList aggro, DeckList control, DeckList combo)
    {
        Check(Policies.Create("line-blood-dk", 1) is BloodDkLinePolicy,
            "Policies.Create builds the line by kind name");
        Check(SeatPolicies.SourceOf("line-blood-dk", null) == AnswerSource.Self
            && SeatPolicies.SourceOf("line-blood-dk", "line-blood-dk") == AnswerSource.Self,
            "the blood DK line judges its own seat like the boarlock line");
        var phases = new int[10];
        int games = 0, unfinished = 0;
        foreach ((DeckList other, string label) in new[] { (aggro, "aggro"), (control, "control"), (combo, "combo") })
            for (int seed = 1; seed <= 2; seed++)
                for (int seat = 1; seat <= 2; seat++)
                {
                    var watching = new Watching(new BloodDkLinePolicy(new GreedyPolicy(seed * 5 + seat)), phases);
                    var spec = seat == 1 ? new GameSpec(dk, other, seed + 30, seat) : new GameSpec(other, dk, seed + 30, seat % 2 + 1);
                    var greedy = new GreedyPolicy(seed * 5 + 3 - seat);
                    GameResult result = Runner.Play(spec, seat == 1 ? watching : greedy, seat == 2 ? watching : greedy, check: true);
                    games++;
                    if (!result.Finished)
                    {
                        unfinished++;
                        Console.WriteLine("  note: " + label + " seat " + seat + " not finished: "
                            + (result.Error ?? "no error text").Split('\n')[0]);
                    }
                    Check(!result.Crashed, "the line policy plays a whole game without crashing: " + (result.Error ?? "ok"));
                    Check(result.BlankCards.All(id => !dk.Cards.Any(card => card.Id == id)),
                        "every card of the deck list plays with behaviour (blanks came only from generated cards): "
                        + string.Join(",", result.BlankCards));
                    int[] stats = watching.Stats;
                    Check(stats[0] == 0 || stats[0] <= result.Turns, "the staff turn is a real turn (" + stats[0] + ")");
                    Check(stats[1] == 0 || stats[1] <= result.Turns, "the Kerrigan turn is a real turn (" + stats[1] + ")");
                    Check(stats[2] == 0 || stats[2] <= result.Turns, "the Reno turn is a real turn (" + stats[2] + ")");
                    Check(stats[3] == 0 || stats[3] <= result.Turns, "the Lone Ranger turn is a real turn (" + stats[3] + ")");
                    Check(stats[6] == 0 || stats[6] <= result.Turns, "the Vampiric Blood turn is a real turn (" + stats[6] + ")");
                    Check(stats[4] >= 0 && stats[5] >= 0 && stats[7] >= 0,
                        "the counts are never negative (hero attacks " + stats[4] + ", peak draws " + stats[5]
                        + ", orb buries " + stats[7] + ")");
                }
        Check(phases[BloodDkLinePolicy.PhaseMulligan] >= 6, $"{phases[BloodDkLinePolicy.PhaseMulligan]} mulligan decisions");
        Check(phases[BloodDkLinePolicy.PhaseDig] >= 1 && phases[BloodDkLinePolicy.PhaseOrdinary] >= 1,
            $"the line reaches the dig and the greedy fallback: dig {phases[BloodDkLinePolicy.PhaseDig]},"
            + $" ordinary {phases[BloodDkLinePolicy.PhaseOrdinary]}");
        return (phases, games, unfinished);
    }

    // 线策略加上记账：每个决定它挑的动作必须在合法清单里，按阶段计数，每局的统计照录音策略那样记。
    private sealed class Watching : IPolicy
    {
        private readonly BloodDkLinePolicy _line;
        private readonly int[] _phases;
        public int[] Stats { get; } = new int[SampleWriter.Stats];
        public Watching(BloodDkLinePolicy line, int[] phases) { _line = line; _phases = phases; }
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
