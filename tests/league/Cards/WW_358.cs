using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 农场小助手（WW_358，引擎文件 Sets/League/WW_358.cs）：3 费 4/3 的死亡骑士普通亡灵随从，
// 「战吼：发现一张亡灵牌。快枪：其法力值消耗减少（2）点。」
// 一张牌一组断言：卡表数值、发现的池（整池是亡灵牌，打印池子）、快枪的回合选中的牌减 2 费、
// 不是快枪的回合不减费、选完手牌满烧掉且烧掉的牌不减费、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WW_358Proof
{
    private const string Id = "WW_358";

    [GroupProof("card-WW_358")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        ThePoolHoldsUndeadCards();
        QuickdrawDiscountsThePick();
        NoQuickdrawNoDiscount();
        FullHandBurnsThePick();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 3 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.DEATHKNIGHT && card.Rarity == Rarity.COMMON
            && card[GameTag.CARDRACE] == (int)Race.UNDEAD && card[GameTag.BATTLECRY] == 1
            && card[GameTag.DISCOVER] == 1 && card[(GameTag)2905] == 1,
            $"Farm Hand is a 3 mana 4/3 Death Knight common Undead with Battlecry, Discover and Quickdraw: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.HEALTH]}, class {card.Class}, rarity {card.Rarity}, race {card[GameTag.CARDRACE]}, "
            + $"discover {card[GameTag.DISCOVER]}, quickdraw {card[(GameTag)2905]}");
    }

    // 发现的池：Discover 类（自己职业加中立）的亡灵牌。池子随合并长大，只断言性质，打印大小。
    private static void ThePoolHoldsUndeadCards()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var pool = OfflineCardPools.Candidates(game, player.HeroClass, FarmHand.UndeadCards, Cards.FromId(Id).AssetId, PoolDestination.Hand);
        Console.WriteLine("  Farm Hand pool: " + pool.Count + " Undead cards: " + string.Join(", ", pool.Take(12).Select(c => c.Id + "/" + c.Class)));
        // 双种族卡（主种族别的、附加亡灵，Card.AdditionalRaceTags）也是亡灵池的合法成员：用引擎自己的
        // IsRace 判（与池子筛选同一口径），不读单标签。
        Check(pool.Count > 0 && pool.All(c => c.IsRace(Race.UNDEAD)),
            $"the pool holds Undead cards only: {pool.Count} cards");
    }

    // SetHand 是这回合进的手牌，打出就是快枪：选中的牌进手并减 2 费。
    private static void QuickdrawDiscountsThePick()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var picked = MechanicProof.Answer(game, player, p => p.Card.Cost >= 2);
        int printed = picked.Card.Cost;
        Check(picked.Zone == player.HandZone, $"the pick was added to the hand: {picked.Card.Id} in {picked.Zone?.Type}");
        Check(picked.Cost == printed - 2, $"Quickdraw: the pick costs 2 less ({printed} -> {picked.Cost})");
    }

    // 隔了一个回合再打出：不是快枪，选中的牌按原价进手。
    private static void NoQuickdrawNoDiscount()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var picked = MechanicProof.Answer(game, player, p => p.Card.Cost >= 2);
        int printed = picked.Card.Cost;
        Check(picked.Zone == player.HandZone, $"the pick was added to the hand: {picked.Card.Id} in {picked.Zone?.Type}");
        Check(picked.Cost == printed, $"not a Quickdraw: the pick costs its printed {printed}: {picked.Cost}");
    }

    // 手牌满：选中的牌在路上烧掉，也没有费用可减。
    private static void FullHandBurnsThePick()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, new[] { Id }.Concat(Enumerable.Repeat(MechanicProof.Wisp, 9)).ToArray());
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        SabberStoneCore.Actions.Generic.DrawCard(player, Cards.FromId(MechanicProof.Wisp));   // 手牌补到 10
        game.DeathProcessingAndAuraUpdate();
        var pending = MechanicProof.Answer(game, player, null);           // 满手牌时答发现
        Check(player.HandZone.Count == 10 && player.HandZone.All(c => c.Card.Id == MechanicProof.Wisp),
            "the full hand stays full of Wisps");
        Check(player.GraveyardZone.Count(c => c.Card.Id == pending.Card.Id) >= 1,
            $"the pick was burnt on its way in: {pending.Card.Id} in the graveyard");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("farm-hand", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Farm Hand was played in the smoke games");
        Console.WriteLine("  Farm Hand was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
