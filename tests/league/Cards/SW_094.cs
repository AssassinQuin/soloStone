using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 厚重板甲（SW_094，引擎文件 Sets/League/SW_094.cs）：3 费战士普通法术，「可交易。获得8点护甲值。」
// 一组断言：卡表数值、打出加 8 护甲、可交易标签、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SW_094Proof
{
    private const string Id = "SW_094";

    [GroupProof("card-SW_094")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        GainsEightArmor();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 3 && card.Class == CardClass.WARRIOR
            && card.Rarity == Rarity.COMMON && card[GameTag.TRADEABLE] == 1,
            $"Heavy Plate is a 3 mana Warrior common Tradeable spell: {card.Cost} mana, {card.Class}, tradeable {card[GameTag.TRADEABLE]}");
    }

    private static void GainsEightArmor()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Armor == 8, $"the spell gives 8 Armor: {player.Hero.Armor}");
        Check(player.HandZone.All(p => p.Card.Id != Id), "the spell left the hand");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("heavy-plate", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Heavy Plate was played in the smoke games");
        System.Console.WriteLine("  Heavy Plate was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
