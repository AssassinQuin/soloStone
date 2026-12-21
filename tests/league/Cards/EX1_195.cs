using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 库尔提拉斯教士（EX1_195，引擎文件 Sets/League/EX1_195.cs）：2 费 2/3 的牧师稀有随从，
// 「战吼：使一个友方随从获得+2生命值。」一组断言：卡表数值、给友方随从 +2 生命、没有友方随从时照常打出、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class EX1_195Proof
{
    private const string Id = "EX1_195", Enchant = "EX1_195e";

    [GroupProof("card-EX1_195")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        BuffsAFriendlyMinion();
        PlaysWithoutAFriendlyMinion();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 2 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.RARE && card[GameTag.BATTLECRY] == 1,
            $"Kul Tiran Chaplain is a 2 mana 2/3 Priest rare with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Implemented, $"EX1_195e is the +2 Health enchantment: {enchant.Type}");
    }

    private static void BuffsAFriendlyMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var boar = LeagueCardsProof.Summon(player, MechanicProof.Boar);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), boar);
        Check(boar.AttackDamage == 1 && boar.Health == 3 && boar[GameTag.HEALTH] == 3,
            $"the friendly Boar got +2 Health: {boar.AttackDamage}/{boar.Health}");
        Check(player.BoardZone.Any(m => m.Card.Id == Id), "the Chaplain itself is on the board");
    }

    private static void PlaysWithoutAFriendlyMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id,
            "with no friendly minion the Chaplain can still be played without a target");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("kul-tiran-chaplain", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Kul Tiran Chaplain was played in the smoke games");
        System.Console.WriteLine("  Kul Tiran Chaplain was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
