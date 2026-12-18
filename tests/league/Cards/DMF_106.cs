using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 隐秘咒术师（DMF_106，引擎文件 Sets/League/DMF_106.cs）：4 费 4/4 的法师史诗随从，
// 「战吼：如果你控制一个奥秘，便召唤一个本随从的复制。」
// 一张牌一组断言：卡表数值、没奥秘时不复制、有奥秘时召唤一个复制（复制不带战吼：一共两只）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DMF_106Proof
{
    private const string Id = "DMF_106";
    // 奥秘区的奥秘：寒冰屏障 EX1_295（法师奥秘，卡表里带 SECRET 标签；只看奥秘区的数目，不点亮它的触发）。
    private const string Secret = "EX1_295";

    [GroupProof("card-DMF_106")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        NoSecretNoCopy();
        WithSecretCopy();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 4 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.MAGE && card.Rarity == Rarity.EPIC && card[GameTag.BATTLECRY] == 1,
            $"Occult Conjurer is a 4 mana 4/4 Mage Epic with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 奥秘区是空的：打出时只召唤本体，没有复制。
    private static void NoSecretNoCopy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(player.SecretZone.IsEmpty, "no Secret is controlled");
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id,
            $"without a Secret only the Occult Conjurer itself is summoned: {Board(player)}");
    }

    // 控制一个奥秘：打出时本体右边多出一只复制（4/4），一共两只——复制是召唤进场，不带战吼。
    private static void WithSecretCopy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        player.SecretZone.Add((Spell)Entity.FromCard(player, Cards.FromId(Secret)));
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(player.SecretZone.Count == 1, "a Secret is controlled");
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 2 && player.BoardZone.All(m => m.Card.Id == Id),
            $"with a Secret a copy of this is summoned: {Board(player)}");
        var copy = player.BoardZone[1];
        Check(copy.AttackDamage == 4 && copy.Health == 4 && !ReferenceEquals(copy, player.BoardZone[0]),
            $"the copy is a fresh 4/4: {copy.AttackDamage}/{copy.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("occult-conjurer", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Occult Conjurer was played in the smoke games");
        Console.WriteLine("  Occult Conjurer was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
