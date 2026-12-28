using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// XL 高地恶魔猎手的线策略（sim/league/HighlanderDhLinePolicy.cs）：换牌照指导第 3 节三路逐张钉；攻击线走引擎
// 真实路径——布洛克斯加（TIME_020）开局消失（FabledRules.Vanish，neverOpening，换牌永远见不到），门给对面召唤
// 1/1 恶魔、恶魔死时我抽一张并洗下一道门（TIME_020t2..t5 阶梯），斧（TIME_020t1）的英雄攻击击杀把下一道门从
// 牌库抽上手，第四只门恶魔（TIME_020t5t）的死由 FabledRules.ReturnVanished 把 2 费 12/12 冲锋回手；克苏恩凑条
// 走全局位掩码（CthunRules.Progress，子嗣战吼/鞭子攻击各选一条，四条点满帝国之眼才拍）；滑翔只在手 ≤2 值流放价；
// 线外局面交给贪心且门/武器/雷诺/帝国之眼/滑翔/芬利被拿走；注册行 Policies.Create/SeatPolicies.SourceOf 照钉。
// 引擎口径与 guide 的出入以引擎为准（门进度按坟里门恶魔 dbf 数、斧触发不限恶魔、锋鳞把 0 费门抬到 2 费）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class HighlanderDhLineProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string XlDh = "1e05d07767f5";   // XL Highlander DH 局数最多的版本牌表（344 局，40 卡全不重复）
    private const string Broxigar = "TIME_020", Axe = "TIME_020t1", Portal2 = "TIME_020t2", Portal3 = "TIME_020t3",
        Portal4 = "TIME_020t4", Portal5 = "TIME_020t5";
    private const string Cthun = "BE_013", Spawn = "BE_014";
    private const string Reno = "LOE_011", Glide = "SCH_356", Infiltrate = "GDB_902", Prosecutor = "MAW_014";
    private const string Finley = "TSC_908", Opal = "TOY_645", Depths = "TSC_608", ManaBurn = "BT_753";
    private const string WatchPost = "BAR_074", Razorscale = "TTN_924", Felrattler = "WC_701", Infestation = "TLC_902";
    private const string Spirit = "TOY_028", Pick = "DEEP_014", Sigil = "BAR_705", Rat = "JAIL_205";
    private const string Albatross = "DRG_071", Polkelt = "SCH_428", Greed = "DED_506";
    private const string Coin = "GAME_005", Wisp = "CS2_231", Ogre = "CS2_200", Golem = "CS2_186";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    // 把一局推到 DH 玩家（一号玩家）的第 turn 个回合：两边都只出结束回合，挂着的选择随手答一个。手牌要先摆好。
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
        Check(game.CurrentPlayer == game.Player1, "the fixture stopped on the DH player's turn");
    }

    // 战吼触发的条件是牌库里有帝国之眼（SpawnOfCthun.Ready）——回合开始的抽牌把它抽上手时送回牌库底；
    // 牌库里一张都没有（比如被先前的死亡抽干）就补一张到底，保证四个子嗣都能触发。
    private static void EnsureCthunInDeck(Controller me)
    {
        foreach (IPlayable stray in me.HandZone.Where(card => card.Card.Id == Cthun).ToArray())
            me.DeckZone.Add(me.HandZone.Remove(stray), 0);
        if (!me.DeckZone.Any(card => card.Card.Id == Cthun))
            me.DeckZone.Add(Entity.FromCard(me, Cards.FromId(Cthun),
                new EntityData { [GameTag.ZONE] = (int)Zone.DECK }), 0);
    }

    // 牌库削到 count 张（僵局兜底的停手线场景；先 SetHand 再削——SetHand 把手牌塞回牌库）。
    private static void TrimDeck(Controller me, int count)
    {
        while (me.DeckZone.Count > count) me.DeckZone.Remove(me.DeckZone.TopCard);
    }

    private static DeckList Implemented(IReadOnlyList<DeckList> decks, string archetype) =>
        decks.FirstOrDefault(candidate => candidate.Archetype.Contains(archetype, StringComparison.OrdinalIgnoreCase)
            && candidate.Cards.All(card => card.Implemented));

    [GroupProof("highlander-dh-line")]
    internal static void Run()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList dh = decks.First(deck => deck.Key == XlDh);
        DeckList aggro = Implemented(decks, "Warrior");
        DeckList control = Implemented(decks, "Priest") ?? Implemented(decks, "Paladin") ?? Implemented(decks, "Warlock");
        DeckList combo = Implemented(decks, "Druid") ?? Implemented(decks, "Mage") ?? Implemented(decks, "Rogue");
        Check(dh.Sideboards.Count > 0, "the XL DH list carries its ETC band sideboard");
        Check(dh.Cards.All(card => card.Implemented), "all 40 cards of the XL highlander DH list are implemented");
        Check(aggro != null && control != null && combo != null, "the meta file has implemented Warrior/Priest/Druid lists to branch against");
        MulliganKeepsTheGuideTable(dh, aggro);
        TheAttackLineRunsTheAxeLoop(dh, control);
        BroxigarReturnsAfterFourDemons(dh, control);
        TheCthunLineCountsTheFourAbilities(dh, control);
        TheDefendBranchClearsAndHeals(dh, aggro, control);
        TheDisruptAndTheGuardrailsHold(dh, combo);
        (int[] phases, int games, int unfinished) = RealGames(dh, aggro, control, combo);
        Console.WriteLine($"PASS league XL highlander DH line policy: the mulligan follows the guide's three branch tables,"
            + $" the attack line equips the Axe of Cenarius, plays the Argus portal, kills the summoned demon with the hero"
            + $" and the next portal arrives, Broxigar returns to hand after the fourth demon dies and lands as a 2-mana 12/12 charge,"
            + $" four Spawn battlecries light all four C'Thun bits before the Eye is played, Infiltrate spares the target while"
            + $" Reno heals from 12 and Glide waits against aggro, and the fallback withholds the gated cards; in {games}"
            + $" real games against greedy ({unfinished} not finished): mulligan {phases[HighlanderDhLinePolicy.PhaseMulligan]},"
            + $" dig {phases[HighlanderDhLinePolicy.PhaseDig]}, defend {phases[HighlanderDhLinePolicy.PhaseDefend]},"
            + $" attack {phases[HighlanderDhLinePolicy.PhaseAttack]}, c'thun {phases[HighlanderDhLinePolicy.PhaseCthun]},"
            + $" disrupt {phases[HighlanderDhLinePolicy.PhaseDisrupt]}, finish {phases[HighlanderDhLinePolicy.PhaseFinish]},"
            + $" ordinary {phases[HighlanderDhLinePolicy.PhaseOrdinary]} decisions");
    }

    // 断言 1（换牌）：指导第 3 节三路留牌表逐张钉（快攻一路、组合技一路、控场一路），再打一局真实换牌对一遍。
    private static void MulliganKeepsTheGuideTable(DeckList dh, DeckList aggro)
    {
        foreach ((string cardId, bool aggroKeep, bool comboKeep, bool controlKeep) in new[] {
            (Coin, true, true, true),
            (WatchPost, true, false, false), (Razorscale, true, true, false), (Felrattler, true, false, false),
            (Infestation, true, false, false), (Spirit, true, false, false), (Pick, true, false, false),
            (Sigil, true, false, false),
            (Rat, false, true, false), (Prosecutor, false, true, false), (ManaBurn, false, true, false),
            (Albatross, false, true, false), (Glide, false, true, false),
            (Axe, false, false, true), (Polkelt, false, false, true), (Depths, false, false, true),
            (Spawn, false, false, true), (Greed, false, false, true),
            (Cthun, false, false, false), (Reno, false, false, false), (Broxigar, false, false, false),
        })
            Check(HighlanderDhLinePolicy.Keeps(cardId, CardClass.WARRIOR) == aggroKeep
                && HighlanderDhLinePolicy.Keeps(cardId, CardClass.DRUID) == comboKeep
                && HighlanderDhLinePolicy.Keeps(cardId, CardClass.PRIEST) == controlKeep,
                cardId + " is kept exactly when the guide's branch table keeps it");
        var line = new HighlanderDhLinePolicy(new GreedyPolicy(1));
        var greedy = new GreedyPolicy(3);
        var game = Runner.NewGame(new GameSpec(dh, aggro, 7, 1));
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
            Check(phase == HighlanderDhLinePolicy.PhaseMulligan && legal.Contains(task) && task is ChooseTask,
                "the mulligan decision is a legal keep list with the mulligan phase");
            var kept = (ChooseTask)task;
            foreach (int id in mulligan.Choice.Choices)
            {
                string card = game.IdEntityDic.TryGetValue(id, out IPlayable dealt) ? dealt.Card.Id : null;
                Check(kept.Choices.Contains(id) == HighlanderDhLinePolicy.Keeps(card, mulligan.Opponent.HeroClass),
                    card + " is kept exactly when the line keeps it in a real mulligan");
            }
            judged++;
            Runner.Act(game, task);
        }
        Check(judged == 1 && game.Step != Step.BEGIN_MULLIGAN, "the DH seat judged one mulligan and the game went on");
    }

    // 断言 2（攻击线）：布洛克斯加开局消失；挂斧 → 放门 → 对面场上出现 1/1 门恶魔 → 英雄攻击砍死它
    // → 坟里多一只门恶魔（进度 +1）、下一道门到了我手上或牌库（斧的击杀抽门/恶魔亡语洗门）。
    private static void TheAttackLineRunsTheAxeLoop(DeckList dh, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(dh, control, 9, 1));
        Controller me = game.Player1;
        AdvanceToMyTurn(game, 3);
        Check(!me.DeckZone.Any(card => card.Card.Id == Broxigar) && !me.HandZone.Any(card => card.Card.Id == Broxigar),
            "Broxigar vanished from deck and hand at the start (Fabled neverOpening)");
        LeagueCardsProof.SetHand(game, me, Axe, Portal2);
        MechanicProof.Mana(me, 6);
        var line = new HighlanderDhLinePolicy(new GreedyPolicy(2));
        (PlayerTask equip, int equipPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(equipPhase == HighlanderDhLinePolicy.PhaseAttack && equip.Source?.Card.Id == Axe,
            "with the axe and the first portal in hand the line equips the axe first (got "
            + equip.Source?.Card.Id + ", phase " + equipPhase + ")");
        Check(Runner.Act(game, equip), "the axe equips");
        Check(me.Hero.Weapon?.Card.Id == Axe, "the Axe of Cenarius is the equipped weapon");
        (PlayerTask portal, int portalPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(portalPhase == HighlanderDhLinePolicy.PhaseAttack && portal.Source?.Card.Id == Portal2,
            "with the axe equipped the line plays the first portal (got " + portal.Source?.Card.Id + ")");
        Check(Runner.Act(game, portal), "the portal resolves");
        string demonId = Portal2 + "t";
        Minion demon = game.Player2.BoardZone.FirstOrDefault(minion => minion.Card.Id == demonId);
        Check(demon != null, "the portal summons the 1/1 demon for the opponent");
        (PlayerTask attack, int attackPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(attackPhase == HighlanderDhLinePolicy.PhaseAttack && attack.PlayerTaskType == PlayerTaskType.HERO_ATTACK
            && attack.Target == demon,
            "the hero attack targets the portal demon (got " + attack.PlayerTaskType + " on " + attack.Target?.Card?.Id + ")");
        Check(Runner.Act(game, attack), "the hero attack resolves");
        Check(demon.Health <= 0 || game.Player2.BoardZone.All(minion => minion != demon),
            "the demon died to the hero attack");
        int deaths = game.HistoryFacts.Query.Deaths()
            .Count(death => death.ControllerId == game.Player2.Id && death.DefinitionKnown && death.DbfId == 120142);
        Check(deaths == 1, $"the demon death carries the portal dbf the progress counter reads (deaths {deaths})");
        Check(me.HandZone.Any(card => card.Card.Id == Portal3) || me.DeckZone.Any(card => card.Card.Id == Portal3),
            "the next portal is on its way (the axe pull or the demon's deathrattle shuffle)");
    }

    // 断言 3（布洛克斯加回手）：四道门逐阶放、四只恶魔逐只杀；第四只死的时候布洛克斯加按 2 费回手，
    // 线立刻把它拍上场（12/12 冲锋），下一个决定就打脸。
    private static void BroxigarReturnsAfterFourDemons(DeckList dh, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(dh, control, 11, 1));
        Controller me = game.Player1;
        AdvanceToMyTurn(game, 2);
        var line = new HighlanderDhLinePolicy(new GreedyPolicy(4));
        foreach (string portal in new[] { Portal2, Portal3, Portal4, Portal5 })
        {
            LeagueCardsProof.SetHand(game, me, portal);
            MechanicProof.Mana(me, 6);
            (PlayerTask play, int phase) = line.Judge(game, me, Runner.Legal(game));
            Check(phase == HighlanderDhLinePolicy.PhaseAttack && play.Source?.Card.Id == portal,
                $"the line plays the stage {portal[9]} portal (got " + play.Source?.Card.Id + ", phase " + phase + ")");
            Check(Runner.Act(game, play), "the portal resolves");
            Minion demon = game.Player2.BoardZone.FirstOrDefault(minion => minion.Card.Id == portal + "t");
            Check(demon != null, $"the stage {portal[9]} portal summons its demon");
            MechanicProof.Damage(game, demon, 99);
        }
        IPlayable broxigar = me.HandZone.FirstOrDefault(card => card.Card.Id == Broxigar);
        Check(broxigar != null, "Broxigar returns to hand after the fourth demon dies (FabledRules.ReturnVanished)");
        Check(broxigar.Cost == 2, $"the returned Broxigar costs 2 (cost {broxigar.Cost})");
        // 钉死手牌：第四只恶魔的死抽的那张是随机的，别让它把下一道门顶到布洛克斯加前面（门在分支里排先）。
        LeagueCardsProof.SetHand(game, me, Broxigar);
        MechanicProof.Mana(me, 6);
        (PlayerTask land, int landing) = line.Judge(game, me, Runner.Legal(game));
        Check(landing == HighlanderDhLinePolicy.PhaseAttack && land.Source?.Card.Id == Broxigar,
            "the line lands the returned Broxigar at once (got " + land.Source?.Card.Id + ")");
        Check(Runner.Act(game, land), "Broxigar enters play");
        Minion body = me.BoardZone.FirstOrDefault(minion => minion.Card.Id == Broxigar);
        Check(body != null && body.AttackDamage == 12 && body.Health == 12,
            $"Broxigar is a 12/12 on the board (attack {body?.AttackDamage}, health {body?.Health})");
        (PlayerTask strike, int strikePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(strike.PlayerTaskType == PlayerTaskType.MINION_ATTACK && strike.Target == game.Player2.Hero,
            "the charged Broxigar goes face at once (got " + strike.PlayerTaskType + ")");
        Check(Runner.Act(game, strike), "the charge hit resolves");
        Check(game.Player2.Hero.Damage >= 12, $"the charge dealt 12 to the opponent's face (damage {game.Player2.Hero.Damage})");
    }

    // 断言 3/4（克苏恩凑条）：四个子嗣逐个下场，每次触发的技能挑选按「先凑没点过的条」排——四位掩码
    // 逐个点亮（愤怒/仆从/领域/凝视），四条点满之前帝国之眼压在手里，点满后按 10 费拍成 12/12。
    private static void TheCthunLineCountsTheFourAbilities(DeckList dh, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(dh, control, 13, 1));
        Controller me = game.Player1;
        AdvanceToMyTurn(game, 4);
        LeagueCardsProof.Summon(game.Player2, Golem);   // 凝视要有敌方目标，愤怒的飞弹也要有去处
        LeagueCardsProof.SetHand(game, me, Spawn, Spawn);
        var line = new HighlanderDhLinePolicy(new GreedyPolicy(5));
        int played = 0;
        for (int round = 0; round < 2; round++)
        {
            MechanicProof.Mana(me, 10);
            EnsureCthunInDeck(me);
            foreach (int _ in Enumerable.Range(0, 2))
            {
                AnswerPending(game, me, line, played);
                (PlayerTask play, int phase) = line.Judge(game, me, Runner.Legal(game));
                Check(phase == HighlanderDhLinePolicy.PhaseCthun && play.Source?.Card.Id == Spawn,
                    $"spawn {played + 1}: the line plays the Spawn of C'Thun while bits are unset (got "
                    + play.Source?.Card.Id + ", phase " + phase + ")");
                Check(Runner.Act(game, play), "the Spawn resolves into an ability pick");
                played++;
                List<PlayerTask> legal = Runner.Legal(game);
                Check(legal.Count != 0 && legal.All(task => task is ChooseTask),
                    $"spawn {played}: the battlecry leaves the ability pick open");
                (PlayerTask pick, int pickPhase) = line.Judge(game, me, legal);
                Check(pickPhase == HighlanderDhLinePolicy.PhaseCthun && pick is ChooseTask,
                    $"spawn {played}: the ability pick is a choose task with the c'thun phase (phase {pickPhase})");
                var choose = (ChooseTask)pick;
                string picked = choose.Choices.Count != 0 && game.IdEntityDic.TryGetValue(choose.Choices[0], out IPlayable ability)
                    ? ability.Card.Id : null;
                int bitsBefore = HighlanderDhLinePolicy.CthunBits(me);
                Check(Runner.Act(game, pick), "the ability pick resolves");
                Check(bitsBefore + 1 == HighlanderDhLinePolicy.CthunBits(me),
                    $"spawn {played}: the pick lit a new bit, not one already set ({picked} at {bitsBefore} bits)");
                AnswerPending(game, me, line, played);
            }
            if (round == 0)
            {
                MechanicProof.EndTurn(me);
                MechanicProof.EndTurn(game.Player2);
                LeagueCardsProof.SetHand(game, me, Spawn, Spawn);
            }
        }
        Check(HighlanderDhLinePolicy.CthunBits(me) == 4, $"four spawns lit all four bits (bits {HighlanderDhLinePolicy.CthunBits(me)})");
        LeagueCardsProof.SetHand(game, me, Cthun);
        MechanicProof.Mana(me, 10);
        (PlayerTask held, _) = line.Judge(game, me, Runner.Legal(game));
        Check(held.Source?.Card.Id == Cthun, "with all four bits the line plays the Eye at once (got " + held.Source?.Card.Id + ")");
        Check(Runner.Act(game, held), "the Eye resolves");
        Minion eye = me.BoardZone.FirstOrDefault(minion => minion.Card.Id == Cthun);
        Check(eye != null && eye.AttackDamage == 12, $"the Eye is a 12/12 on the board (attack {eye?.AttackDamage})");
    }

    // 挂着的拣选（凝视的指名这类跟在技能挑选后面的新式决定）照引擎的路子答掉：线的 Judge 挑、Runner.Act 答待答。
    private static void AnswerPending(Game game, Controller me, HighlanderDhLinePolicy line, int played)
    {
        for (int guard = 0; guard < 4; guard++)
        {
            List<PlayerTask> legal = Runner.Legal(game);
            if (legal.Count == 0 || !legal.All(task => task is ChooseTask)) return;
            (PlayerTask answer, int answerPhase) = line.Judge(game, me, legal);
            Check(answerPhase == HighlanderDhLinePolicy.PhaseCthun && answer is ChooseTask,
                $"spawn {played}: a pending pick carries the c'thun phase (phase {answerPhase}, "
                + answer.Source?.Card.Id + ")");
            Check(Runner.Act(game, answer), "the pending pick resolves");
        }
    }

    // 断言 5（防守）：潜入指自己人 sparing 它、对面小怪全吃 3 点；血线 12 时雷诺置顶回满；滑翔只在
    // 手牌 ≤2 的流放价出手、对快攻压着不放。
    private static void TheDefendBranchClearsAndHeals(DeckList dh, DeckList aggro, DeckList control)
    {
        var clearGame = Runner.NewGame(new GameSpec(dh, control, 15, 1));
        Controller me = clearGame.Player1;
        AdvanceToMyTurn(clearGame, 5);
        Minion spared = LeagueCardsProof.Summon(me, Golem);
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(clearGame.Player2, Wisp);
        LeagueCardsProof.SetHand(clearGame, me, Infiltrate);
        MechanicProof.Mana(me, 3);
        var line = new HighlanderDhLinePolicy(new GreedyPolicy(6));
        (PlayerTask clear, int clearPhase) = line.Judge(clearGame, me, Runner.Legal(clearGame));
        Check(clearPhase == HighlanderDhLinePolicy.PhaseDefend && clear.Source?.Card.Id == Infiltrate
            && clear.Target == spared,
            "the Infiltrate targets my own Golem to spare it (got " + clear.Source?.Card.Id + " on " + clear.Target?.Card?.Id
            + ", phase " + clearPhase + ")");
        Check(Runner.Act(clearGame, clear), "the Infiltrate resolves");
        Check(clearGame.Player2.BoardZone.Count == 0, "the three wisps died to the directed AoE");
        Check(spared.Damage == 0, $"the spared Golem took no damage (damage {spared.Damage})");

        var renoGame = Runner.NewGame(new GameSpec(dh, control, 17, 1));
        Controller sick = renoGame.Player1;
        AdvanceToMyTurn(renoGame, 5);
        int full = sick.Hero.Health + sick.Hero.Damage;
        MechanicProof.Damage(renoGame, sick.Hero, full - 12);
        Check(sick.Hero.Health == 12, $"the hero sits at 12 health (health {sick.Hero.Health})");
        LeagueCardsProof.SetHand(renoGame, sick, Reno);
        MechanicProof.Mana(sick, 6);
        (PlayerTask heal, int healPhase) = line.Judge(renoGame, sick, Runner.Legal(renoGame));
        Check(healPhase == HighlanderDhLinePolicy.PhaseDefend && heal.Source?.Card.Id == Reno,
            "at 12 health the Reno is the top priority (got " + heal.Source?.Card.Id + ", phase " + healPhase + ")");
        Check(Runner.Act(renoGame, heal), "the Reno resolves");
        Check(sick.Hero.Health == full, $"the highland heal brings the hero back to full ({sick.Hero.Health}/{full})");

        var slowGame = Runner.NewGame(new GameSpec(dh, control, 19, 1));
        Controller slow = slowGame.Player1;
        AdvanceToMyTurn(slowGame, 6);
        LeagueCardsProof.SetHand(slowGame, slow, Glide);
        MechanicProof.Mana(slow, 4);
        (PlayerTask reset, int resetPhase) = line.Judge(slowGame, slow, Runner.Legal(slowGame));
        Check(resetPhase == HighlanderDhLinePolicy.PhaseDefend && reset.Source?.Card.Id == Glide,
            "with one card in hand against control the Glide is worth the outcast (got " + reset.Source?.Card.Id + ")");
        Check(Runner.Act(slowGame, reset), "the Glide resolves");
        Check(slow.HandZone.Count == 4, $"the outcast refilled the hand to four (hand {slow.HandZone.Count})");

        var fastGame = Runner.NewGame(new GameSpec(dh, aggro, 21, 1));
        Controller fast = fastGame.Player1;
        AdvanceToMyTurn(fastGame, 6);
        LeagueCardsProof.SetHand(fastGame, fast, Glide);
        MechanicProof.Mana(fast, 4);
        (PlayerTask held, _) = line.Judge(fastGame, fast, Runner.Legal(fastGame));
        Check(held.Source?.Card.Id != Glide,
            "against aggro the line holds the Glide even at one card in hand (got " + held.Source?.Card.Id + ")");
    }

    // 断言 6（打断与护栏）：组合技对手第 4 个费用回合起公诉人置顶；线外局面交给贪心时滑翔/芬利/欧珀石/
    // 帝国之眼被拿走；停手线以下的僵局兜底先攻脸、再开发最便宜随从。
    private static void TheDisruptAndTheGuardrailsHold(DeckList dh, DeckList combo)
    {
        var disruptGame = Runner.NewGame(new GameSpec(dh, combo, 23, 1));
        Controller me = disruptGame.Player1;
        AdvanceToMyTurn(disruptGame, 4);
        Check(HighlanderDhLinePolicy.OpponentKind(me) == HighlanderDhLinePolicy.OppKind.Combo,
            "the Druid deck is classified as combo");
        LeagueCardsProof.SetHand(disruptGame, me, Prosecutor);
        MechanicProof.Mana(me, 4);
        var line = new HighlanderDhLinePolicy(new GreedyPolicy(7));
        (PlayerTask lockHand, int lockPhase) = line.Judge(disruptGame, me, Runner.Legal(disruptGame));
        Check(lockPhase == HighlanderDhLinePolicy.PhaseDisrupt && lockHand.Source?.Card.Id == Prosecutor,
            "on turn 4 against combo the Prosecutor goes down before the own setup (got "
            + lockHand.Source?.Card.Id + ", phase " + lockPhase + ")");
        Check(Runner.Act(disruptGame, lockHand), "the Prosecutor resolves");

        var guardGame = Runner.NewGame(new GameSpec(dh, combo, 25, 1));
        Controller guarded = guardGame.Player1;
        AdvanceToMyTurn(guardGame, 5);
        LeagueCardsProof.SetHand(guardGame, guarded, Glide, Finley, Opal, Cthun);
        MechanicProof.Mana(guarded, 10);
        (PlayerTask pick, int pickPhase) = line.Judge(guardGame, guarded, Runner.Legal(guardGame));
        Check(pick.Source?.Card.Id is not (Glide or Finley or Opal or Cthun),
            "the fallback withholds the gated cards (got " + pick.Source?.Card.Id + ", phase " + pickPhase + ")");
        // 僵局兜底（直接钉，参照老师线）：停手线以下先攻脸（随从就绪后）、没有攻就开发最便宜的随从、
        // 再没有就施最便宜的法术。
        LeagueCardsProof.Summon(guarded, Wisp);
        MechanicProof.EndTurn(guarded);
        MechanicProof.EndTurn(guardGame.Player2);
        LeagueCardsProof.SetHand(guardGame, guarded, Ogre);
        MechanicProof.Mana(guarded, 10);
        TrimDeck(guarded, 2);
        PlayerTask breaker = HighlanderDhLinePolicy.StallBreaker(guarded, Runner.Legal(guardGame));
        Check(breaker != null && breaker.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && breaker.Target == guarded.Opponent.Hero,
            "below the hold line the breaker attacks face first (got " + breaker?.PlayerTaskType + ")");
        foreach (Minion mine in guarded.BoardZone.Where(board => board.Card.Id == Wisp).ToArray()) Die(mine);
        PlayerTask developer = HighlanderDhLinePolicy.StallBreaker(guarded, Runner.Legal(guardGame));
        Check(developer != null && developer.Source?.Card.Id == Ogre,
            "with no attack left the breaker develops the cheapest minion (got " + developer?.Source?.Card.Id + ")");
        LeagueCardsProof.SetHand(guardGame, guarded, ManaBurn);
        TrimDeck(guarded, 2);   // SetHand 把上一手的奥戈推回了牌库：僵局兜底只在停手线以下触发
        MechanicProof.Mana(guarded, 1);
        PlayerTask caster = HighlanderDhLinePolicy.StallBreaker(guarded, Runner.Legal(guardGame));
        Check(caster != null && caster.Source?.Card.Id == ManaBurn,
            "with no minion to develop the breaker casts the cheapest spell (got " + caster?.Source?.Card.Id + ")");
    }

    // 断言 7（真实对局 + 注册）：对快攻、控场、组合技各两个种子、两个座位，「线名的动作必须合法」在每个
    // 决定上；数每个阶段各做了多少个决定，每局的 8 个统计照录音策略那样记并查范围；注册行照野猪术同款钉。
    private static (int[] Phases, int Games, int Unfinished) RealGames(DeckList dh, DeckList aggro, DeckList control, DeckList combo)
    {
        Check(Policies.Create("line-highlander-dh", 1) is HighlanderDhLinePolicy,
            "Policies.Create builds the line by kind name");
        Check(SeatPolicies.SourceOf("line-highlander-dh", null) == AnswerSource.Self
            && SeatPolicies.SourceOf("line-highlander-dh", "line-highlander-dh") == AnswerSource.Self,
            "the DH line judges its own seat like the boarlock line");
        var phases = new int[9];
        int games = 0, unfinished = 0;
        foreach ((DeckList other, string label) in new[] { (aggro, "aggro"), (control, "control"), (combo, "combo") })
            for (int seed = 1; seed <= 2; seed++)
                for (int seat = 1; seat <= 2; seat++)
                {
                    var watching = new Watching(new HighlanderDhLinePolicy(new GreedyPolicy(seed * 5 + seat)), phases);
                    var spec = seat == 1 ? new GameSpec(dh, other, seed + 30, seat) : new GameSpec(other, dh, seed + 30, seat % 2 + 1);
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
                    Check(result.BlankCards.All(id => !dh.Cards.Any(card => card.Id == id)),
                        "every card of the deck list plays with behaviour (blanks came only from generated cards): "
                        + string.Join(",", result.BlankCards));
                    int[] stats = watching.Stats;
                    Check(stats[0] == 0 || stats[0] <= result.Turns, "the first portal turn is a real turn (" + stats[0] + ")");
                    Check(stats[1] == 0 || stats[1] <= result.Turns, "the Broxigar turn is a real turn (" + stats[1] + ")");
                    Check(stats[2] == 0 || stats[2] is >= 2 and <= 5, "the portal stage counter is a real stage (" + stats[2] + ")");
                    Check(stats[3] == 0 || stats[3] <= result.Turns, "the full-progress turn is a real turn (" + stats[3] + ")");
                    Check(stats[4] >= 0 && stats[5] >= 0 && stats[7] >= 0,
                        "the counts are never negative (hero attacks " + stats[4] + ", peak draws " + stats[5]
                        + ", last stands " + stats[7] + ")");
                    Check(stats[6] == 0 || stats[6] <= result.Turns, "the Reno turn is a real turn (" + stats[6] + ")");
                }
        Check(phases[HighlanderDhLinePolicy.PhaseMulligan] >= 6, $"{phases[HighlanderDhLinePolicy.PhaseMulligan]} mulligan decisions");
        Check(phases[HighlanderDhLinePolicy.PhaseDig] >= 1 && phases[HighlanderDhLinePolicy.PhaseOrdinary] >= 1,
            $"the line reaches the dig and the greedy fallback: dig {phases[HighlanderDhLinePolicy.PhaseDig]},"
            + $" ordinary {phases[HighlanderDhLinePolicy.PhaseOrdinary]}");
        return (phases, games, unfinished);
    }

    private static void Die(Minion minion)
    {
        minion.ToBeDestroyed = true;
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    // 线策略加上记账：每个决定它挑的动作必须在合法清单里，按阶段计数，每局的统计照录音策略那样记。
    private sealed class Watching : IPolicy
    {
        private readonly HighlanderDhLinePolicy _line;
        private readonly int[] _phases;
        public int[] Stats { get; } = new int[SampleWriter.Stats];
        public Watching(HighlanderDhLinePolicy line, int[] phases) { _line = line; _phases = phases; }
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
