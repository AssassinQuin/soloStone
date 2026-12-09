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
    // 开局第一回合引擎必发 5 张抽牌（开场 3 张 + 回合开始 2 张，GameConfig 关不掉），
    // proof 先把抽牌打出去（CS2_118 Magma Rager，白板随从），摆出战吼那一刻的盘面。
    private static void Finley()
    {
        // 场景一：战吼时手牌是 CS2_168、CS2_120（从左到右），牌库 5 张，
        // 最底两张是 CS2_121（最底）、CS2_122（在它上面）。
        var deckList = Deck("CS2_118", "CS2_118", "CS2_118", "CS2_118", "CS2_118",
            "CS2_118", "CS2_118", "CS2_118", "CS2_122", "CS2_121");
        var game = LeagueCardsProof.NewGame(true, deckList, deckList,
            new[] { "CS2_168", "CS2_120", "TSC_908" });
        var hand = game.Player1.HandZone;
        var deck = game.Player1.DeckZone;
        Check(hand.Count == 8 && deck.Count == 5, "Finley game starts with hand 8 (5 draws, 3 staged) and deck 5");
        Check(hand[0].Card.Id == "CS2_118" && hand[2].Card.Id == "CS2_118" && hand[6].Card.Id == "CS2_118",
            "five opening draws of the filler minion bracket the staged cards");
        Check(hand[3].Card.Id == "CS2_168" && hand[4].Card.Id == "CS2_120" && hand[5].Card.Id == "TSC_908",
            "the staged cards sit between the opening draws and the turn-start draws");
        LeagueCardsProof.Play(game, "CS2_118");
        LeagueCardsProof.Play(game, "CS2_118");
        LeagueCardsProof.Play(game, "CS2_118");
        LeagueCardsProof.Play(game, "CS2_118");
        LeagueCardsProof.Play(game, "CS2_118");
        Check(hand.Count == 3, "after playing out the draws the hand is CS2_168, CS2_120, Finley");
        Check(deck.Count == 5, "the deck has five cards");
        Check(deck[0].Card.Id == "CS2_121" && deck[1].Card.Id == "CS2_122",
            "deck bottom two are CS2_121 (bottom) and CS2_122 (above it)");
        int id168 = hand[0].Id, id120 = hand[1].Id;
        int idBottom = deck[0].Id, idAbove = deck[1].Id;
        LeagueCardsProof.Play(game, "TSC_908");

        // n = 2：牌库底两张进手牌（最底那张 CS2_121 落在最右），原手牌落到牌库底（最右那张 CS2_120 落在最底下）。
        Check(hand.Count == 2, "hand has two cards after the battlecry");
        Check(hand[0].Card.Id == "CS2_122" && hand[1].Card.Id == "CS2_121",
            "hand is CS2_122, CS2_121 from left to right after the battlecry");
        Check(hand[0].Id == idAbove && hand[1].Id == idBottom,
            "the deck's bottom two moved into the hand as the same entities");
        Check(deck.Count == 5, "deck still has five cards after the battlecry");
        Check(deck[0].Card.Id == "CS2_120" && deck[1].Card.Id == "CS2_168",
            "deck bottom is CS2_120 with CS2_168 above it");
        Check(deck[0].Id == id120 && deck[1].Id == id168,
            "the hand cards moved to the deck bottom as the same entities");

        // 场景二：手牌比牌库多（战吼时手 4 张、牌库 2 张）只换牌库里有的 2 张，其余手牌保留；
        // 交换前后手牌加牌库都是 6 张。
        var deckList2 = Deck("CS2_118", "CS2_118", "CS2_122", "CS2_124", "CS2_125", "CS2_127", "CS2_119");
        var game2 = LeagueCardsProof.NewGame(true, deckList2, deckList2,
            new[] { "TSC_908", "CS2_120" });
        var hand2 = game2.Player1.HandZone;
        var deck2 = game2.Player1.DeckZone;
        Check(hand2.Count == 7 && deck2.Count == 2, "second game starts with hand 7 (5 draws, 2 staged) and deck 2");
        Check(deck2[0].Card.Id == "CS2_119" && deck2[1].Card.Id == "CS2_127",
            "the battlecry deck bottom is CS2_119 with CS2_127 above it");
        LeagueCardsProof.Play(game2, "CS2_118");
        LeagueCardsProof.Play(game2, "CS2_118");
        Check(hand2.Count == 5, "after playing out the draws the hand is CS2_122, Finley, CS2_120, CS2_124, CS2_125");
        Check(hand2[0].Card.Id == "CS2_122" && hand2[1].Card.Id == "TSC_908" &&
            hand2[2].Card.Id == "CS2_120" && hand2[3].Card.Id == "CS2_124" && hand2[4].Card.Id == "CS2_125",
            "the battlecry hand is CS2_122, Finley, CS2_120, CS2_124, CS2_125 from left to right");
        int s2id122 = hand2[0].Id, s2id120 = hand2[2].Id, s2id124 = hand2[3].Id, s2id125 = hand2[4].Id;
        int deckBottomId = deck2[0].Id, deckAboveId = deck2[1].Id;
        LeagueCardsProof.Play(game2, "TSC_908");

        Check(hand2.Count == 4, "the hand keeps four cards when the deck is smaller");
        Check(deck2.Count == 2, "the deck still has two cards (only its cards were swapped)");
        Check(hand2.Count + deck2.Count == 6, "hand plus deck is six before and after the battlecry");
        Check(hand2[0].Id == deckAboveId && hand2[1].Id == deckBottomId,
            "the deck's two cards entered the hand as the same entities, bottom card rightmost");
        Check(hand2[2].Id == s2id124 && hand2[3].Id == s2id125,
            "the two surplus hand cards stayed, shifted right of the incoming deck cards");
        Check(deck2[0].Id == s2id120 && deck2[1].Id == s2id122,
            "the hand's leftmost two went to the deck bottom as the same entities, rightmost first");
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
