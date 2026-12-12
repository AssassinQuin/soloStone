using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 持枪要挟（WW_411，引擎文件 Sets/League/WW_411.cs）：1 费潜行者法术。「发现一张另一职业的具有快速射击的牌。」
// 池是整个狂野池里有行为的可收集牌里、另一职业（不含中立）、带快速射击标签的那些；现在实现了行为的这一类牌还很少，池子就小。
internal static class WW_411Proof
{
    private const string Id = "WW_411";

    [GroupProof("card-WW_411")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Card card = Cards.FromId(Id);
        Check(card.Cost == 1 && card.Type == CardType.SPELL && card.Class == CardClass.ROGUE, $"1 mana Rogue spell: {card.Cost} mana, {card.Type}, {card.Class}");
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var pool = OfflineCardPools.Candidates(game, player.HeroClass, StickUp.QuickdrawCards, Cards.FromId(Id).AssetId, PoolDestination.Other);
        Console.WriteLine("  Stick Up pool: " + string.Join(", ", pool.Select(c => c.Id + "/" + c.Class)));
        Check(pool.Count > 0 && pool.All(c => c.Class != player.HeroClass && c.Class != CardClass.NEUTRAL && c[(GameTag)2905] == 1),
            $"the pool holds other-class Quickdraw cards only: {pool.Count} cards");
        Check(pool.Any(c => c.Id == "WW_377"), "Heat Wave, the implemented Quickdraw card of another class, is in the pool");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var offered = MechanicProof.Answer(game, player);
        var chosen = player.HandZone.Single();
        Check(chosen.Id == offered.Id && chosen.Card.Class != CardClass.HUNTER && chosen.Card.Class != CardClass.NEUTRAL && chosen[(GameTag)2905] == 1,
            $"the chosen card is in hand and is a Quickdraw card of another class: {chosen.Card.Id}/{chosen.Card.Class}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
