using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 启迪者伊莉斯（ULD_139，引擎文件 Sets/League/ULD_139.cs，登记在 LeagueCards.cs）：5 费 5/5 的德鲁伊传说随从，
// 「战吼：如果你的牌库里没有相同的牌，则复制你的手牌。」
// 一张牌一组断言：有行为、卡表数值、无重复牌库时手牌从左到右复制（新实体）、牌库有重复时什么都不做、
// 打出之后才混进来的重复牌也算（看当前牌库）、满手时只进一张、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ULD_139Proof
{
    private const string Id = "ULD_139";

    [GroupProof("card-ULD_139")]
    internal static void Run()
    {
        // 没有带指纹的联赛行，挂不了 [LeagueCard]，LeagueVersions 里没有它：登记唯一由卡表加载成功本身担保，
        // 照 ULD_208/ULD_177 的 proof 直接断言行为在。
        var card = Cards.FromId(Id);
        Check(card.Implemented && card.Power?.PowerTask != null, "Elise the Enlightened has a behaviour: a Battlecry Power");
        Numbers();
        DuplicatesHand();
        NothingWithDuplicates();
        NothingAfterADuplicateArrived();
        FullHandKeepsOnlyTheFirstCopy();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 5
            && card[GameTag.HEALTH] == 5 && card.Class == CardClass.DRUID && card.Rarity == Rarity.LEGENDARY
            && card[GameTag.BATTLECRY] == 1,
            $"Elise the Enlightened is a 5 mana 5/5 Druid legendary with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, {card.Class}");
    }

    // 无重复牌库（三十张经典专家级随从）：手牌从左到右各复制一张，复制品是新实体。
    private static void DuplicatesHand()
    {
        var game = MechanicProof.NewGame(Deck30(), MechanicProof.Deck());
        var player = game.Player1;
        string[] fillers = HandFillers(2);
        Check(player.DeckZone.Select(c => c.Card.Identity).Distinct().Count() == player.DeckZone.Count,
            "the deck really holds no two cards that are the same card");
        MechanicProof.SetHand(player, new[] { Id }.Concat(fillers).ToArray());
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var hand = MechanicProof.Hand(player);
        Check(hand.Length == 4 && hand[0] == fillers[0] && hand[1] == fillers[1] && hand[2] == fillers[0] && hand[3] == fillers[1],
            $"the hand is duplicated from left to right: {string.Join(", ", hand)}");
        Check(player.HandZone[0].Id != player.HandZone[2].Id && player.HandZone[1].Id != player.HandZone[3].Id,
            "the copies are fresh entities, not the same cards");
    }

    // 牌库全是小精灵（有重复）：什么都不做。
    private static void NothingWithDuplicates()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, "CS2_029");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var hand = MechanicProof.Hand(player);
        Check(hand.Length == 1 && hand[0] == "CS2_029",
            $"with duplicates in the deck the hand stays as it was: {string.Join(", ", hand)}");
    }

    // 打出之前把一张牌的复制洗进无重复的牌库：复制的那两把也算重复，什么都不做。
    private static void NothingAfterADuplicateArrived()
    {
        var game = MechanicProof.NewGame(Deck30(), MechanicProof.Deck());
        var player = game.Player1;
        var deckCard = player.DeckZone.First();
        Generic.ShuffleIntoDeck(player, deckCard, Entity.FromCard(player, deckCard.Card));
        Check(player.DeckZone.GroupBy(p => p.Card.Identity).Any(g => g.Skip(1).Any()),
            "the deck now holds two of the same card, added during the game");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == 0,
            $"the Battlecry checks the deck as it is when played and does nothing: {player.HandZone.Count} cards in hand");
    }

    // 满手（伊莉斯加九张）：打出去腾出一个位子，只有最左边那张的复制品进来，其余烧掉。
    private static void FullHandKeepsOnlyTheFirstCopy()
    {
        var game = MechanicProof.NewGame(Deck30(), MechanicProof.Deck());
        var player = game.Player1;
        string[] fillers = HandFillers(9);
        MechanicProof.SetHand(player, new[] { Id }.Concat(fillers).ToArray());
        Check(player.HandZone.Count == 10, "the hand is full");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var hand = MechanicProof.Hand(player);
        Check(hand.Length == 10 && hand[9] == fillers[0] && hand.Distinct().Count() == 9,
            $"the full hand keeps exactly the first copy from left to right: {hand.Length} cards, last is another {hand[9]}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("elise-the-enlightened", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Elise the Enlightened was played in the smoke games");
        Console.WriteLine("  Elise the Enlightened was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    // 三十张互不相同的经典专家级随从（按资产编号排）。
    private static List<Card> Deck30() => Cards.All
        .Where(c => c.Collectible && c.Type == CardType.MINION && c.Set == CardSet.EXPERT1)
        .DistinctBy(c => c.Identity).OrderBy(c => c.AssetId).Take(30).ToList();

    // 手牌填料：经典专家级法术，和牌库里的专家级随从不是同一张牌。
    private static string[] HandFillers(int count) => Cards.All
        .Where(c => c.Collectible && c.Type == CardType.SPELL && c.Set == CardSet.EXPERT1)
        .DistinctBy(c => c.Identity).OrderBy(c => c.AssetId).Take(count)
        .Select(c => c.Id).ToArray();

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
