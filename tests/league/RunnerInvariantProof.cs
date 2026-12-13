using System;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 模拟器每一步之后查的不变量（sim/league/Runner.cs 的 Invariants）：0 血还在场上的随从，标着「待销毁」、又在等一个选择的时候不算错。
// 2026-12-13 法师的冒烟局（种子 38）翻出来的：冰霜打击（RLK_025）打死随从以后先开发现、选择答完才清场（零售的次序，见 FrostStrike.cs），
// 这个等待是旧式的选择（Controller.Choice），不在 Resolution 的可挂起效果里，不变量原来只认后一种。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RunnerInvariantProof
{
    [GroupProof("runner-invariant")]
    internal static void Run()
    {
        ADeadMinionWaitingForAChoice();
        ACardListedWhereItIsNotIsReported();
        Console.WriteLine("PASS runner invariant: a dead minion that waits for a choice is left alone, one that waits for nothing is reported;"
            + " a card a deck or hand lists while it is elsewhere is reported");
    }

    // 牌库或手牌的列表里列着一张不在这里的牌：报出来。引擎的 Add 不会把牌从原来的区域摘掉（PITFALLS），哪一条路召唤牌的时候
    // 忘了先摘，牌库里就留下一张「幽灵」（2026-12-13：Madam Goya 召唤的黄金狗头人带着旧伤被再次抽到）。这里直接往牌库里加一张
    // 手牌，不把它从手牌里摘掉。
    private static void ACardListedWhereItIsNotIsReported()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Check(Invariants.Check(game).Count == 0, "a fresh game has no problem: " + string.Join("; ", Invariants.Check(game)));
        var card = player.HandZone[0];
        player.DeckZone.Add(card);
        var problems = Invariants.Check(game);
        Check(problems.Count == 1 && problems[0].Contains($"hand lists {card.Card.Id}#{card.Id}, which is in DECK"),
            "a card the hand lists while the deck holds it is one problem: " + string.Join("; ", problems));
    }

    // 猎人英雄（不是死骑）用冰霜打击打死自己的 2/3：随从标着待销毁留在场上，发现开着；答完以后它进了墓地。
    private static void ADeadMinionWaitingForAChoice()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        var victim = LeagueCardsProof.Summon(player, "CS2_120");      // 河流鳄鱼 2/3
        MechanicProof.SetHand(player, "RLK_025");
        MechanicProof.Play(player, MechanicProof.InHand(player, "RLK_025"), victim);
        Check(victim.Zone == player.BoardZone && victim.Health == 0 && ((IPlayable)victim).ToBeDestroyed
            && MechanicProof.PendingOptions(game, player) == 3 && !game.Resolution.HasSuspendedEffect,
            $"Frost Strike opens the discover before the death cleanup: {victim.Health} health in {victim.Zone}, "
            + $"{MechanicProof.PendingOptions(game, player)} offers");
        Check(Invariants.Check(game).Count == 0,
            "a dead minion that waits for the open choice is not a problem: " + string.Join("; ", Invariants.Check(game)));
        MechanicProof.Answer(game, player);
        Check(victim.Zone == player.GraveyardZone && Invariants.Check(game).Count == 0,
            $"the minion is cleaned up once the choice is answered: {victim.Zone}");

        // 没有等待的 0 血随从照样要报：直接扣血、不结算。
        var other = LeagueCardsProof.Summon(player, "CS2_120");
        other.TakeDamage(Entity.FromCard(player, Cards.FromId(MechanicProof.Wisp)), 3);
        var problems = Invariants.Check(game);
        Check(problems.Count == 1 && problems[0].Contains("keeps CS2_120 on the board at 0 health"),
            "a minion at 0 health with nothing pending is still reported: " + string.Join("; ", problems));
        game.DeathProcessingAndAuraUpdate();
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
