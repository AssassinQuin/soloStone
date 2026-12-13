using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 跳虫（SC_010，引擎文件 Sets/League/SC_010.cs）：1 费 1/1 的中立稀有随从，「战吼：召唤一个1/1的跳虫。」
// 一张牌一组断言：卡表数值、打出来是两个 1/1、战场上已有六个时打出不召唤也不抛异常、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ZerglingProof
{
    private const string Id = "SC_010";
    private const string Wisp = MechanicProof.Wisp;

    [GroupProof("card-SC_010")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        ItSummonsOneBesideItself();
        ASixMinionBoardLeavesNoRoom();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 1 && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 1
            && card[GameTag.MULTIPLE_CLASSES] == 8453 && card.Rarity == Rarity.RARE && card[GameTag.BATTLECRY] == 1,
            $"Zergling is a 1 mana 1/1 multi-class rare with Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, MULTIPLE_CLASSES {card[GameTag.MULTIPLE_CLASSES]}, rarity {card.Rarity}");
        Check(card.Text.Replace("\n", " ").Contains("Summon a 1/1 Zergling"), $"its text: {card.Text.Replace("\n", " ")}");
    }

    // 空场上打出：它自己加召唤的一个，都是 1/1；召唤进场的那个不再召唤（战吼只在打出时触发）。
    private static void ItSummonsOneBesideItself()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Wisp);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.RemainingMana == 9 && player.BoardZone.Count == 2, $"Zergling and its summon: {player.BoardZone.Count} minions, {player.RemainingMana} left");
        var board = player.BoardZone.Interactable;
        Check(board.All(m => m.Card.Id == Id && m.AttackDamage == 1 && m.Health == 1),
            $"both are 1/1 Zerglings: {string.Join(", ", board.Select(m => m.Card.Id + " " + m.AttackDamage + "/" + m.Health))}");
    }

    // 战场上已有六个随从时打出：第七个位置给了跳虫自己，没有位置召唤。
    private static void ASixMinionBoardLeavesNoRoom()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(player, Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 7 && player.BoardZone.Interactable.Count(m => m.Card.Id == Id) == 1,
            $"six minions up: the Zergling is the seventh and nothing was summoned: {player.BoardZone.Count} minions");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("zergling", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Zergling was played in the smoke games");
        Console.WriteLine("  Zergling was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
