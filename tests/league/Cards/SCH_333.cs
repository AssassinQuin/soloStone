using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 自然研习（SCH_333，引擎文件 Sets/League/SCH_333.cs）：1 费德鲁伊法术，「发现一张法术牌。
// 你的下一张法术牌法力值消耗减少（1）点。」
// 断言：卡表数值、发现开着时打出的收尾等答案、发现的法术进手且带 -1、下一张法术打出后减费消失、
// 发现池里全是法术、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SCH_333Proof
{
    private const string Id = "SCH_333";
    private const string Enchant = "SCH_333e";
    private const string Fireball = "CS2_029";   // 火球术，4 费法术（经典）

    [GroupProof("card-SCH_333")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        DiscoversHoldsAndDiscounts();
        DiscountLeavesAfterTheNextSpell();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        MechanicProof.Check(card.Cost == 1, $"cost: {card.Cost}");
    }

    private static void DiscoversHoldsAndDiscounts()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10, used: 0);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Check(MechanicProof.PendingOptions(game, player) > 0, "the discover holds the play open");
        var chosen = MechanicProof.Answer(game, player, prefer: c => c.Card.Type == CardType.SPELL && c.Card.Cost >= 1);
        MechanicProof.Check(chosen != null, "a spell was discovered");
        MechanicProof.Check(MechanicProof.PendingOptions(game, player) == 0, "the choice is answered");
        MechanicProof.Check(chosen.Card.Type == CardType.SPELL, $"the pool offered a spell: {chosen.Card.Type}");
        Console.WriteLine("  discovered " + chosen.Card.Id + ", pool offers were " + (player.Choice?.Choices?.Count ?? 0) + " at most");
        var fromTable = Cards.FromId(chosen.Card.Id);
        if (fromTable.Cost >= 1)
            MechanicProof.Check(chosen.Cost == fromTable.Cost - 1,
                $"the discovered spell costs one less: {fromTable.Cost} -> {chosen.Cost}");
    }

    private static void DiscountLeavesAfterTheNextSpell()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id, Fireball);
        MechanicProof.Mana(player, 10, used: 0);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Answer(game, player, prefer: c => c.Card.Type == CardType.SPELL && c.Card.Cost >= 1);
        game.DeathProcessingAndAuraUpdate();
        var fireball = player.HandZone.First(c => c.Card.Id == Fireball);
        MechanicProof.Check(fireball.Cost == 3, $"Fireball is 3 under the enchant: {fireball.Cost}");
        MechanicProof.Play(player, fireball, opponent.Hero);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.SetHand(player, Fireball);
        game.DeathProcessingAndAuraUpdate();
        var next = player.HandZone.First(c => c.Card.Id == Fireball);
        MechanicProof.Check(next.Cost == 4, $"after a spell was played the discount is gone: {next.Cost}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("nature-studies", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        MechanicProof.Check(run.Played.GetValueOrDefault(Id) > 0, "Nature Studies was played in the smoke games");
        Console.WriteLine("  Nature Studies was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }
}
