using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 坑道虫（SC_015，引擎文件 Sets/League/SC_015.cs）：3 费多职业普通法术，异虫，「抽两张异虫牌。它们法力值消耗减少（1）点。」
// 一张牌一组断言：卡表数值、抽到的两张异虫牌各减 1、不是异虫的牌留在牌库里、牌库里没有异虫牌就不抽也不吃疲劳、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class NydusWormProof
{
    private const string Id = "SC_015", Enchant = "SC_015e", Zergling = "SC_010";
    private const string Raptor = MechanicProof.Raptor, Coin = MechanicProof.Coin;

    [GroupProof("card-SC_015")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        DrawsTwoZergCardsCheaper();
        NothingToDraw();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card[GameTag.MULTIPLE_CLASSES] == 8453 && card.Rarity == Rarity.COMMON
            && card[GameTag.SPELL_SCHOOL] == 0 && card.Text.Contains("Zerg"),
            $"Nydus Worm is a 3 mana multi-class common spell with no school: {card.Cost} mana, MULTIPLE_CLASSES {card[GameTag.MULTIPLE_CLASSES]}, rarity {card.Rarity}");
    }

    // 牌库里的异虫牌只有一张跳虫（1 费）和另一张坑道虫，另有一张迅猛龙；手里是坑道虫和幸运币。打出：手里多了一张跳虫（0 费）
    // 和一张坑道虫（2 费），迅猛龙还在牌库里。
    private static void DrawsTwoZergCardsCheaper()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Zergling, Id, Raptor), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Coin);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var hand = MechanicProof.Hand(player);
        Check(player.RemainingMana == 7 && hand.OrderBy(id => id).SequenceEqual(new[] { Coin, Id, Zergling }.OrderBy(id => id)),
            $"a Zergling and a Nydus Worm were drawn: {string.Join(", ", hand)}");
        Check(Cost(player, Zergling) == 0 && Cost(player, Id) == 2 && Cost(player, Coin) == 0,
            $"they cost 1 less: Zergling {Cost(player, Zergling)}, Nydus Worm {Cost(player, Id)}");
        Check(player.DeckZone.Any(c => c.Card.Id == Raptor), "the Raptor stayed in the deck");
    }

    // 牌库里没有异虫牌：打出后手牌不变，英雄不吃疲劳。
    private static void NothingToDraw()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.Hand(player).Length == 0 && player.Hero.Health == 30,
            $"nothing drawn, no fatigue: hand [{string.Join(", ", MechanicProof.Hand(player))}], {player.Hero.Health} Health");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("nydus-worm", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Nydus Worm was played in the smoke games");
        Console.WriteLine("  Nydus Worm was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static int Cost(Controller player, string id) => MechanicProof.InHand(player, id).Cost;

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
