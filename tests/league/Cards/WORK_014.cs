using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 恶魔交易（WORK_014，引擎文件 Sets/League/WORK_014.cs）：2 费恶魔猎手法术，
// 「吸血 对一个随从造成$4点伤害。将一张法力值消耗大于或等于（5）点的随机恶魔牌置于你的牌库顶。」
// 断言跟着这组：卡表数值、池子厚度（池=已实现的可收集 5 费以上恶魔，这里打印）、打 4 点带吸血回 4、
// 随机恶魔上牌库顶（不打乱原顺序）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WORK_014Proof
{
    private const string Id = "WORK_014";

    [GroupProof("card-WORK_014")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        PoolThickness();
        DealsDamageAndHeals();
        DemonGoesOnTopOfTheDeck();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 2 && card.Class == CardClass.DEMONHUNTER
            && card[GameTag.LIFESTEAL] == 1,
            $"Demonic Deal is a 2 mana Demon Hunter Lifesteal spell: {card.Cost} mana");
    }

    // 池和引擎里的选法同一个过滤（已实现、可收集、费用大于等于 5 的恶魔随从），在这里重算并打印：
    // 卡是薄是厚、都是谁，跑一遍就能看见。
    private static List<Card> Pool() => Cards.All
        .Where(c => c.Type == CardType.MINION && c.IsRace(Race.DEMON) && c.Cost >= 5 && c.Collectible && c.Implemented)
        .OrderBy(c => c.AssetId).ToList();

    private static void PoolThickness()
    {
        var pool = Pool();
        Check(pool.Count > 0 && pool.All(c => c.Type == CardType.MINION && c.IsRace(Race.DEMON) && c.Cost >= 5 && c.Collectible && c.Implemented),
            $"the demon pool holds implemented collectible demons of cost >= (5): {pool.Count}");
        Console.WriteLine("  Demonic Deal pool thickness: " + pool.Count + " demons: "
            + string.Join(", ", pool.Select(c => c.Id + "(" + c.Cost + ")")));
    }

    private static void DealsDamageAndHeals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var foe = LeagueCardsProof.Summon(opponent, MechanicProof.Taunt);
        player.Hero.Damage = 6;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), foe);
        Check(foe.Health == 1, $"the minion took 4 damage: 5 -> {foe.Health}");
        Check(player.Hero.Damage == 2, $"Lifesteal healed the hero for 4: 6 -> {player.Hero.Damage}");
    }

    private static void DemonGoesOnTopOfTheDeck()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var foe = LeagueCardsProof.Summon(opponent, MechanicProof.Taunt);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 2);
        var before = player.DeckZone.Select(p => p.Card.Id).ToList();
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), foe);
        Check(player.DeckZone.Count == before.Count + 1, $"one card joined the deck: {before.Count} -> {player.DeckZone.Count}");
        var order = player.DeckZone.Select(p => p.Card.Id).ToList();
        Check(order.Take(before.Count).SequenceEqual(before), "the rest of the deck kept its order (nothing was shuffled)");
        var top = player.DeckZone.TopCard;
        var pool = Pool();
        Check(top.Card.Type == CardType.MINION && top.Card.IsRace(Race.DEMON) && top.Card.Cost >= 5,
            $"the top card is a demon of cost >= (5): {top.Card.Id} ({top.Card.Cost} mana)");
        Check(pool.Any(c => c.Id == top.Card.Id), "the demon came from the implemented collectible pool");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("demonic-deal", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Demonic Deal was played in the smoke games");
        Console.WriteLine("  Demonic Deal was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
