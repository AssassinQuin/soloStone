using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 野猪术 v2 的线策略（sim/league/BoarlockLinePolicyV2.cs）：换牌照指导 62k 局留牌先验逐张钉（快攻/组合技/控制三路）；
// 两枚显式计数器跟引擎走（野猪死亡数按己方墓地、恩佐斯费用=15−召唤过的亡语随从数）；末日仪式的场面线按引擎口径
// （5+ 含被消灭那只，第五只召唤恶魔）实机钉；对快攻先防守（亵渎/绵羊清铺板、血线压力回血）、对控制焊装弃手清场、
// 魔眼弃牌口绕开恩佐斯与野猪；恩佐斯 15 费扣着不下、9 费正着下并当场激活进「召唤」发现；真实联赛对局对贪心冒烟，
// 「线名的动作必须合法」逐决定查。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BoarlockV2LineProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string BoarlockId = "db69f7397791";
    private const string Nzoth = "BE_017", Boar = "SW_075", Sword = "SW_075t", Sheep = "GVG_076", Dinomancer = "UNG_830",
        Wavefinder = "CATA_490", DarkPact = "LOOT_017", Ritual = "CS3_002", Tomb = "TLC_451", Fracking = "WW_092",
        Fuel = "WW_441", Hand = "BT_300", Cave = "WON_103", Defile = "ICC_041", Domino = "MIS_027", Sentence = "CAP_404",
        Claw = "END_016", Welding = "TTN_463", Finley = "TSC_908", Coin = "GAME_005", Demon = "CS3_002t";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static DeckList Implemented(IReadOnlyList<DeckList> decks, string archetype) =>
        decks.FirstOrDefault(candidate => candidate.Archetype.Contains(archetype, StringComparison.OrdinalIgnoreCase)
            && candidate.Cards.All(card => card.Implemented));

    [GroupProof("league-boarlock-v2-line")]
    internal static void Run()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == BoarlockId);
        DeckList aggro = Implemented(decks, "Warrior");
        DeckList control = Implemented(decks, "Priest") ?? Implemented(decks, "Paladin") ?? Implemented(decks, "Warlock");
        Check(boarlock.Cards.All(card => card.Implemented), "all 30 cards of the boarlock list are implemented");
        Check(aggro != null && control != null, "the meta file has implemented Warrior and Priest lists to branch against");
        MulliganKeepsTheGuideTable(boarlock, aggro);
        TheCountersFollowTheEngine();
        TheDefendBranchClearsThePirates(boarlock, aggro);
        TheDiscardSafetyGuardsHold(boarlock, control);
        TheComboPlaysNzothWhenCheap();
        (int[] phases, int games, int unfinished, int deaths) = RealGames(boarlock, aggro, control);
        Console.WriteLine($"PASS league boarlock v2 line policy: the mulligan follows the guide's hsmonk table card by card"
            + $" per opponent kind, the counters read the engine (Boar deaths from the graveyard, N'Zoth at 15 minus the"
            + $" Deathrattle summons), the Ritual waits for the fifth minion and summons the Demon, Dark Pact executes Boars"
            + $" and heals, the aggro branch clears the one-health flood before it spends mana on the combo, the Welding"
            + $" combo only fires when the top-cost card is spendable (fuel, hand, or a usable N'Zoth line), the Wavefinder discards Fuel and never N'Zoth,"
            + $" a full-price N'Zoth is held only while the mana can not pay it, and a payable (or nine-cost) one lands and activates; in {games} real games against greedy"
            + $" ({unfinished} not finished): mulligan {phases[BoarlockLinePolicyV2.PhaseMulligan]},"
            + $" dig {phases[BoarlockLinePolicyV2.PhaseDig]}, defend {phases[BoarlockLinePolicyV2.PhaseDefend]},"
            + $" kill {phases[BoarlockLinePolicyV2.PhaseKill]}, loop {phases[BoarlockLinePolicyV2.PhaseLoop]},"
            + $" setup {phases[BoarlockLinePolicyV2.PhaseSetup]}, combo {phases[BoarlockLinePolicyV2.PhaseCombo]},"
            + $" finish {phases[BoarlockLinePolicyV2.PhaseFinish]} decisions, {deaths} Boar deaths on the line's watch");
    }

    // 把一局推到野猪术（一号玩家）的第 turn 个回合：两边都只出结束回合，挂着的选择随手答一个。手牌要先摆好。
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
                + $" (complete: {game.State == SabberStoneCore.Enums.State.COMPLETE}, player {game.CurrentPlayer.Id} health {(game.CurrentPlayer.Hero?.Health ?? -1)},"
                + $" opponent health {(game.CurrentPlayer.Opponent.Hero?.Health ?? -1)})");
            PlayerTask pass = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN) ?? legal[0];
            Check(game.Process(pass), "the fixture turn passes cleanly");
        }
        Check(game.CurrentPlayer == game.Player1, "the fixture stopped on the boarlock's turn");
    }

    // 断言 1（换牌，指导分支 7）：留牌表 19 张逐张钉（快攻一路、组合技一路、控制一路），再打一局真实换牌对一遍。
    private static void MulliganKeepsTheGuideTable(DeckList boarlock, DeckList aggro)
    {
        foreach ((string cardId, bool aggroKeep, bool comboKeep, bool controlKeep) in new[] {
            (Sheep, true, true, true), (Boar, true, true, true), (Fracking, true, true, true),
            (Tomb, true, true, true), (Nzoth, true, true, true), (Wavefinder, true, true, true), (Coin, true, true, true),
            (Defile, true, false, false), (Domino, true, false, false), (DarkPact, true, false, false),
            (Sentence, false, true, false),
            (Dinomancer, false, false, true), (Fuel, false, false, true), (Hand, false, false, true), (Cave, false, false, true),
            (Finley, false, false, false), (Ritual, false, false, false), (Claw, false, false, false), (Welding, false, false, false),
        })
            Check(BoarlockLinePolicyV2.Keeps(cardId, CardClass.WARRIOR) == aggroKeep
                && BoarlockLinePolicyV2.Keeps(cardId, CardClass.MAGE) == comboKeep
                && BoarlockLinePolicyV2.Keeps(cardId, CardClass.PRIEST) == controlKeep,
                cardId + " is kept exactly when the guide's hsmonk table keeps it");
        var line = new BoarlockLinePolicyV2(new GreedyPolicy(1));
        var greedy = new GreedyPolicy(3);
        var game = Runner.NewGame(new GameSpec(boarlock, aggro, 7, 1));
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
            Check(phase == BoarlockLinePolicyV2.PhaseMulligan && legal.Contains(task) && task is ChooseTask,
                "the mulligan decision is a legal keep list with the mulligan phase");
            var kept = (ChooseTask)task;
            foreach (int id in mulligan.Choice.Choices)
            {
                string card = game.IdEntityDic.TryGetValue(id, out IPlayable dealt) ? dealt.Card.Id : null;
                Check(kept.Choices.Contains(id) == BoarlockLinePolicyV2.Keeps(card, mulligan.Opponent.HeroClass),
                    card + " is kept exactly when the line keeps it in a real mulligan");
            }
            judged++;
            Runner.Act(game, task);
        }
        Check(judged == 1 && game.Step != Step.BEGIN_MULLIGAN, "the boarlock seat judged one mulligan and the game went on");
    }

    // 杀法和引擎一样：标 ToBeDestroyed，走完整的死亡结算。
    private static void Die(Minion minion)
    {
        minion.ToBeDestroyed = true;
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    // 断言 2（计数器与处刑，指导分支 4）：野猪死亡数按己方墓地跟引擎同步；恩佐斯当前费用=15−本局召唤过的亡语
    // 随从数（召唤过的不分生死，历史事实是唯一口径）；黑暗契约点野猪（死 +1 兼回血）；末日仪式的场面闸按引擎
    // 口径（4 只不点、5 只点出恶魔 CS3_002t）；差 1 死时仪式不再等场面，第十只装上 15/3 的剑。
    private static void TheCountersFollowTheEngine()
    {
        var game = LeagueCardsProof.NewGame(true, Boar);
        Controller me = game.Player1;
        var line = new BoarlockLinePolicyV2(new GreedyPolicy(11));
        Check(BoarlockLinePolicyV2.SwordDeaths == 10, "the line aims at ten Boar deaths (the engine's threshold, not retail's seven)");
        Check(BoarlockLinePolicyV2.BoarDeaths(me) == 0 && BoarlockLinePolicyV2.DeathsLeft(me) == 10, "the death counter starts at zero");

        // 恰好六次召唤（还没有死亡）：手牌里的恩佐斯 9 费——这就是线放行的费用线。
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(me, Boar);
        game.DeathProcessingAndAuraUpdate();
        LeagueCardsProof.SetHand(game, me, Nzoth);
        Check(MechanicProof.InHand(me, Nzoth).Cost == 9, "six Deathrattle minions summoned: the hand's N'Zoth costs 9 (15 minus the summons)");

        // 死亡不加召唤：历史里还是六次召唤，费用停在 9（死 ≠ 召唤，实机钉）。
        for (int i = 0; i < 3; i++) Die(me.BoardZone.First(minion => minion.Card.Id == Boar));
        game.DeathProcessingAndAuraUpdate();
        Check(BoarlockLinePolicyV2.BoarDeaths(me) == 3 && BoarlockLinePolicyV2.DeathsLeft(me) == 7, "three dead Boars are counted");
        Check(MechanicProof.InHand(me, Nzoth).Cost == 9, "dying changes nothing: the history still holds six summons");

        // 召唤过的不分生死：再召唤一只、点死它，第七次召唤入账，费用降到 8（读 OldGodRules.DeathrattleSummons）。
        Die(LeagueCardsProof.Summon(me, Boar));
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(me, Nzoth).Cost == 8,
            "the died Boar added its summon: seven summons in the history, 15 minus seven");

        // 黑暗契约点野猪：死 +1 兼回 8 血。
        Minion target = me.BoardZone.First(minion => minion.Card.Id == Boar);
        LeagueCardsProof.SetHand(game, me, DarkPact);
        me.Hero.Damage = 10;
        (PlayerTask pact, int pactPhase) = line.Judge(game, me, me.Options());
        Check(pactPhase == BoarlockLinePolicyV2.PhaseKill && pact.Source?.Card.Id == DarkPact && pact.Target == target,
            "with a Boar on the board the kill phase plays Dark Pact on it (got " + pact.Source?.Card.Id
            + " on " + pact.Target?.Card?.Id + ", phase " + pactPhase + ")");
        Check(game.Process(pact), "the Dark Pact resolves");
        Check(BoarlockLinePolicyV2.BoarDeaths(me) == 5 && me.Hero.Damage == 2,
            "the Boar died (five deaths) and the hero healed 8 (damage 10 to 2)");

        // 末日仪式的场面闸：四只不点（贪心的回合）、五只点出恶魔。
        Die(me.BoardZone.First(minion => minion.Card.Id == Boar));
        Check(BoarlockLinePolicyV2.BoarDeaths(me) == 6 && me.BoardZone.Count == 1, "one Boar on the board, six deaths");
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(me, Boar);
        LeagueCardsProof.SetHand(game, me, Ritual);
        (PlayerTask held, int heldPhase) = line.Judge(game, me, me.Options());
        Check(heldPhase == BoarlockLinePolicyV2.PhaseOrdinary,
            "below five minions the kill phase does not fire the Ritual (phase " + heldPhase + ")");
        LeagueCardsProof.Summon(me, Boar);
        (PlayerTask ritual, int ritualPhase) = line.Judge(game, me, me.Options());
        Check(ritualPhase == BoarlockLinePolicyV2.PhaseKill && ritual.Source?.Card.Id == Ritual && ritual.Target is Minion,
            "with five minions the kill phase fires the Ritual on a Boar (phase " + ritualPhase + ")");
        Check(game.Process(ritual), "the Ritual resolves");
        Check(me.BoardZone.Any(minion => minion.Card.Id == Demon),
            "the destroyed Boar counts toward the five: the 5/5 Demon is summoned");

        // 差 1 死：仪式不再等场面，第十只装上剑。
        while (BoarlockLinePolicyV2.BoarDeaths(me) < 9)
            Die(me.BoardZone.First(minion => minion.Card.Id == Boar));
        Check(BoarlockLinePolicyV2.BoarDeaths(me) == 9 && BoarlockLinePolicyV2.DeathsLeft(me) == 1, "one death from the Sword");
        LeagueCardsProof.SetHand(game, me, Ritual);
        (PlayerTask last, int lastPhase) = line.Judge(game, me, me.Options());
        Check(lastPhase == BoarlockLinePolicyV2.PhaseKill && last.Source?.Card.Id == Ritual,
            "one death from the Sword the Ritual fires regardless of the board (phase " + lastPhase + ")");
        Check(game.Process(last), "the last Ritual resolves");
        Check(BoarlockLinePolicyV2.BoarDeaths(me) == 10 && BoarlockLinePolicyV2.DeathsLeft(me) == 0, "ten Boars are dead");
        Check(me.Hero.Weapon?.Card.Id == Sword && me.Hero.Weapon.AttackDamage == 15 && me.Hero.Weapon.Durability == 3,
            "the tenth death equipped the 15/3 Sword");
    }

    // 断言 3（对快攻防守，指导分支 1）：两只 1 血先按亵渎整板清，然后绵羊/野猪站场，血线压力时黑暗契约回血优先于凑死数；
    // 战士牌表按快攻分类。
    private static void TheDefendBranchClearsThePirates(DeckList boarlock, DeckList aggro)
    {
        var game = Runner.NewGame(new GameSpec(boarlock, aggro, 11, 1));
        Controller me = game.Player1, opp = game.Player2;
        AdvanceToTurn(game, 3);
        Check(BoarlockLinePolicyV2.OpponentKind(me) == BoarlockLinePolicyV2.OppKind.Aggro,
            "the Warrior list is classified as aggro");
        LeagueCardsProof.SetHand(game, me, Defile, Sheep, DarkPact, Boar);
        MechanicProof.Mana(me, 6);
        LeagueCardsProof.Summon(opp, MechanicProof.Wisp);
        LeagueCardsProof.Summon(opp, MechanicProof.Wisp);
        var line = new BoarlockLinePolicyV2(new GreedyPolicy(21));
        List<PlayerTask> legal = Runner.Legal(game);
        (PlayerTask defile, int defendPhase) = line.Judge(game, me, legal);
        Check(defendPhase == BoarlockLinePolicyV2.PhaseDefend && defile.Source?.Card.Id == Defile,
            "two one-health minions: the defend phase clears with Defile (got " + defile.Source?.Card.Id
            + ", phase " + defendPhase + ")");
        Check(game.Process(defile), "the Defile resolves");
        Check(opp.BoardZone.Count == 0, "the one-health flood is cleared");

        (PlayerTask sheep, int sheepPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(sheepPhase == BoarlockLinePolicyV2.PhaseSetup && sheep.Source?.Card.Id == Sheep,
            "after the clear the line plays the Explosive Sheep (got " + sheep.Source?.Card.Id + ", phase " + sheepPhase + ")");
        Check(game.Process(sheep), "the Sheep enters play");
        (PlayerTask boar, int boarPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(boarPhase == BoarlockLinePolicyV2.PhaseSetup && boar.Source?.Card.Id == Boar,
            "then the Boar comes down as death fuel (got " + boar.Source?.Card.Id + ", phase " + boarPhase + ")");
        Check(game.Process(boar), "the Boar enters play");

        me.Hero.Damage = 20;
        Minion boarMinion = me.BoardZone.First(minion => minion.Card.Id == Boar);
        (PlayerTask heal, int healPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(healPhase == BoarlockLinePolicyV2.PhaseDefend && heal.Source?.Card.Id == DarkPact && heal.Target == boarMinion,
            "at 10 health the heal comes before the death count (got " + heal.Source?.Card.Id + " on "
            + heal.Target?.Card?.Id + ", phase " + healPhase + ")");
        Check(game.Process(heal), "the Dark Pact resolves");
        Check(me.Hero.Damage == 12 && BoarlockLinePolicyV2.BoarDeaths(me) == 1,
            "the hero healed to 18 effective and the Boar's death still counted");
    }

    // 断言 4（弃牌安全与清场组合，指导分支 2/6）：恩佐斯在手顶价不安全——焊装被线扣住也被贪心的护栏收走；
    // 顶价是古尔丹之手时焊装弃手清场（全场 6 伤+抽 3）；魔眼秘术师的战吼弃燃料、不弃恩佐斯。
    private static void TheDiscardSafetyGuardsHold(DeckList boarlock, DeckList control)
    {
        var game = Runner.NewGame(new GameSpec(boarlock, control, 13, 1));
        Controller me = game.Player1, opp = game.Player2;
        AdvanceToTurn(game, 4);
        Check(BoarlockLinePolicyV2.OpponentKind(me) == BoarlockLinePolicyV2.OppKind.Control,
            "the Priest list is classified as control");
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(opp, MechanicProof.Wisp);
        var line = new BoarlockLinePolicyV2(new GreedyPolicy(31));

        LeagueCardsProof.SetHand(game, me, Nzoth, Welding, Fuel, Sheep);
        MechanicProof.Mana(me, 10);
        (PlayerTask held, int heldPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(heldPhase == BoarlockLinePolicyV2.PhaseSetup && held.Source?.Card.Id == Sheep,
            "with N'Zoth in hand the top cost is unsafe: the line does not weld, it plays the Sheep (got "
            + held.Source?.Card.Id + ", phase " + heldPhase + ")");

        LeagueCardsProof.SetHand(game, me, Nzoth, Welding);
        MechanicProof.Mana(me, 10);
        (PlayerTask robbed, int robbedPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(robbed.Source?.Card.Id != Welding && robbed.Source?.Card.Id != Nzoth && robbedPhase == BoarlockLinePolicyV2.PhaseOrdinary
            && (robbed.PlayerTaskType == PlayerTaskType.HERO_POWER || robbed.PlayerTaskType == PlayerTaskType.END_TURN),
            "the fallback keeps both the Welding and the full-price N'Zoth away (got " + robbed.Source?.Card.Id
            + ", " + robbed.PlayerTaskType + ", phase " + robbedPhase + ")");

        LeagueCardsProof.SetHand(game, me, Welding, Fuel, Hand);
        MechanicProof.Mana(me, 10);
        (PlayerTask welding, int comboPhase) = line.Judge(game, me, Runner.Legal(game));
        Check(comboPhase == BoarlockLinePolicyV2.PhaseCombo && welding.Source?.Card.Id == Welding,
            "with Hand of Gul'dan on top the Welding combo clears the flood (got " + welding.Source?.Card.Id
            + ", phase " + comboPhase + ")");
        Check(game.Process(welding), "the Welding resolves");
        Check(opp.BoardZone.Count == 0, "the discarded Hand's cost hits every minion: the flood dies");

        LeagueCardsProof.SetHand(game, me, Wavefinder, Fuel, Nzoth);
        MechanicProof.Mana(me, 3);
        (PlayerTask occultist, int wavePhase) = line.Judge(game, me, Runner.Legal(game));
        Check(wavePhase == BoarlockLinePolicyV2.PhaseSetup && occultist.Source?.Card.Id == Wavefinder,
            "the Wavefinder comes down as the taunting discard engine (got " + occultist.Source?.Card.Id
            + ", phase " + wavePhase + ")");
        Check(game.Process(occultist), "the Wavefinder resolves");
        // 弃牌口的选择挂在战吼之后（引擎的待答 TARGET 选择，出牌任务不带目标）：线按弃牌次序挑燃料，绝不弃恩佐斯。
        (PlayerTask discard, int discardPhase) = line.Judge(game, me, me.Options());
        IPlayable discarded = discard is ChooseTask pick && pick.Choices.Count != 0
            && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable chosen) ? chosen : null;
        Check(discardPhase == BoarlockLinePolicyV2.PhaseDig && discarded?.Card.Id == Fuel,
            "the battlecry's discard goes to the Fuel, never the N'Zoth (got " + discarded?.Card.Id
            + ", phase " + discardPhase + ")");
        Check(Runner.Act(game, discard), "the discard choice resolves");
        Check(me.HandZone.Any(card => card.Card.Id == Nzoth), "the N'Zoth stayed in the hand");
    }

    // 断言 5（恩佐斯时机，指导分支 4/5）：付不起（10 费对着 15 费）扣着不下、当回合付得起就下——只认 9 费的闸
    // 会把费用停在 10-15 的局整局等死；召唤六只亡语随从降到 9 费才下，下完当场激活进「召唤」的发现
    // （引擎口径：激活型 Old God，发现一只 5+ 费亡语随从——不是零售的全体亡语复活）。
    private static void TheComboPlaysNzothWhenCheap()
    {
        var heldGame = LeagueCardsProof.NewGame(true, Boar);
        Controller heldSeat = heldGame.Player1;
        var heldLine = new BoarlockLinePolicyV2(new GreedyPolicy(41));
        LeagueCardsProof.SetHand(heldGame, heldSeat, Nzoth);
        MechanicProof.Mana(heldSeat, 10);
        (PlayerTask held, int heldPhase) = heldLine.Judge(heldGame, heldSeat, heldSeat.Options());
        Check(held.Source?.Card.Id != Nzoth && heldPhase == BoarlockLinePolicyV2.PhaseOrdinary,
            "a full-price N'Zoth that costs more than the mana left is held (got " + held.Source?.Card.Id
            + ", phase " + heldPhase + ")");
        MechanicProof.Mana(heldSeat, 15);
        (PlayerTask rescue, int rescuePhase) = heldLine.Judge(heldGame, heldSeat, heldSeat.Options());
        Check(rescuePhase == BoarlockLinePolicyV2.PhaseSetup && rescue.Source?.Card.Id == Nzoth,
            "a payable full-price N'Zoth is played instead of waiting forever on the nine-cost gate (got "
            + rescue.Source?.Card.Id + ", phase " + rescuePhase + ")");

        var game = LeagueCardsProof.NewGame(true, Boar);
        Controller me = game.Player1;
        var line = new BoarlockLinePolicyV2(new GreedyPolicy(43));
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(me, Boar);
        game.DeathProcessingAndAuraUpdate();
        LeagueCardsProof.SetHand(game, me, Nzoth);
        MechanicProof.Mana(me, 9);
        Check(MechanicProof.InHand(me, Nzoth).Cost == 9, "six Deathrattle summons discounted N'Zoth to 9");
        (PlayerTask play, int playPhase) = line.Judge(game, me, me.Options());
        Check(playPhase == BoarlockLinePolicyV2.PhaseSetup && play.Source?.Card.Id == Nzoth,
            "the nine-cost N'Zoth is played (got " + play.Source?.Card.Id + ", phase " + playPhase + ")");
        Check(game.Process(play), "N'Zoth enters play");
        (PlayerTask activate, int loopPhase) = line.Judge(game, me, me.Options());
        Check(loopPhase == BoarlockLinePolicyV2.PhaseLoop && activate.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD
            && activate.Source?.Card.Id == Nzoth,
            "the line activates N'Zoth the turn it lands (phase " + loopPhase + ")");
        Check(game.Process(activate), "the activation resolves");
        (PlayerTask offer, int offerPhase) = line.Judge(game, me, me.Options());
        Check(offerPhase == BoarlockLinePolicyV2.PhaseLoop && offer is ChooseTask,
            "the Call discovery follows the activation (phase " + offerPhase + ")");
    }

    // 断言 6（真实联赛对局冒烟）：对快攻、控制、镜像各两个种子、两个座位，「线名的动作必须合法」在每个决定上；
    // 阶段计数与每局统计照录音策略那样记并查范围。
    private static (int[] Phases, int Games, int Unfinished, int Deaths) RealGames(DeckList boarlock, DeckList aggro, DeckList control)
    {
        var phases = new int[10];
        int games = 0, unfinished = 0, deaths = 0;
        foreach (DeckList other in new[] { aggro, control, boarlock })
            for (int seed = 1; seed <= 2; seed++)
                for (int seat = 1; seat <= 2; seat++)
                {
                    var watching = new Watching(new BoarlockLinePolicyV2(new GreedyPolicy(seed * 5 + seat)), phases);
                    var spec = seat == 1 ? new GameSpec(boarlock, other, seed + 20, seat) : new GameSpec(other, boarlock, seed + 20, seat % 2 + 1);
                    var greedy = new GreedyPolicy(seed * 5 + 3 - seat);
                    GameResult result = Runner.Play(spec, seat == 1 ? watching : greedy, seat == 2 ? watching : greedy, check: true);
                    games++;
                    if (!result.Finished)
                    {
                        unfinished++;
                        Console.WriteLine("  note: " + other.Archetype + " seat " + seat + " not finished: "
                            + (result.Error ?? "-").Split('\n')[0]);
                    }
                    Check(!result.Crashed, "the v2 line plays a whole game without crashing: " + (result.Error ?? "ok"));
                    int[] stats = watching.Stats;
                    Check(stats[0] == 0 || stats[0] <= result.Turns, "N'Zoth's turn is a real turn (" + stats[0] + ")");
                    Check(stats[1] == 0 || stats[1] <= result.Turns, "the first activation turn is a real turn (" + stats[1] + ")");
                    Check(stats[3] == 0 || stats[3] <= result.Turns, "the Sword turn is a real turn (" + stats[3] + ")");
                    Check(stats[2] >= 0 && stats[4] >= 0 && stats[5] >= 0 && stats[7] >= 0,
                        "the counts are never negative (activations " + stats[2] + ", deaths " + stats[4]
                        + ", discarded minions " + stats[5] + ", weldings " + stats[7] + ")");
                    Check(stats[6] is 0 or 1, "the discarded-N'Zoth flag is 0/1 and the line discards N'Zoth only into the resurrection pool (" + stats[6] + ")");
                    deaths += stats[4];
                }
        Check(phases[BoarlockLinePolicyV2.PhaseMulligan] >= 6, $"{phases[BoarlockLinePolicyV2.PhaseMulligan]} mulligan decisions");
        Check(phases[BoarlockLinePolicyV2.PhaseDig] >= 1 && phases[BoarlockLinePolicyV2.PhaseKill] >= 1
            && phases[BoarlockLinePolicyV2.PhaseSetup] >= 1,
            $"the line reaches the dig, the kill and the setup: dig {phases[BoarlockLinePolicyV2.PhaseDig]},"
            + $" kill {phases[BoarlockLinePolicyV2.PhaseKill]}, setup {phases[BoarlockLinePolicyV2.PhaseSetup]}");
        Check(phases[BoarlockLinePolicyV2.PhaseDefend] >= 1 || phases[BoarlockLinePolicyV2.PhaseCombo] >= 1,
            $"an opponent branch is reached in the real games: defend {phases[BoarlockLinePolicyV2.PhaseDefend]},"
            + $" combo {phases[BoarlockLinePolicyV2.PhaseCombo]}");
        Check(deaths >= 1, $"Boars die on the line's watch in the real games ({deaths} deaths)");
        return (phases, games, unfinished, deaths);
    }

    // 线策略加上记账：每个决定它挑的动作必须在合法清单里，按阶段计数，每局的统计照录音策略那样记。
    private sealed class Watching : IPolicy
    {
        private readonly BoarlockLinePolicyV2 _line;
        private readonly int[] _phases;
        public int[] Stats { get; } = new int[SampleWriter.Stats];
        public Watching(BoarlockLinePolicyV2 line, int[] phases) { _line = line; _phases = phases; }
        public string Name => "watching " + _line.Name;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            (PlayerTask task, int phase) = _line.Judge(game, player, legal);
            Proof.Check(task != null && legal.Contains(task), $"the v2 line names a legal action (phase {phase}, turn {game.Turn})");
            _phases[phase]++;
            _line.Watch(game, player, task, Stats);
            return task;
        }
    }
}
