using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 野猪术的线在引擎里通不通（负责人 2026-12-13 说的玩法）：弃掉恩佐斯，残暴的恐龙统领死了把它拉回来，恩佐斯的四个技能
// 各用一次、一回合能用两次，「亡语大军」拉回的互不相同，恐龙统领再死一次还能再拉回一个恩佐斯。对照的是负责人的真实对局
// （2026-12-11 的三局、2026-12-08 的第 13 局，记录库里只看卡牌 id 和回合）。量的是现有的行为：断言不成立就是这条线上有问题，
// 记下来在 main 上修；这里只负责把它钉住。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
// 牌：BE_017 恩佐斯（技能 BE_017t3 发现并召唤、BE_017t5 亡语大军、BE_017t6 授予亡语、BE_017t4 触发两次亡语）、
// UNG_830 残暴的恐龙统领、SW_075 艾尔文野猪（死满十只装备 SW_075t 15/3 的剑）、GVG_076 自爆绵羊、
// EX1_556 麦田傀儡、EX1_029 麻风侏儒（后两张是经典牌）。
internal static class LeagueBoarlockLineProof
{
    private const string Nzoth = "BE_017", Dinomancer = "UNG_830", Boar = "SW_075", Sheep = "GVG_076", Golem = "EX1_556", Gnome = "EX1_029", Sword = "SW_075t";
    private const string Call = "BE_017t3", Army = "BE_017t5", Domain = "BE_017t6", Mastery = "BE_017t4";
    private static readonly string[] DeadKinds = { Boar, Sheep, Golem, Gnome, Dinomancer };

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-boarlock-line")]
    internal static void Run()
    {
        DiscardedNzothReturns();
        ArmyResurrectsDifferentKinds();
        CallOffersBigDeathrattles();
        TwoActivationsATurn();
        MasteryTriggersTwice();
        MasteryOnTheDinomancerReturnsTwoNzoths();
        DomainGrantsADeathrattle();
        GrantedDeathrattleFiresTwiceUnderMastery();
        TheLoopReturnsNzothAgain();
        CostFollowsDeathrattleSummons();
        Console.WriteLine("PASS league boarlock line: the discarded N'Zoth comes back through Cruel Dinomancer with its abilities unused,"
            + " Army of N'Zoth resurrects different Deathrattle minions, Call offers Deathrattle minions of 5 or more, an Old God activates"
            + " twice a turn, Mastery triggers a Deathrattle twice, Mastery on a returned Dinomancer returns two fresh N'Zoths, Domain grants"
            + " one and under Mastery it fires twice, a second Dinomancer death returns a second N'Zoth, and the cost follows the summons");
    }

    // 出剑的那条循环（负责人 2026-12-08 第 13 局，第 12 回合）。2026-12-13 量的时候这一组不通过，是引擎里的差距，记在追踪表第 2 节：
    // 操纵的两次触发之间就结算了死亡。两个场景各量各的，一个不成立不挡住另一个，最后一起报。
    [GroupProof("league-boarlock-sword-loop")]
    internal static void SwordLoop()
    {
        var failures = new List<string>();
        foreach (var (name, scenario) in new[] { ("Mastery on the Sheep", (Action)MasteryOnTheSheepBlastsThrice), ("the loop to the Sword", (Action)TheLoopReachesTheSword) })
        {
            try { scenario(); }
            catch (Proof.Failure failure) { failures.Add(name + ": " + failure.Message); Console.WriteLine("  " + name + ": " + failure.Message); }
        }
        Check(failures.Count == 0, string.Join(" / ", failures));
        Console.WriteLine("PASS league boarlock sword loop: Mastery on the Explosive Sheep blasts three times and kills the Dinomancer,"
            + " and eight cycles of Army and Mastery take the Boar deaths to ten and equip the 15/3 Sword");
    }

    // 杀法和引擎一样：标 ToBeDestroyed，走完整的死亡结算。
    private static void Die(Minion minion)
    {
        minion.ToBeDestroyed = true;
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    private static void Discard(Controller player, string id)
    {
        IPlayable card = MechanicProof.InHand(player, id);
        Generic.DiscardBlock(player, card);
    }

    // 用玩家自己的入口激活恩佐斯并选一个技能；要目标的再选目标。
    private static void Use(Game game, Controller player, Minion nzoth, string ability, string target = null)
    {
        var activate = MechanicProof.Find(player, PlayerTaskType.ACTIVATE_OLD_GOD, nzoth);
        Check(activate != null, "activating N'Zoth is a legal action");
        Check(game.Process(activate), "activating N'Zoth is accepted");
        IPlayable chosen = MechanicProof.Answer(game, player, option => option.Card.Id == ability);
        Check(chosen.Card.Id == ability, ability + " is among the abilities offered");
        if (target != null)
        {
            Check(MechanicProof.PendingOptions(game, player) > 0, ability + " asks for a target");
            IPlayable aimed = MechanicProof.Answer(game, player, option => option is Minion minion && minion.Card.Id == target);
            Check(aimed.Card.Id == target, target + " is among the targets offered");
        }
    }

    // 弃掉的恩佐斯：恐龙统领死了，亡语「随机召唤一个你在本局对战中弃掉的随从」把它拉回来，是个新的 5/7，四个技能都没用过。
    private static void DiscardedNzothReturns()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Nzoth);
        int discarded = MechanicProof.InHand(player, Nzoth).Id;
        Discard(player, Nzoth);
        Check(player.DiscardedEntities.Contains(discarded), "the discarded N'Zoth is among the cards discarded this game");

        Die(LeagueCardsProof.Summon(player, Dinomancer));
        var back = player.BoardZone.SingleOrDefault(minion => minion.Card.Id == Nzoth);
        Check(back != null, "Cruel Dinomancer's Deathrattle brings the discarded N'Zoth back");
        Check(back.Id != discarded && back.AttackDamage == 5 && back.Health == 7, "it comes back as a new 5/7");
        Check(OldGodRules.UsedAbilities(back) == 0, "the returned N'Zoth has its abilities unused");
        Check(MechanicProof.Find(player, PlayerTaskType.ACTIVATE_OLD_GOD, back) != null, "the returned N'Zoth can be activated");

        // 恐龙统领死的时候什么都没弃过：什么也不召唤。
        var quiet = LeagueCardsProof.NewGame(true, Nzoth);
        Die(LeagueCardsProof.Summon(quiet.Player1, Dinomancer));
        Check(quiet.Player1.BoardZone.Count == 0, "with nothing discarded the Dinomancer's Deathrattle summons nothing");
    }

    // 死过的亡语随从有五种（野猪三只、绵羊两只、麦田傀儡、麻风侏儒、恐龙统领）：亡语大军拉回四个，互不相同，都是死过的那几种。
    private static void ArmyResurrectsDifferentKinds()
    {
        var game = LeagueCardsProof.NewGame(true, Boar);
        var player = game.Player1;
        foreach (string id in new[] { Boar, Boar, Boar, Golem, Sheep, Sheep, Gnome, Dinomancer })
            Die(LeagueCardsProof.Summon(player, id));
        Check(player.BoardZone.Count == 0, "the board is empty after the deaths settle");

        var nzoth = LeagueCardsProof.Summon(player, Nzoth);
        Use(game, player, nzoth, Army);
        var raised = player.BoardZone.Where(minion => minion.Id != nzoth.Id).Select(minion => minion.Card.Id).ToList();
        Console.WriteLine("  Army of N'Zoth raised: " + string.Join(", ", raised));
        Check(raised.Count == 4, "Army of N'Zoth resurrects four Deathrattle minions");
        Check(raised.Distinct().Count() == raised.Count, "the four are different from one another");
        Check(raised.All(DeadKinds.Contains), "each is a kind of Deathrattle minion that died");
        Check(OldGodRules.UsedAbilities(nzoth) == (1 << 1), "Army of N'Zoth is used up on that N'Zoth");
    }

    // 「发现并召唤」给的三个选项都是费用不低于 5 的亡语随从；选中的那个进战场。
    private static void CallOffersBigDeathrattles()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var player = game.Player1;
        var nzoth = LeagueCardsProof.Summon(player, Nzoth);
        var activate = MechanicProof.Find(player, PlayerTaskType.ACTIVATE_OLD_GOD, nzoth);
        Check(activate != null && game.Process(activate), "activating N'Zoth is accepted");
        MechanicProof.Answer(game, player, option => option.Card.Id == Call);
        var pending = game.GetPendingDecisions().First(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options);
        var offers = pending.Options.Select(option => (IPlayable)game.IdEntityDic[option.EntityId]).ToList();
        Console.WriteLine("  Call of N'Zoth offered: " + string.Join(", ", offers.Select(offer => offer.Card.Id)));
        Check(offers.Count == 3, "Call of N'Zoth offers three minions");
        Check(offers.All(offer => offer.Card.Type == CardType.MINION && offer.Card.Deathrattle && offer.Card.Cost >= 5),
            "every offer is a Deathrattle minion that costs 5 or more");
        IPlayable picked = MechanicProof.Answer(game, player, null);
        Check(player.BoardZone.Any(minion => minion.Card.Id == picked.Card.Id && minion.Id != nzoth.Id), "the chosen one is summoned");
    }

    // 一回合激活两次（真实对局 2026-12-11 第 6 局，第 11 回合：同一个恩佐斯先亡语大军、再操纵）：第一次激活算一次额外的攻击，
    // 第二次之后这一回合就不能再激活；四个技能各用一次。技能没用完时它不攻击，用完之后的下一回合才攻击：后一半真实对局里
    // 没出现过，钉的是引擎现有的规则。
    private static void TwoActivationsATurn()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var player = game.Player1;
        var nzoth = LeagueCardsProof.Summon(player, Nzoth);
        var boar = LeagueCardsProof.Summon(player, Boar);
        LeagueCardsProof.Summon(game.Player2, MechanicProof.Ogre);
        Check(MechanicProof.Finds(player, PlayerTaskType.MINION_ATTACK, nzoth).Length == 0, "an Old God with abilities left does not attack");
        Use(game, player, nzoth, Army);
        Check(MechanicProof.Find(player, PlayerTaskType.ACTIVATE_OLD_GOD, nzoth) != null, "a second activation in the same turn is offered");
        Use(game, player, nzoth, Mastery, Boar);
        Check(MechanicProof.Find(player, PlayerTaskType.ACTIVATE_OLD_GOD, nzoth) == null, "a third activation in the same turn is not offered");
        Check(OldGodRules.UsedAbilities(nzoth) == ((1 << 1) | (1 << 3)), "Army and Mastery are used up on it");

        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Use(game, player, nzoth, Call);
        MechanicProof.Answer(game, player);
        Use(game, player, nzoth, Domain, Boar);
        Check(OldGodRules.UsedAbilities(nzoth) == 15, "the next turn the other two abilities are used, each once");
        Check(MechanicProof.Finds(player, PlayerTaskType.MINION_ATTACK, nzoth).Length == 0, "both of that turn's activations are spent: it does not attack that turn");

        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(MechanicProof.Finds(player, PlayerTaskType.MINION_ATTACK, nzoth).Length != 0, "the turn after, with every ability used, it attacks");
    }

    // 「触发两次亡语」打在恐龙统领身上：它不死，亡语跑两次，每次随机拉一个弃掉的随从。弃掉两张绵羊，拉回来的就是两只绵羊
    // （两次各自随机，可以相同）；弃掉一只野猪和一只绵羊，拉回来的两个都在这两种里。
    private static void MasteryTriggersTwice()
    {
        foreach (var (discarded, allowed) in new[] { (new[] { Sheep, Sheep }, new[] { Sheep }), (new[] { Boar, Sheep }, new[] { Boar, Sheep }) })
        {
            var game = LeagueCardsProof.NewGame(true, Nzoth);
            var player = game.Player1;
            foreach (string id in discarded)
            {
                LeagueCardsProof.SetHand(game, player, id);
                Discard(player, id);
            }
            var nzoth = LeagueCardsProof.Summon(player, Nzoth);
            var dinomancer = LeagueCardsProof.Summon(player, Dinomancer);
            Use(game, player, nzoth, Mastery, Dinomancer);
            Check(dinomancer.Zone == player.BoardZone && !dinomancer.IsDead, "the Dinomancer is still on the board");
            var raised = player.BoardZone.Where(minion => minion.Id != nzoth.Id && minion.Id != dinomancer.Id).Select(minion => minion.Card.Id).ToList();
            Check(raised.Count == 2, "its Deathrattle ran twice: two minions came in");
            Check(raised.All(allowed.Contains), "each is a minion discarded this game");
        }
    }

    // 真实对局（2026-12-11 第 6 局，第 11 回合）：本局只弃过恩佐斯这一张随从，死过的亡语随从只有野猪和恐龙统领。
    // 恐龙统领死了拉回恩佐斯；恩佐斯先用亡语大军拉回野猪和恐龙统领，再用操纵打恐龙统领：亡语跑两次，拉回两个没用过技能的恩佐斯。
    private static void MasteryOnTheDinomancerReturnsTwoNzoths()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Nzoth);
        Discard(player, Nzoth);
        Die(LeagueCardsProof.Summon(player, Boar));
        Die(LeagueCardsProof.Summon(player, Dinomancer));
        var first = player.BoardZone.Single(minion => minion.Card.Id == Nzoth);
        Use(game, player, first, Army);
        var raised = player.BoardZone.Where(minion => minion.Id != first.Id).Select(minion => minion.Card.Id).ToList();
        Console.WriteLine("  Army of N'Zoth raised: " + string.Join(", ", raised));
        Check(raised.Count == 2 && raised.Contains(Boar) && raised.Contains(Dinomancer), "Army brings the Boar and the Dinomancer back");
        Use(game, player, first, Mastery, Dinomancer);
        var nzoths = player.BoardZone.Where(minion => minion.Card.Id == Nzoth).ToList();
        Check(nzoths.Count == 3, "Mastery on the returned Dinomancer returns two more N'Zoths");
        Check(nzoths.Where(minion => minion.Id != first.Id).All(minion => OldGodRules.UsedAbilities(minion) == 0), "both are fresh");
    }

    // 「授予亡语」打在另一个友方随从身上：它得到「亡语：对所有敌方随从造成 2 点伤害」，死了才触发。
    private static void DomainGrantsADeathrattle()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var player = game.Player1;
        var nzoth = LeagueCardsProof.Summon(player, Nzoth);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        var enemy = LeagueCardsProof.Summon(game.Player2, MechanicProof.Ogre);
        Check(!wisp.HasDeathrattle, "the Wisp has no Deathrattle before");
        Use(game, player, nzoth, Domain, MechanicProof.Wisp);
        Check(wisp.HasDeathrattle, "Domain of N'Zoth gives the Wisp a Deathrattle");
        Die(wisp);
        Check(enemy.Health == enemy.Card.Health - 2, "the granted Deathrattle deals 2 damage to the enemy minion when the Wisp dies");
    }

    // 真实对局（2026-12-11 第 6 局，第 11 回合）：领域先给一个友方随从加上亡语，操纵再打在它身上，加上的亡语跟着触发两次。
    private static void GrantedDeathrattleFiresTwiceUnderMastery()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var player = game.Player1;
        var nzoth = LeagueCardsProof.Summon(player, Nzoth);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        var enemy = LeagueCardsProof.Summon(game.Player2, MechanicProof.Ogre);
        Use(game, player, nzoth, Domain, MechanicProof.Wisp);
        Use(game, player, nzoth, Mastery, MechanicProof.Wisp);
        Check(wisp.Zone == player.BoardZone, "the Wisp is still on the board");
        Check(enemy.Health == enemy.Card.Health - 4, "the granted Deathrattle fires twice: the enemy minion takes 4 damage");
    }

    // 循环：弃掉的恩佐斯被恐龙统领拉回来，恩佐斯用亡语大军把恐龙统领拉回来，恐龙统领再死，又拉回一个恩佐斯（新的，技能没用过）。
    private static void TheLoopReturnsNzothAgain()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Nzoth);
        Discard(player, Nzoth);
        Die(LeagueCardsProof.Summon(player, Dinomancer));
        var first = player.BoardZone.Single(minion => minion.Card.Id == Nzoth);
        Use(game, player, first, Army);
        var dinomancer = player.BoardZone.SingleOrDefault(minion => minion.Card.Id == Dinomancer);
        Check(dinomancer != null, "Army of N'Zoth brings the dead Dinomancer back");
        Die(dinomancer);
        var nzoths = player.BoardZone.Where(minion => minion.Card.Id == Nzoth).ToList();
        Check(nzoths.Count == 2 && nzoths.Any(minion => minion.Id != first.Id), "the Dinomancer's second death returns a second N'Zoth");
        Check(nzoths.Where(minion => minion.Id != first.Id).All(minion => OldGodRules.UsedAbilities(minion) == 0), "the second N'Zoth has its abilities unused");
    }

    // 恩佐斯的费用跟着本局召唤过的亡语随从走：手里 15 费，召唤三个亡语随从后 12 费，召唤不是亡语的随从不减。
    private static void CostFollowsDeathrattleSummons()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Nzoth);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Nzoth).Cost == 15, "N'Zoth costs 15 with nothing summoned");
        foreach (string id in new[] { Boar, Boar, Sheep })
            LeagueCardsProof.Summon(player, id);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Nzoth).Cost == 12, "three Deathrattle minions summoned: it costs 12");
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Nzoth).Cost == 12, "a minion without a Deathrattle changes nothing");
    }

    // 真实对局（2026-12-11 第 3 局，第 11 回合）：操纵打在自爆绵羊身上。操纵的两次触发先做完，然后才结算死亡：绵羊被自己
    // 第一下炸死，它的亡语再触发一次，一共三下。恩佐斯和 5/5 的恐龙统领各受 6 点：恐龙统领死了，亡语拉回一个恩佐斯。
    private static void MasteryOnTheSheepBlastsThrice()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Nzoth);
        Discard(player, Nzoth);
        var nzoth = LeagueCardsProof.Summon(player, Nzoth);
        var sheep = LeagueCardsProof.Summon(player, Sheep);
        var boar = LeagueCardsProof.Summon(player, Boar);
        var dinomancer = LeagueCardsProof.Summon(player, Dinomancer);
        var enemy = LeagueCardsProof.Summon(game.Player2, MechanicProof.Ogre);
        Use(game, player, nzoth, Mastery, Sheep);
        int nzoths = player.BoardZone.Count(minion => minion.Card.Id == Nzoth);
        Console.WriteLine($"  Mastery on the Sheep: N'Zoth {nzoth.AttackDamage}/{nzoth.Health}, the Dinomancer"
            + (dinomancer.Zone == player.BoardZone ? $" at {dinomancer.Health} health" : " dead") + $", the enemy Ogre {enemy.Health}/{enemy.Card.Health},"
            + $" N'Zoths on board {nzoths}");
        Check(nzoth.Health == 1, "N'Zoth takes 6 damage from three blasts: 5/1");
        Check(sheep.Zone != player.BoardZone, "the Sheep is dead");
        Check(boar.Zone != player.BoardZone, "the Boar is dead");
        Check(dinomancer.Zone != player.BoardZone, "the 5/5 Dinomancer dies to three blasts");
        Check(enemy.Health == enemy.Card.Health - 6, "the enemy minion takes 6 damage");
        Check(nzoths == 2, "the Dinomancer's Deathrattle brings a second N'Zoth");
    }

    // 出剑（负责人 2026-12-08 第 13 局，第 12 回合）：本局只弃过恩佐斯这一张随从，恐龙统领每死一次就拉回一个没用过技能的恩佐斯。
    // 每一轮：亡语大军拉回恐龙统领、绵羊、野猪，操纵打在绵羊上，三下把它们全炸死（野猪的死 +1），恐龙统领的亡语再拉回一个恩佐斯。
    // 循环前死过两只野猪和一只绵羊：八轮之后第十只野猪死掉，野猪的亡语装上 15/3 的剑。
    private static void TheLoopReachesTheSword()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Nzoth);
        Discard(player, Nzoth);
        foreach (string id in new[] { Boar, Boar, Sheep })
            Die(LeagueCardsProof.Summon(player, id));
        Die(LeagueCardsProof.Summon(player, Dinomancer));
        int cycles = 0;
        while (player.Hero.Weapon == null && cycles < 12)
        {
            var fresh = player.BoardZone.FirstOrDefault(minion => minion.Card.Id == Nzoth && OldGodRules.UsedAbilities(minion) == 0);
            if (fresh == null) break;
            Use(game, player, fresh, Army);
            Use(game, player, fresh, Mastery, Sheep);
            cycles++;
            Console.WriteLine($"  cycle {cycles}: board {string.Join(", ", player.BoardZone.Select(minion => $"{minion.Card.Id} {minion.AttackDamage}/{minion.Health}"))}");
        }
        Console.WriteLine($"  the loop ran {cycles} cycles; weapon: {(player.Hero.Weapon == null ? "none" : player.Hero.Weapon.Card.Id)}");
        Check(cycles == 8, $"eight cycles take the Boar deaths from two to ten (the loop stopped after {cycles})");
        Check(player.Hero.Weapon?.Card.Id == Sword, "the tenth Boar death equips the Sword of a Thousand Truths");
        Check(player.Hero.Weapon.AttackDamage == 15 && player.Hero.Weapon.Durability == 3, "the Sword is 15/3");
    }
}
