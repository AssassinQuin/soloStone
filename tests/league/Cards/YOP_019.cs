using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 制造法力饼干（YOP_019，引擎文件 Sets/League/YOP_019.cs）：2 费法师法术，「将一张可以复原两个法力水晶的
// 饼干置入你的手牌。」衍生物法力饼干（YOP_019t）：0 费「复原两个法力水晶」。
// 断言：卡表数值、置入饼干、复原按已花法力封底（没花过不复原）、只复原剩下的部分、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class YOP_019Proof
{
    private const string Id = "YOP_019";
    private const string Biscuit = "YOP_019t";

    [GroupProof("card-YOP_019")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Biscuit);
        Numbers();
        AddsBiscuit();
        RestoresSpentMana();
        RestoresNothingWhenNothingSpent();
        RestoresOnlyWhatIsSpent();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        MechanicProof.Check(card.Cost == 2, $"cost: {card.Cost}");
        var biscuit = Cards.FromId(Biscuit);
        MechanicProof.Check(biscuit.Cost == 0, $"biscuit cost: {biscuit.Cost}");
    }

    private static void AddsBiscuit()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10, used: 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Check(player.HandZone.Any(c => c.Card.Id == Biscuit), "the biscuit lands in hand");
    }

    private static void RestoresSpentMana()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Biscuit);
        MechanicProof.Mana(player, 10, used: 5);
        var before = player.RemainingMana;
        MechanicProof.Play(player, MechanicProof.InHand(player, Biscuit));
        MechanicProof.Check(player.RemainingMana == before + 2, $"refresh 2 of 5 spent: {before} -> {player.RemainingMana}");
    }

    private static void RestoresNothingWhenNothingSpent()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Biscuit);
        MechanicProof.Mana(player, 10, used: 0);
        MechanicProof.Play(player, MechanicProof.InHand(player, Biscuit));
        MechanicProof.Check(player.RemainingMana == 10, $"nothing spent, nothing restored: {player.RemainingMana}");
    }

    private static void RestoresOnlyWhatIsSpent()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Biscuit);
        MechanicProof.Mana(player, 10, used: 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Biscuit));
        MechanicProof.Check(player.RemainingMana == 10, $"only 1 spent, only 1 restored: {player.RemainingMana}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("conjure-mana-biscuit", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        MechanicProof.Check(run.Played.GetValueOrDefault(Id) > 0, "Conjure Mana Biscuit was played in the smoke games");
        Console.WriteLine("  Conjure Mana Biscuit was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }
}
