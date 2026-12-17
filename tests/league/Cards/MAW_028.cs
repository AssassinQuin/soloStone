using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 渊誓者法警（MAW_028，引擎文件 Sets/League/MAW_028.cs）：5 费 4/4 的战士随从，嘲讽，
// 「战吼：如果你的护甲值大于或等于4点，获得+4/+4。」
// 断言：卡表数值与嘲讽/战吼标签、护甲 3 点战吼不触发（4/4）、护甲 4 点战吼触发（8/8）、嘲讽在场上生效、冒烟。
internal static class MAW_028Proof
{
    private const string Id = "MAW_028";

    [GroupProof("card-MAW_028")]
    internal static void Run()
    {
        Registered();
        Numbers();
        ThreeArmorIsNotEnough();
        FourArmorGrantsTheBuff();
        Smoke();
    }

    private static void Registered() => MechanicProof.Registered(Id);

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 4
            && card[GameTag.HEALTH] == 4 && card.Class == CardClass.WARRIOR && card[GameTag.TAUNT] == 1
            && card[GameTag.BATTLECRY] == 1,
            $"Mawsworn Bailiff is a 5 mana 4/4 Warrior with Taunt and a Battlecry: {card.Cost}, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void ThreeArmorIsNotEnough()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Armor(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        var bailiff = player.BoardZone[0];
        Check(bailiff.AttackDamage == 4 && bailiff.Health == 4,
            $"3 Armor is below the threshold, no buff: {bailiff.AttackDamage}/{bailiff.Health}");
        Check(bailiff.HasTaunt, "Taunt works on the board");
    }

    private static void FourArmorGrantsTheBuff()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Armor(player, 4);
        Check(player.Hero.Armor == 4, "the hero holds exactly 4 Armor");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        var bailiff = player.BoardZone[0];
        Check(bailiff.AttackDamage == 8 && bailiff.Health == 8,
            $"4 Armor grants +4/+4: {bailiff.AttackDamage}/{bailiff.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("mawsworn-bailiff", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Console.WriteLine("  Mawsworn Bailiff was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
