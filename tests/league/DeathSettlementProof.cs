using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 死亡结算的两案（重演恢复线 F 类残差的引擎侧定案；本 proof 先红后绿）：
// 1) 同时死亡的召唤落位：死亡创建按出手顺序逐具尸体离场，每具尸体在「自己离场那一刻」按补位后的棋盘记格子；
//    亡语召唤按记住的格子落位，不管触发之间棋盘怎么变。出处：Hearthstone Wiki 的 Advanced rulebook
//    § Where do Minions summoned by Deathrattles spawn? 第 2、3 条：
//    「the n-th played minion ignores the first to (n-1)-th played minions when counting its new position」、
//    「the remembered board position is used without modification」。
// 2) 附魔授予的亡语随死亡进亡语批：智慧圣契（BT_025）给随从挂的 BT_025e 带「亡语：加一张智慧圣契进手牌」，
//    被附魔的随从单独死、和别的随从同时死，都要触发。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DeathSettlementProof
{
    private const string Egg = "FP1_007";       // 蛛魔之卵（FP1_007，0/2，亡语：召唤一个 4/4 的蛛魔）
    private const string Nerubian = "FP1_007t"; // 蛛魔（FP1_007t，4/4）
    private const string Belcher = "FP1_012";   // 淤泥喷射者（FP1_012，嘲讽，亡语：召唤一个 1/2 嘲讽的泥浆怪）
    private const string Slime = "FP1_012t";    // 泥浆怪（FP1_012t，1/2 嘲讽）
    private const string Libram = "BT_025";     // 智慧圣契（BT_025，挂附魔 BT_025e：+1/+1 与亡语「加一张智慧圣契进手牌」）

    [GroupProof("death-settlement")]
    internal static void Run()
    {
        SummonsLandAtRememberedSlots();
        SurvivorToTheRightKeepsTheSameSlots();
        SingleDeathKeepsItsOwnSlot();
        GrantedDeathrattleFiresAlone();
        GrantedDeathrattleFiresInTheBatch();
    }

    // 同时死两具：蛋先召唤（出手顺序在前、站 0 号位），淤泥喷射者后召唤（站 1 号位）。
    // 零售：蛋离场时记 0；淤泥在蛋已离场后离场，补位后也记 0；亡语按出手顺序解，蛛魔落 0、泥浆再落 0 把蛛魔顶到右边
    // → [泥浆怪, 蛛魔]。旧实现把两具尸体的格子都在离场前记死（淤泥记 1）→ [蛛魔, 泥浆怪]，与零售相反。
    private static void SummonsLandAtRememberedSlots()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var egg = LeagueCardsProof.Summon(player, Egg);
        var belcher = LeagueCardsProof.Summon(player, Belcher);
        Check(player.BoardZone.Select(m => m.Card.Id).SequenceEqual(new[] { Egg, Belcher }),
            "board is egg then belcher: " + string.Join(", ", player.BoardZone.Select(m => m.Card.Id)));
        // 同一批死：两次伤害只结算一次（MechanicProof.Damage 每次都结算，分批了，所以这里直接打）。
        var wound = Entity.FromCard(player, Cards.FromId(MechanicProof.Wisp));
        egg.TakeDamage(wound, 2);
        belcher.TakeDamage(wound, belcher.Health);
        game.DeathProcessingAndAuraUpdate();

        var board = player.BoardZone.Select(m => m.Card.Id).ToArray();
        Check(board.SequenceEqual(new[] { Slime, Nerubian }),
            "simultaneous deaths summon at the remembered slots, slime first: " + string.Join(", ", board));
        Console.WriteLine("  simultaneous deaths -> " + string.Join(", ", board));
    }

    // 同上，右边多一只活着的野猪：两具尸体记住的格子不变（0、0），野猪被顶到最右 → [泥浆怪, 蛛魔, 野猪]。
    private static void SurvivorToTheRightKeepsTheSameSlots()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var egg = LeagueCardsProof.Summon(player, Egg);
        var belcher = LeagueCardsProof.Summon(player, Belcher);
        var boar = LeagueCardsProof.Summon(player, MechanicProof.Boar);
        var wound = Entity.FromCard(player, Cards.FromId(MechanicProof.Wisp));
        egg.TakeDamage(wound, 2);
        belcher.TakeDamage(wound, belcher.Health);
        game.DeathProcessingAndAuraUpdate();

        var board = player.BoardZone.Select(m => m.Card.Id).ToArray();
        Check(board.SequenceEqual(new[] { Slime, Nerubian, MechanicProof.Boar }),
            "survivor stays right of both summons: " + string.Join(", ", board));
        Console.WriteLine("  with a survivor -> " + string.Join(", ", board));
    }

    // 对照：单独死一具时记住的还是离场前的格子（淤泥站在 1 号位，泥浆落 1 号位，不顶开左边的野猪）。
    private static void SingleDeathKeepsItsOwnSlot()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Boar);
        var belcher = LeagueCardsProof.Summon(player, Belcher);
        MechanicProof.Damage(game, belcher, belcher.Health);
        var board = player.BoardZone.Select(m => m.Card.Id).ToArray();
        Check(board.SequenceEqual(new[] { MechanicProof.Boar, Slime }),
            "a lone death summons in its own slot: " + string.Join(", ", board));
        Console.WriteLine("  lone death -> " + string.Join(", ", board));
    }

    // 附魔授予的亡语（案 2）：智慧圣契挂上野猪，野猪单独死，手牌里要有一张智慧圣契。
    private static void GrantedDeathrattleFiresAlone()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Libram);
        var boar = LeagueCardsProof.Summon(player, MechanicProof.Boar);
        MechanicProof.Play(player, MechanicProof.InHand(player, Libram), boar);
        Check(boar.AppliedEnchantments.Any(e => e.Card.Id == "BT_025e"), "the libram enchantment is on the boar");
        Check(MechanicProof.Hand(player).SequenceEqual(Array.Empty<string>()), "hand is empty while the boar lives");
        MechanicProof.Damage(game, boar, 2);
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Libram }),
            "the granted deathrattle adds a libram on a lone death: " + string.Join(", ", MechanicProof.Hand(player)));
    }

    // 附魔授予的亡语混进同时死亡的批：被附魔的野猪和蛛魔同时死，蛛魔的亡语照常召唤，智慧圣契也照常进手牌。
    private static void GrantedDeathrattleFiresInTheBatch()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Libram);
        var boar = LeagueCardsProof.Summon(player, MechanicProof.Boar);
        MechanicProof.Play(player, MechanicProof.InHand(player, Libram), boar);
        var egg = LeagueCardsProof.Summon(player, Egg);
        var wound = Entity.FromCard(player, Cards.FromId(MechanicProof.Wisp));
        boar.TakeDamage(wound, 2);
        egg.TakeDamage(wound, 2);
        game.DeathProcessingAndAuraUpdate();

        var board = player.BoardZone.Select(m => m.Card.Id).ToArray();
        Check(board.SequenceEqual(new[] { Nerubian }),
            "the egg's deathrattle summons in the batch: " + string.Join(", ", board));
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Libram }),
            "the granted deathrattle fires in the batch: " + string.Join(", ", MechanicProof.Hand(player)));
        Console.WriteLine("  granted deathrattle in a batch -> board " + string.Join(", ", board)
            + ", hand " + string.Join(", ", MechanicProof.Hand(player)));
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
}
