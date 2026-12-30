// 无界空宇（GDB_726）proof：费用随抽/打/灭计数衰减、战吼清场。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 斩星巨刃（GDB_726，引擎文件 Sets/League/GDB_726.cs）：3 费 3/2 的圣骑士稀有武器，
// 「战吼，亡语：在本局对战中，你的圣契牌的法力值消耗减少（1）点。」
// 一张牌一组断言：卡表数值、打出来是 3/2 且圣契减 1、换上第二把时第一把的亡语再减 1、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class InterstellarStarslicerProof
{
    private const string Id = "GDB_726", Enchant = "GDB_726e", Divinity = "GDB_138";

    [GroupProof("card-GDB_726")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        BattlecryAndDeathrattle();
        DurabilityExhaustion();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.DURABILITY] == 2
            && card.Class == CardClass.PALADIN && card.Rarity == Rarity.RARE && card[GameTag.BATTLECRY] == 1 && card[GameTag.DEATHRATTLE] == 1,
            $"Interstellar Starslicer is a 3 mana 3/2 Paladin rare weapon with Battlecry and Deathrattle: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.DURABILITY]}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Text.Contains("Librams cost (1) less this game"),
            $"its enchantment says so: {enchant.Text}");
    }

    // 手里是两把斩星巨刃和一张神性圣契（4 费）。打出第一把：圣契 3 费（战吼）。打出第二把：第一把被换下（亡语），圣契 1 费。
    private static void BattlecryAndDeathrattle()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Id, Divinity);
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(player, Divinity) == 4, "4 mana before");
        MechanicProof.Play(player, First(player, Id));
        var first = player.Hero.Weapon;
        Check(first != null && first.Card.Id == Id && first.AttackDamage == 3 && first.Durability == 2 && player.RemainingMana == 7,
            $"the weapon is 3/2 and 3 Mana Crystals were paid: {first?.AttackDamage}/{first?.Durability}, {player.RemainingMana} left");
        Check(Cost(player, Divinity) == 3, "the Battlecry takes 1 off the Libram: " + Cost(player, Divinity) + " mana");
        MechanicProof.Play(player, First(player, Id));
        Check(first.Zone == player.GraveyardZone && !ReferenceEquals(player.Hero.Weapon, first), "the first weapon was replaced");
        Check(Cost(player, Divinity) == 1,
            $"the second Battlecry and the first weapon's Deathrattle take another 2: {Cost(player, Divinity)} mana");
    }

    // 打出后分两刀把 2 点耐久用完（英雄一回合一刀）：武器进墓地、英雄空手，亡语恰好发一次——
    // 圣契从 4 费到 2 费（战吼 1 + 亡语 1，不是 3 层）；再过一轮死亡结算不多减。
    private static void DurabilityExhaustion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Divinity);
        MechanicProof.Play(player, First(player, Id));
        var weapon = player.Hero.Weapon;
        Check(Cost(player, Divinity) == 3, "the Battlecry takes 1 off the Libram: 3 mana");
        Check(game.Process(SabberStoneCore.Tasks.PlayerTasks.HeroAttackTask.Any(player, foe.Hero)),
            "the first hero attack resolves");
        Check(weapon.Damage == 1 && player.Hero.Weapon == weapon, "the first attack used one durability");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(SabberStoneCore.Tasks.PlayerTasks.HeroAttackTask.Any(player, foe.Hero)),
            "the second hero attack resolves");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Weapon == null && weapon.Zone == player.GraveyardZone,
            "the second attack exhausts the durability and the weapon goes to the graveyard");
        Check(Cost(player, Divinity) == 2,
            $"the deathrattle fires exactly once, the Libram sits at 2 mana: {Cost(player, Divinity)}");
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(player, Divinity) == 2, "another death-processing pass adds nothing");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("starslicer", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Interstellar Starslicer was played in the smoke games");
        Console.WriteLine("  Interstellar Starslicer was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static SabberStoneCore.Model.Entities.IPlayable First(Controller player, string id) =>
        player.HandZone.First(c => c.Card.Id == id);

    private static int Cost(Controller player, string id) => First(player, id).Cost;

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
