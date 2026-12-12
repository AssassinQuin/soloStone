using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 绽放（Actions/HandProgressRules 的 OwnerTurnEnds）的规则，一条一个场景；最后一段是冒烟局。两张雪莲的数值在
// tests/league/Cards/TTN_930.cs。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BlossomProof
{
    private const string Seedling = "TTN_930";     // 雪莲幼苗：3 回合后绽放
    private const string Blossom = "TTN_930t";

    [GroupProof("blossom")]
    internal static void Run()
    {
        CountsOwnTurnEnds();
        NotWhileInDeck();
        Smoke();
    }

    // 在手里每经过自己的一个回合结束数一次；对面回合的结束不数；数到 0 换成绽放版（同一张牌）。
    private static void CountsOwnTurnEnds()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Seedling);
        var seedling = MechanicProof.InHand(player, Seedling);
        Check(Left(seedling) == 3, $"it starts at 3: {Left(seedling)}");
        MechanicProof.EndTurn(player);
        Check(Left(seedling) == 2, $"the end of the owner's turn counts: {Left(seedling)}");
        MechanicProof.EndTurn(game.Player2);
        Check(Left(seedling) == 2, $"the end of the opponent's turn does not: {Left(seedling)}");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(Left(seedling) == 1, $"two of the owner's turns: {Left(seedling)}");
        MechanicProof.EndTurn(player);
        var blossom = player.HandZone.Single(c => c.Id == seedling.Id);
        Check(blossom.Card.Id == Blossom && player.HandZone.Count(c => c.Card.Id == Blossom) == 1 && player.HandZone.Count(c => c.Card.Id == Seedling) == 0,
            $"after three of the owner's turns it is the Blossomed card: {string.Join(",", MechanicProof.Hand(player))}");
    }

    // 在牌库里不数。
    private static void NotWhileInDeck()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Seedling);
        MechanicProof.SetHand(player, MechanicProof.Wisp);          // 换手牌：原来手里的挪到牌库底
        var inDeck = player.DeckZone.Single(c => c.Card.Id == Seedling);
        for (int i = 0; i < 3; i++) { MechanicProof.EndTurn(player); MechanicProof.EndTurn(game.Player2); }
        Check(inDeck.Zone.Type == Zone.DECK && inDeck.Card.Id == Seedling && Left(inDeck) == 3,
            $"in the deck it does not count down: {inDeck.Card.Id}, left {Left(inDeck)}");
    }

    // 冒烟：雪莲幼苗加经典牌，贪心策略打对镜子。局局打完，幼苗被打出过；数一下实战里绽放了几张。
    private static void Smoke()
    {
        var blossomed = new HashSet<string>();
        var run = MechanicProof.Smoke("blossom", new[] { Seedling }.Concat(MechanicProof.Classics).ToArray(), (game, task, smoke) => {
            for (int side = 0; side < 2; side++)
                foreach (var card in (side == 0 ? game.Player1 : game.Player2).HandZone)
                    if (card.Card.Id == Blossom) blossomed.Add(side + ":" + card.Id);
        });
        Check(run.Played.GetValueOrDefault(Seedling) + run.Played.GetValueOrDefault(Blossom) > 0, "Frost Lotus Seedling was played");
        Console.WriteLine($"  blossomed in play: {blossomed.Count}; plays: seedling {run.Played.GetValueOrDefault(Seedling)}, blossom {run.Played.GetValueOrDefault(Blossom)}");
    }

    private static int Left(IPlayable card) => card[GameTag.TAG_SCRIPT_DATA_NUM_1];
    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
