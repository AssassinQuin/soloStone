using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 海中向导芬利爵士（TSC_908，引擎文件 Sets/League/TSC_908.cs）：1 费 1/3 中立传说鱼人，
// 卡表文本「战吼：将你的手牌和牌库底的牌交换。」一张牌一组断言：卡表数值、等张数交换（实体原样搬、落位）、
// 手牌比牌库多时只换牌库里的张数、牌库为空时手牌整手落到牌库底（负责人裁定 2026-12-18）、
// 手牌为空时不动、交换不是抽牌（笨拙的杂役在场，换上的牌没有变成临时牌）、冒烟。等张数和手牌多的两个场景是 league-finley-domino 里原来那两个的同一份断言。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SirFinleySeaGuideProof
{
    private const string Id = "TSC_908";
    private static readonly List<Card> Filler = Enumerable.Repeat(Cards.FromId("CS2_168"), 10).ToList();

    [GroupProof("card-TSC_908")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        EqualCountsSwapInPlace();
        MoreHandThanDeckSwapsTheDecksCount();
        EmptyDeckSendsTheWholeHandDown();
        EmptyHandDoesNothing();
        TheSwapIsNotADraw();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 1 && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY
            && card[GameTag.CARDRACE] == (int)Race.MURLOC && card[GameTag.BATTLECRY] == 1,
            $"Sir Finley, Sea Guide is a 1 mana 1/3 neutral legendary Murloc with a Battlecry: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.HEALTH]}, class {card.Class}, rarity {card.Rarity}, "
            + $"race {card[GameTag.CARDRACE]}, battlecry {card[GameTag.BATTLECRY]}");
        string text = Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text == "<b>Battlecry:</b> Swap your hand with the bottom of your deck.", $"its text: {text}");
    }

    // 战吼时手牌是 CS2_168、CS2_120（从左到右），牌库最底两张是 CS2_121（最底）、CS2_122（在它上面）：
    // 牌库底两张进手牌（最底那张落最右），原手牌落到牌库底（最右那张落最底下），实体是同一批，张数不变。
    private static void EqualCountsSwapInPlace()
    {
        var game = LeagueCardsProof.NewGame(true, Filler, Filler);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "CS2_168", "CS2_120", Id);
        PutAtBottom(player, "CS2_121", "CS2_122");
        var hand = player.HandZone;
        var deck = player.DeckZone;
        int deckCount = deck.Count;
        Check(hand.Count == 3, $"the battlecry hand is CS2_168, CS2_120, Finley: {hand.Count} cards");
        Check(deck[0].Card.Id == "CS2_121" && deck[1].Card.Id == "CS2_122",
            $"deck bottom two are CS2_121 (bottom) and CS2_122 (above it): {deck[0].Card.Id}, {deck[1].Card.Id}");
        int id168 = hand[0].Id, id120 = hand[1].Id, idBottom = deck[0].Id, idAbove = deck[1].Id;
        LeagueCardsProof.Play(game, Id);
        Check(hand.Count == 2 && hand[0].Id == idAbove && hand[1].Id == idBottom,
            $"hand is CS2_122, CS2_121 from left to right after the battlecry, the same entities: [{string.Join(", ", hand.Select(c => c.Card.Id))}]");
        Check(deck.Count == deckCount, $"the deck keeps its {deckCount} cards: {deck.Count}");
        Check(deck[0].Id == id120 && deck[1].Id == id168,
            $"deck bottom is CS2_120 with CS2_168 above it, the same entities: {deck[0].Card.Id}, {deck[1].Card.Id}");
    }

    // 手牌比牌库多：打出芬利后手牌 3 张、牌库 2 张，只换牌库里那 2 张，手牌和牌库的张数都不变，第三张手牌留在手里。
    private static void MoreHandThanDeckSwapsTheDecksCount()
    {
        var game = LeagueCardsProof.NewGame(true, Filler, Filler);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "CS2_120", "CS2_124", "CS2_125", Id);
        EmptyTheDeck(player);
        PutAtBottom(player, "CS2_127", "CS2_119");
        var hand = player.HandZone;
        var deck = player.DeckZone;
        Check(deck.Count == 2, $"the deck holds two cards: {deck.Count}");
        var deckIds = deck.Select(c => c.Id).ToArray();
        var handIdsBefore = hand.Select(c => c.Id).ToArray();
        int total = hand.Count - 1 + deck.Count;   // 芬利自己打出后离开手牌
        LeagueCardsProof.Play(game, Id);
        Check(hand.Count == 3 && deck.Count == 2 && hand.Count + deck.Count == total,
            $"hand 3 and deck 2 at the battlecry, both unchanged by it: hand {hand.Count}, deck {deck.Count}");
        Check(deckIds.All(id => hand.Any(c => c.Id == id)), "the deck's two cards came into the hand as the same entities");
        Check(deck.All(c => handIdsBefore.Contains(c.Id)) && hand.Any(c => c.Id == handIdsBefore[2]),
            $"two of the hand's cards went to the deck as the same entities and the third stayed: hand [{string.Join(", ", hand.Select(c => c.Card.Id))}], deck [{string.Join(", ", deck.Select(c => c.Card.Id))}]");
    }

    // 牌库为空（负责人裁定 2026-12-18）：一张也换不上来，手牌整手落到牌库底，落法照旧——
    // 手牌最右那张在最底下，所以牌库自底往上是原来的手牌从右到左；手牌清空，实体是同一批。
    private static void EmptyDeckSendsTheWholeHandDown()
    {
        var game = LeagueCardsProof.NewGame(true, Filler, Filler);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "CS2_168", "CS2_120", "CS2_121", Id);
        EmptyTheDeck(player);
        var hand = player.HandZone;
        var deck = player.DeckZone;
        Check(deck.IsEmpty && hand.Count == 4, $"the deck is empty and the hand holds three cards and Finley: deck {deck.Count}, hand {hand.Count}");
        int[] ids = hand.Select(c => c.Id).ToArray();   // CS2_168, CS2_120, CS2_121, Finley
        LeagueCardsProof.Play(game, Id);
        Check(hand.IsEmpty,
            $"the hand is empty after the battlecry with an empty deck: hand [{string.Join(", ", hand.Select(c => c.Card.Id))}]");
        Check(deck.Count == 3 && deck.Select(c => c.Id).SequenceEqual(new[] { ids[2], ids[1], ids[0] }),
            $"the hand's three cards are the deck now, the rightmost at the bottom, the same entities: deck bottom-up [{string.Join(", ", deck.Select(c => c.Card.Id))}]");
        Check(!hand.Any(c => c.Id == ids[3]) && !deck.Any(c => c.Id == ids[3]), "Finley itself is on the board, in neither zone");
    }

    // 手牌只有芬利：战吼时手里没有可换的牌，牌库一张不动。
    private static void EmptyHandDoesNothing()
    {
        var game = LeagueCardsProof.NewGame(true, Filler, Filler);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Id);
        int deckCount = player.DeckZone.Count;
        var ids = player.DeckZone.Select(c => c.Id).ToArray();
        LeagueCardsProof.Play(game, Id);
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == deckCount && player.DeckZone.Select(c => c.Id).SequenceEqual(ids),
            $"an empty hand after Finley leaves the deck alone: hand {player.HandZone.Count}, deck {player.DeckZone.Count} of {deckCount}");
    }

    // 交换不是抽牌（负责人 2026-12-18）：笨拙的杂役（WORK_040，「在任意卡牌被抽到后，将其变为临时卡牌」）在场，
    // 芬利换上来的牌没有变成临时牌——交换走区的 Remove/Add，不发抽牌事件（DrawEvent 只在抽牌路径上发），
    // 抽到时释放、抽牌触发的效果都不发。
    private static void TheSwapIsNotADraw()
    {
        var game = LeagueCardsProof.NewGame(true, Filler, Filler);
        var player = game.Player1;
        LeagueCardsProof.Summon(player, "WORK_040");
        LeagueCardsProof.SetHand(game, player, "CS2_120", Id);
        LeagueCardsProof.Play(game, Id);
        var up = player.HandZone.Single();
        Check(up.Card.Id != Id && up.Card.Id != "WORK_040",
            $"the hand now holds the one card swapped up from the deck bottom: {up.Card.Id}");
        Check(up[TemporaryRules.Temporary] == 0,
            "the swapped-up card is not temporary: the swap raised no draw event");
    }

    private static void Smoke()
    {
        // 冒烟：芬利加十四张经典牌（正好 15 个 ID），贪心对镜子 8 局，局局打完；芬利被打了出来。
        var run = MechanicProof.Smoke("finley-sea-guide", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Sir Finley, Sea Guide was played in the smoke games");
        Console.WriteLine("  Sir Finley, Sea Guide was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    // 把 ids 放到牌库最底下，自下往上是 ids[0]、ids[1]……：都插在下标 0 处，所以倒着插。
    // FromCard 带着区域时自己就把实体放进去了，不要再调一次 Add（会在区域里留下两份引用）。
    private static void PutAtBottom(Controller player, params string[] idsBottomUp)
    {
        for (int i = idsBottomUp.Length - 1; i >= 0; i--)
            Entity.FromCard(player, Cards.FromId(idsBottomUp[i]),
                new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone, zonePos: 0);
    }

    private static void EmptyTheDeck(Controller player)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
