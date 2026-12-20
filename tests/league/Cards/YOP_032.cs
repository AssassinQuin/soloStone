using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 护甲商贩（YOP_032，引擎文件 Sets/League/YOP_032.cs）：1 费 1/3 的中立稀有随从，「战吼：使每个英雄获得
// 4点护甲值。」一组断言：卡表数值、战吼让两个英雄各得 4 点甲、已有护甲时再叠 4 点、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ArmorVendorProof
{
    private const string Id = "YOP_032";

    [GroupProof("card-YOP_032")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        BothHeroesGainFourArmor();
        ArmorStacksOnExistingArmor();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 1 && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && card[GameTag.BATTLECRY] == 1,
            $"Armor Vendor is a 1 mana 1/3 neutral rare with a battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Give 4 Armor to each hero"), $"its text: {text}");
    }

    // 战吼：我和对手的英雄各得正好 4 点护甲。
    private static void BothHeroesGainFourArmor()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        int myBefore = player.Hero.Armor, foeBefore = foe.Hero.Armor;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Armor == myBefore + 4, $"my hero gained exactly 4 Armor: {myBefore} -> {player.Hero.Armor}");
        Check(foe.Hero.Armor == foeBefore + 4, $"the opposing hero gained exactly 4 Armor: {foeBefore} -> {foe.Hero.Armor}");
    }

    // 已有护甲的英雄再打一个商贩：叠 4 点（5 -> 9），不重置。
    private static void ArmorStacksOnExistingArmor()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.Armor(player, 5);
        MechanicProof.Armor(foe, 5);
        Check(player.Hero.Armor == 5 && foe.Hero.Armor == 5, "the setup gives both heroes 5 Armor");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Armor == 9, $"my hero stacks to 9: {player.Hero.Armor}");
        Check(foe.Hero.Armor == 9, $"the opposing hero stacks to 9: {foe.Hero.Armor}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("armor-vendor", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Armor Vendor was played in the smoke games");
        Console.WriteLine($"  Armor Vendor was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
