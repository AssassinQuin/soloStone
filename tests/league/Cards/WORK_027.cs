using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 梦想策划师杰弗里斯（WORK_027，引擎文件 Sets/League/WORK_027.cs）：3 费 3/2 的中立传说随从，元素，
// 「战吼：选择一条旅行路线，从中获取两张可能会表现完美的卡牌。」
// 一张牌一组断言：卡表数值（本体和三条路线）、三条路线的池完整（照卡页各列，21/19/19 张，每张都能从卡表取到）、
// 选每条路线各给两张该池的牌进手牌、手牌满时多给的烧掉、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WORK_027Proof
{
    private const string Id = "WORK_027", Modest = "WORK_027t1", Extravagant = "WORK_027t2", Hectic = "WORK_027t3";

    // 池的独立抄本（照卡页的三列，和引擎文件里的数组同源；改动两边要一起改）：
    private static readonly HashSet<string> ModestPool = new HashSet<string> {
        "EX1_066", "EX1_619", "EX1_622", "CS2_093", "CS2_026", "EX1_246", "CS1_112", "EX1_259", "EX1_334",
        "CS2_012", "EX1_626", "CS2_022", "EX1_197", "EX1_303", "EX1_309", "EX1_407", "NEW1_007", "CS2_028",
        "NEW1_004", "CS2_032", "EX1_312" };
    private static readonly HashSet<string> ExtravagantPool = new HashSet<string> {
        "EX1_144", "EX1_295", "EX1_250", "EX1_164", "CS2_077", "EX1_110", "EX1_354", "EX1_016", "NEW1_008",
        "EX1_559", "EX1_411", "EX1_198", "EX1_573", "EX1_323", "EX1_298", "EX1_383", "CS1_113", "EX1_572",
        "EX1_105" };
    private static readonly HashSet<string> HecticPool = new HashSet<string> {
        "EX1_238", "EX1_308", "EX1_124", "CS2_024", "DS1_233", "CS2_045", "CS2_039", "EX1_241", "CS2_011",
        "CS2_029", "EX1_408", "CS2_046", "EX1_567", "EX1_116", "EX1_384", "NEW1_010", "EX1_414", "EX1_543",
        "EX1_279" };

    [GroupProof("card-WORK_027")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Modest, Extravagant, Hectic);
        Numbers();
        PoolsComplete();
        ChooseATour(Modest, ModestPool, "Modest");
        ChooseATour(Extravagant, ExtravagantPool, "Extravagant");
        ChooseATour(Hectic, HecticPool, "Hectic");
        FullHandBurns();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 2
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY
            && (Race)card[GameTag.CARDRACE] == Race.ELEMENTAL && card[GameTag.BATTLECRY] == 1,
            $"Dreamplanner Zephrys is a 3 mana 3/2 neutral Legendary Elemental with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        foreach (string tour in new[] { Modest, Extravagant, Hectic })
        {
            var token = Cards.FromId(tour);
            Check(token.Type == CardType.SPELL && !token.Collectible && token.Cost == 0,
                $"{tour} is a 0 mana uncollectible spell: {token.Cost} mana");
        }
    }

    // 三条路线的池完整：每张都能从卡表取到（缺了会抛），张数 21/19/19。
    private static void PoolsComplete()
    {
        foreach (var pool in new[] { ModestPool, ExtravagantPool, HecticPool })
        {
            int loaded = 0;
            foreach (string id in pool)
            {
                Check(Cards.FromId(id) != null, $"pool member {id} exists in the card table");
                loaded++;
            }
            Check(loaded == pool.Count, $"pool of {loaded} members is fully loadable");
        }
        Check(ModestPool.Count == 21 && ExtravagantPool.Count == 19 && HecticPool.Count == 19,
            $"pool sizes are 21/19/19: {ModestPool.Count}/{ExtravagantPool.Count}/{HecticPool.Count}");
    }

    // 选一条路线：手牌里多出正好两张，都在这条路线的池里（随机取，不钉哪一张）。
    private static void ChooseATour(string tour, HashSet<string> pool, string label)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == 3, "the battlecry offers three tours");
        MechanicProof.Answer(game, player, p => p.Card.Id == tour);
        Check(MechanicProof.PendingOptions(game, player) == 0, "the choice is answered");
        var gained = player.HandZone.Select(p => p.Card.Id).ToList();
        Check(gained.Count == 2 && gained.All(pool.Contains),
            $"the {label} tour gives two cards of its pool: {string.Join(", ", gained)}");
    }

    // 手牌满（九张在手、打出后剩九张）：两张里放得下一张、另一张烧掉，手牌不超过十张。
    private static void FullHandBurns()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Enumerable.Repeat(MechanicProof.Wisp, 9).Prepend(Id).ToArray());
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == 9, "nine cards remain after the play");
        MechanicProof.Answer(game, player, p => p.Card.Id == Modest);
        Check(player.HandZone.Count == 10 && player.GraveyardZone.Count >= 1,
            $"a full hand keeps ten cards, the extra card is burnt: {player.HandZone.Count}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("dreamplanner-zephrys", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Dreamplanner Zephrys was played in the smoke games");
        Console.WriteLine("  Dreamplanner Zephrys was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
