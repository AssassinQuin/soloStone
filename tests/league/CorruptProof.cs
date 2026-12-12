using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 腐化（Actions/HandProgressRules 的 HigherCostPlayed）的规则，一条一个场景；规则出处写在 HandProgressRules.AfterCardPlayed 的说明里，
// 最后一段是冒烟局。提克特斯的数值在 tests/league/Cards/DMF_118.cs。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CorruptProof
{
    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    private const string Tickatus = "DMF_118";       // 6 费 8/8，腐化
    private const string Corrupted = "DMF_118t";

    [GroupProof("corrupt")]
    internal static void Run()
    {
        HigherCostPlayed();
        SameOrLowerDoesNot();
        CurrentCostsOnBothSides();
        OpponentsPlaysDoNotCount();
        NotWhileInDeck();
        KeepsEnchantments();
        CorruptedStays();
        Smoke();
    }

    private static void HigherCostPlayed()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Tickatus, MechanicProof.Golem);
        var tickatus = MechanicProof.InHand(player, Tickatus);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Golem));
        var corrupted = MechanicProof.InHand(player, Corrupted);
        Check(corrupted.Id == tickatus.Id && player.BoardZone[0].Card.Id == MechanicProof.Golem && player.RemainingMana == 3,
            "after a 7-cost card is played the 6-cost Corrupt card in hand is its Corrupted version");
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Corrupted }), "it is the same card in hand: " + string.Join(",", MechanicProof.Hand(player)));
    }

    private static void SameOrLowerDoesNot()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Tickatus, MechanicProof.Ogre, MechanicProof.Raptor);
        var tickatus = MechanicProof.InHand(player, Tickatus);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Ogre));
        Check(tickatus.Zone.Type == Zone.HAND && tickatus.Card.Id == Tickatus, "a card of the same cost does not corrupt it");
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Raptor));
        Check(tickatus.Zone.Type == Zone.HAND && tickatus.Card.Id == Tickatus, "a cheaper card does not corrupt it");
    }

    // 两边都看当时的费用。
    private static void CurrentCostsOnBothSides()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Tickatus, MechanicProof.Golem);
        var tickatus = MechanicProof.InHand(player, Tickatus);
        var golem = MechanicProof.InHand(player, MechanicProof.Golem);
        CostRules.AddModifier((Playable)golem, EffectOperator.SUB, 1);          // 7 费减到 6
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, golem);
        Check(tickatus.Zone.Type == Zone.HAND && tickatus.Card.Id == Tickatus, "the played card counts at its current cost: a 7-cost discounted to 6 does not corrupt it");

        MechanicProof.SetHand(player, Tickatus);
        var discounted = MechanicProof.InHand(player, Tickatus);
        CostRules.AddModifier((Playable)discounted, EffectOperator.SUB, 1);     // 6 费减到 5
        Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId(MechanicProof.Ogre)));
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Ogre));
        Check(MechanicProof.InHand(player, Corrupted).Id == discounted.Id, "the Corrupt card counts at its current cost: discounted to 5, a 6-cost card corrupts it");
    }

    private static void OpponentsPlaysDoNotCount()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.SetHand(player, Tickatus);
        var tickatus = MechanicProof.InHand(player, Tickatus);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(enemy, MechanicProof.Golem);
        MechanicProof.Mana(enemy, 10);
        MechanicProof.Play(enemy, MechanicProof.InHand(enemy, MechanicProof.Golem));
        Check(tickatus.Zone.Type == Zone.HAND && tickatus.Card.Id == Tickatus, "the opponent playing a 7-cost card does not corrupt it");
    }

    private static void NotWhileInDeck()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Tickatus);
        MechanicProof.SetHand(player, MechanicProof.Golem);                      // 换手牌：原来手里的挪到牌库底
        var inDeck = player.DeckZone.Single(c => c.Card.Id == Tickatus);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Golem));
        Check(inDeck.Zone.Type == Zone.DECK && inDeck.Card.Id == Tickatus, "in the deck it is not corrupted");
    }

    private static void KeepsEnchantments()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Tickatus, MechanicProof.Golem);
        var tickatus = MechanicProof.InHand(player, Tickatus);
        CostRules.AddModifier((Playable)tickatus, EffectOperator.SUB, 1);       // 6 费减到 5
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Golem));
        Check(MechanicProof.InHand(player, Corrupted).Cost == 5, "the Corrupted card keeps the (1) discount: costs " + MechanicProof.InHand(player, Corrupted).Cost);
    }

    private static void CorruptedStays()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Tickatus, MechanicProof.Golem);
        var tickatus = MechanicProof.InHand(player, Tickatus);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Golem));
        var corrupted = MechanicProof.InHand(player, Corrupted);
        Generic.ShuffleIntoDeck(player, null, corrupted);
        Generic.Draw(player, player.DeckZone.ToList().IndexOf(corrupted));
        Check(corrupted.Zone.Type == Zone.HAND && corrupted.Card.Id == Corrupted, "shuffled back and drawn again it stays Corrupted");
    }

    // 冒烟：提克特斯加经典牌，贪心策略打对镜子。局局打完，提克特斯被打出过；数一下实战里腐化了几张。
    private static void Smoke()
    {
        var corrupted = new HashSet<string>();
        var run = MechanicProof.Smoke("corrupt", new[] { Tickatus }.Concat(MechanicProof.Classics).ToArray(), (game, task, smoke) => {
            for (int side = 0; side < 2; side++)
                foreach (var card in (side == 0 ? game.Player1 : game.Player2).HandZone)
                    if (card.Card.Id == Corrupted) corrupted.Add(side + ":" + card.Id);
        });
        int plays = run.Played.GetValueOrDefault(Tickatus) + run.Played.GetValueOrDefault(Corrupted);
        Check(plays > 0, "Tickatus was played");
        Console.WriteLine($"  corrupted in play: {corrupted.Count}; Tickatus plays {run.Played.GetValueOrDefault(Tickatus)}, Corrupted plays {run.Played.GetValueOrDefault(Corrupted)}");
    }
}
