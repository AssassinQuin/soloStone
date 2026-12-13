using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 建造水晶塔（SC_755，引擎文件 Sets/League/SC_755.cs）：0 费德鲁伊普通法术，星灵，「在本回合中，你的下一张星灵牌的法力值消耗减少（2）点。」
// 一张牌一组断言：卡表数值、打出后手牌里的星灵牌各减 2 而别的牌不减、打出一张星灵牌以后撤掉、没打出的话回合结束就撤、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ConstructPylonsProof
{
    private const string Id = "SC_755", Enchant = "SC_755e2", Cannon = "SC_753", Battery = "SC_759";
    private const string Raptor = MechanicProof.Raptor;

    [GroupProof("card-SC_755")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        TheNextProtossCard();
        ItEndsWithTheTurn();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 0 && card.Class == CardClass.DRUID && card.Rarity == Rarity.COMMON
            && card[GameTag.SPELL_SCHOOL] == 0 && card.Text.Contains("next Protoss card this turn"),
            $"Construct Pylons is a 0 mana Druid common spell: {card.Cost} mana, class {card.Class}, rarity {card.Rarity}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Text.Contains("next Protoss card this turn costs (2) less"),
            $"Psionic Matrix is the enchantment: {enchant.Type}, {enchant.Text}");
    }

    // 手里是护盾充能器（2 费，星灵法术）、光子炮台（2 费，星灵法术）和迅猛龙（2 费）。打出水晶塔（0 费）：
    // 两张星灵牌都是 0 费，迅猛龙还是 2 费。打出护盾充能器（得到 6 点护甲），水晶塔的光环撤掉，光子炮台回到 2 费。
    private static void TheNextProtossCard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Battery, Cannon, Raptor);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.RemainingMana == 10 && Cost(player, Battery) == 0 && Cost(player, Cannon) == 0 && Cost(player, Raptor) == 2,
            $"the Protoss cards cost 2 less, the Raptor does not: {Cost(player, Battery)}, {Cost(player, Cannon)}, {Cost(player, Raptor)}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Battery));
        Check(player.Hero.Armor == 6 && !Has(player, Enchant) && Has(player, "SC_759e"),
            "the next Protoss card took the reduction and the Pylons aura is gone; the Battery's own aura is on the player");
    }

    // 打出水晶塔，这一回合不打出星灵牌：回合结束以后护盾充能器回到 2 费。
    private static void ItEndsWithTheTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Battery);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(Cost(player, Battery) == 0, "0 mana in the same turn");
        MechanicProof.EndTurn(player);
        Check(Cost(player, Battery) == 2, "2 mana again after the turn: " + Cost(player, Battery));
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("construct-pylons", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Construct Pylons was played in the smoke games");
        Console.WriteLine("  Construct Pylons was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static bool Has(Controller player, string id) =>
        player.AppliedEnchantments != null && player.AppliedEnchantments.Any(e => e.Card.Id == id);

    private static int Cost(Controller player, string id) => MechanicProof.InHand(player, id).Cost;

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
