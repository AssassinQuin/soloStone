using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;

// T2 任务 5 的两张联赛新卡（docs/WILD_LEAGUE_TRACKER.md 的 T2）：海中向导芬利爵士（TSC_908，
// 战吼用手牌换牌库底的牌）和多米诺效应（MIS_027，链式伤害，方向经挂起选择由玩家定）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueFinleyDominoProof
{
    [GroupProof("league-finley-domino")]
    internal static void Run()
    {
        Finley();
        DominoEffect();
        Console.WriteLine("PASS league finley domino: Finley swaps hand with the deck bottom, Domino Effect chains 2-3-4 with a player-chosen direction");
    }

    // 芬利（TSC_908）：战吼把剩下的手牌换成牌库底，实体原样搬，不造复本。
    // 把 ids 放到牌库最底下，自下往上是 ids[0]、ids[1]……：都插在下标 0 处，所以倒着插。
    // FromCard 带着区域时自己就把实体放进去了，不要再调一次 Add（会在区域里留下两份引用）。
    private static void PutAtBottom(Controller player, params string[] idsBottomUp)
    {
        for (int i = idsBottomUp.Length - 1; i >= 0; i--)
            Entity.FromCard(player, Cards.FromId(idsBottomUp[i]),
                new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone, zonePos: 0);
    }

    private static void Finley()
    {
        var filler = Deck(Enumerable.Repeat("CS2_168", 10).ToArray());

        // 场景一：战吼时手牌是 CS2_168、CS2_120（从左到右），牌库最底两张是 CS2_121（最底）、CS2_122（在它上面）。
        var game = LeagueCardsProof.NewGame(true, filler, filler);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "CS2_168", "CS2_120", "TSC_908");
        PutAtBottom(player, "CS2_121", "CS2_122");
        var hand = player.HandZone;
        var deck = player.DeckZone;
        int deckCount = deck.Count;
        Check(hand.Count == 3, $"the battlecry hand is CS2_168, CS2_120, Finley: {hand.Count} cards");
        Check(deck[0].Card.Id == "CS2_121" && deck[1].Card.Id == "CS2_122",
            $"deck bottom two are CS2_121 (bottom) and CS2_122 (above it): {deck[0].Card.Id}, {deck[1].Card.Id}");
        int id168 = hand[0].Id, id120 = hand[1].Id, idBottom = deck[0].Id, idAbove = deck[1].Id;
        LeagueCardsProof.Play(game, "TSC_908");

        // n = 2：牌库底两张进手牌（最底那张落最右），原手牌落到牌库底（最右那张落最底下）。
        Check(hand.Count == 2 && hand[0].Id == idAbove && hand[1].Id == idBottom,
            $"hand is CS2_122, CS2_121 from left to right after the battlecry, the same entities: [{string.Join(", ", hand.Select(c => c.Card.Id))}]");
        Check(deck.Count == deckCount, $"the deck keeps its {deckCount} cards: {deck.Count}");
        Check(deck[0].Id == id120 && deck[1].Id == id168,
            $"deck bottom is CS2_120 with CS2_168 above it, the same entities: {deck[0].Card.Id}, {deck[1].Card.Id}");

        // 场景二：手牌比牌库多。打出芬利后手牌 3 张、牌库 2 张：只换牌库里那 2 张，手牌和牌库的张数都不变。
        game = LeagueCardsProof.NewGame(true, filler, filler);
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "CS2_120", "CS2_124", "CS2_125", "TSC_908");
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        PutAtBottom(player, "CS2_127", "CS2_119");
        hand = player.HandZone;
        deck = player.DeckZone;
        Check(deck.Count == 2, $"the deck holds two cards: {deck.Count}");
        var deckIds = deck.Select(c => c.Id).ToArray();
        var handIdsBefore = hand.Select(c => c.Id).ToArray();
        int total = hand.Count - 1 + deck.Count;   // 芬利自己打出后离开手牌
        LeagueCardsProof.Play(game, "TSC_908");
        Check(hand.Count == 3 && deck.Count == 2 && hand.Count + deck.Count == total,
            $"hand 3 and deck 2 at the battlecry, both unchanged by it: hand {hand.Count}, deck {deck.Count}");
        Check(deckIds.All(id => hand.Any(c => c.Id == id)), "the deck's two cards came into the hand as the same entities");
        Check(deck.All(c => handIdsBefore.Contains(c.Id)) && hand.Any(c => c.Id == handIdsBefore[2]),
            $"two of the hand's cards went to the deck as the same entities and the third stayed: hand [{string.Join(", ", hand.Select(c => c.Card.Id))}], deck [{string.Join(", ", deck.Select(c => c.Card.Id))}]");

        // 场景三：手牌或牌库有一边是空的，什么都不发生。
        game = LeagueCardsProof.NewGame(true, filler, filler);
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TSC_908");
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        LeagueCardsProof.Play(game, "TSC_908");
        Check(player.HandZone.IsEmpty && player.DeckZone.IsEmpty, "an empty deck leaves the hand empty after the battlecry");
    }

    // 多米诺效应（MIS_027）：目标吃 2 点，两侧都有邻居时玩家经挂起选择定方向，3、4、5……连到场边。
    private static void DominoEffect()
    {
        // 打中间一张，答「右」：伤害从左到右 0、0、2、3、4。
        var game = LeagueCardsProof.NewGame(true, "MIS_027");
        var minions = SummonEightHealth(game, 5);
        LeagueCardsProof.Play(game, "MIS_027", minions[2].Id);
        var pending = SinglePending(game);
        Check(pending.Kind == DecisionKind.SuspendedEffect, "the direction choice is a suspended effect");
        Check(pending.ControllerId == game.Player1.Id, "the caster owns the direction choice");
        var options = pending.Options.Select(o => o.EntityId).ToArray();
        Check(options.Length == 2 && options[0] == minions[1].Id && options[1] == minions[3].Id,
            "exactly the two neighbours are offered, left neighbour first");
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { minions[3].Id }),
                out string error), "answering right succeeds: " + error);
        Check(minions.Select(m => m.Damage).SequenceEqual(new[] { 0, 0, 2, 3, 4 }),
            "right chain deals 0, 0, 2, 3, 4 from left to right");
        Check(minions.All(m => m.Zone.Type == Zone.PLAY), "no minion dies inside the chain");

        // 同样布置，答「左」：伤害从左到右 4、3、2、0、0。
        var gameLeft = LeagueCardsProof.NewGame(true, "MIS_027");
        var leftBoard = SummonEightHealth(gameLeft, 5);
        LeagueCardsProof.Play(gameLeft, "MIS_027", leftBoard[2].Id);
        var pendingLeft = SinglePending(gameLeft);
        Check(gameLeft.TryAnswer(new DecisionAnswer(pendingLeft.Id, pendingLeft.ControllerId,
                new[] { leftBoard[1].Id }), out string errorLeft), "answering left succeeds: " + errorLeft);
        Check(leftBoard.Select(m => m.Damage).SequenceEqual(new[] { 4, 3, 2, 0, 0 }),
            "left chain deals 4, 3, 2, 0, 0 from left to right");

        // 场上只有一个随从：只吃 2 点，之后没有挂着的选项。
        var gameSingle = LeagueCardsProof.NewGame(true, "MIS_027");
        var only = SummonEightHealth(gameSingle, 1)[0];
        LeagueCardsProof.Play(gameSingle, "MIS_027", only.Id);
        Check(only.Damage == 2, "a lone target takes exactly two");
        Check(gameSingle.GetPendingDecisions().All(d => d.Kind == DecisionKind.Options),
            "no open choice after hitting a lone target");

        // 两个随从：打哪一张都只有一个方向，不弹选择直接连。
        var gamePair = LeagueCardsProof.NewGame(true, "MIS_027");
        var pair = SummonEightHealth(gamePair, 2);
        LeagueCardsProof.Play(gamePair, "MIS_027", pair[0].Id);
        Check(gamePair.GetPendingDecisions().All(d => d.Kind == DecisionKind.Options),
            "casting on the left of two resolves without a prompt");
        Check(pair[0].Damage == 2 && pair[1].Damage == 3, "left of two chains right for 2, 3");

        var gamePairRight = LeagueCardsProof.NewGame(true, "MIS_027");
        var pairRight = SummonEightHealth(gamePairRight, 2);
        LeagueCardsProof.Play(gamePairRight, "MIS_027", pairRight[1].Id);
        Check(gamePairRight.GetPendingDecisions().All(d => d.Kind == DecisionKind.Options),
            "casting on the right of two resolves without a prompt");
        Check(pairRight[1].Damage == 2 && pairRight[0].Damage == 3, "right of two chains left for 2, 3");
    }

    // 放 n 个 8 血随从（生命抬高，链上最大的 4 点打不死任何一张）。
    private static Minion[] SummonEightHealth(Game game, int count) => Enumerable.Range(0, count)
        .Select(_ =>
        {
            Minion minion = LeagueCardsProof.Summon(game, "CS2_168");
            minion.BaseHealth = 8;
            return minion;
        }).ToArray();

    private static PendingDecision SinglePending(Game game)
    {
        var pending = game.GetPendingDecisions();
        Check(pending.Count == 1, "exactly one decision is pending after casting");
        return pending[0];
    }

    private static List<Card> Deck(params string[] ids) => ids.Select(Cards.FromId).ToList();

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
}
