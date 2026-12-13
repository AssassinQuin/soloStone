using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 护盾充能器（SC_759，引擎文件 Sets/League/SC_759.cs）：2 费法师普通法术，星灵，「获得6点护甲值。你的下一张星灵法术牌的法力值消耗减少（2）点。」
// 一张牌一组断言：卡表数值、护甲 +6、下一张星灵法术减 2 而别的牌不减、跨回合还在、打出星灵法术以后撤掉、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ShieldBatteryProof
{
    private const string Id = "SC_759", Enchant = "SC_759e", Cannon = "SC_753";
    private const string Raptor = MechanicProof.Raptor;

    [GroupProof("card-SC_759")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        ArmorAndTheNextProtossSpell();
        ItWaitsAcrossTurns();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.MAGE && card.Rarity == Rarity.COMMON
            && card[GameTag.SPELL_SCHOOL] == 0 && card.Text.Contains("6") && card.Text.Contains("Protoss"),
            $"Shield Battery is a 2 mana Mage common spell with no school: {card.Cost} mana, class {card.Class}, rarity {card.Rarity}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Text.Contains("next Protoss spell costs (2) less"),
            $"Khalai Ingenuity is the enchantment: {enchant.Type}, {enchant.Text}");
    }

    // 手里是光子炮台（2 费，星灵法术）、建造水晶塔（0 费，星灵法术）和迅猛龙。打出护盾充能器：护甲 +6；
    // 光子炮台 0 费，迅猛龙还是 2 费。打出光子炮台（打对方的脸）以后，手里再放进一张星灵法术就是原价。
    private static void ArmorAndTheNextProtossSpell()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Cannon, Raptor);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.RemainingMana == 8 && player.Hero.Armor == 6, $"6 Armor gained: {player.Hero.Armor}, {player.RemainingMana} left");
        Check(Cost(player, Cannon) == 0 && Cost(player, Raptor) == 2,
            $"the Protoss spell costs 2 less, the Raptor does not: {Cost(player, Cannon)}, {Cost(player, Raptor)}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Cannon), foe.Hero);
        Check(foe.Hero.Health == 27, "Photon Cannon was played for 0: the hero took 3");
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(player, Id) == 2, "the next Protoss spell took the reduction; a new Shield Battery costs 2: " + Cost(player, Id));
    }

    // 没写出「本回合」：打出护盾充能器以后过一整个回合，光子炮台还是 0 费。
    private static void ItWaitsAcrossTurns()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Cannon);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(Cost(player, Cannon) == 0, "still 2 less a turn later: " + Cost(player, Cannon));
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("shield-battery", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Shield Battery was played in the smoke games");
        Console.WriteLine("  Shield Battery was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static int Cost(Controller player, string id) => MechanicProof.InHand(player, id).Cost;

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
