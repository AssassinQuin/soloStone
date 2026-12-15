using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 散布消息（ETC_384，引擎文件 Sets/League/ETC_384.cs）：4 费的德鲁伊法术，「抽两张牌。你的英雄每有一点攻击力，
// 本牌的法力值消耗便减少（1）点。」
// 断言：卡表数值、手牌里的费用随英雄攻击力当场降价（0/2/5 点 → 4/2/0）、打出真的抽两张、冒烟。
internal static class ETC_384Proof
{
    private const string Id = "ETC_384";

    [GroupProof("card-ETC_384")]
    internal static void Run()
    {
        Registered();
        Numbers();
        CostFollowsHeroAttack();
        DrawsTwoCards();
        Smoke();
    }

    private static void Registered() => MechanicProof.Registered(Id);

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 4 && card.Class == CardClass.DRUID,
            $"Spread the Word is a 4 cost Druid spell: {card.Cost}");
    }

    private static int Cost(Controller player) => MechanicProof.InHand(player, Id).Cost;

    private static void CostFollowsHeroAttack()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(player) == 4, $"the base cost is 4: {Cost(player)}");
        player.Hero[GameTag.ATK] = 2;
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(player) == 2, $"2 hero Attack lowers the cost to 2: {Cost(player)}");
        player.Hero[GameTag.ATK] = 5;
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(player) == 0, $"5 hero Attack lowers the cost to 0, never below: {Cost(player)}");
    }

    private static void DrawsTwoCards()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 4);
        Check(player.HandZone.Count == 1, "the hand holds only Spread the Word");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == 2, $"two cards were drawn ({player.HandZone.Count} in hand)");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("spread-the-word", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Console.WriteLine("  Spread the Word was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
