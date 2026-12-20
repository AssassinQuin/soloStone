using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 艾泽里特苦囚（WW_360，引擎文件 Sets/League/WW_360.cs）：4 费 2/3 的中立稀有随从，嘲讽，「战吼，快枪：
// 召唤一个本随从的复制。」一组断言：卡表数值（含快枪标签）、从手里打出现在场上两个苦囚（复制带嘲讽、
// 复制不再触发战吼）、不是打出来（直接召唤）不触发、我方战场满了不再召唤、这回合进手再打出（快枪口径）
// 也只有一个复制、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class AzeriteChainGangProof
{
    private const string Id = "WW_360";

    [GroupProof("card-WW_360")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        PlayingFromHandSummonsOneCopy();
        SummonedWithoutPlayingTriggersNothing();
        FullBoardSummonsNothing();
        DrawnThisTurnStillOneCopy();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && card[GameTag.BATTLECRY] == 1
            && card[GameTag.TAUNT] == 1,
            $"Azerite Chain Gang is a 4 mana 2/3 neutral rare with Taunt and a battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, taunt {card[GameTag.TAUNT]}");
        Check(card[(GameTag)2905] == 1, "the card row carries the Quickdraw keyword tag (2905)");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Battlecry and Quickdraw") && text.Contains("Summon a copy of this"), $"its text: {text}");
    }

    // 从手里打出：场上两个苦囚，复制也是 2/3 嘲讽；复制不再触发战吼（否则场上会有第三个）。
    private static void PlayingFromHandSummonsOneCopy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 2, $"playing the gang leaves exactly two minions on the board: {player.BoardZone.Count}");
        var copy = player.BoardZone[1];
        Check(copy.Card.Id == Id && copy.AttackDamage == 2 && copy.Health == 3 && copy[GameTag.TAUNT] == 1,
            $"the copy is a 2/3 with Taunt: {copy.AttackDamage}/{copy.Health}, taunt {copy[GameTag.TAUNT]}");
    }

    // 直接召唤（不打出）：战吼不发生，场上只有一个苦囚。
    private static void SummonedWithoutPlayingTriggersNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Id);
        Check(player.BoardZone.Count == 1, $"a summoned gang summons no copy: {player.BoardZone.Count} minion on the board");
    }

    // 我方战场满了（打出前已有 6 个）：打出来的苦囚占最后一个位置，复制不再出现。
    private static void FullBoardSummonsNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Id == Id) == 1,
            $"a full board holds the played gang only: {player.BoardZone.Count} minions, {player.BoardZone.Count(m => m.Card.Id == Id)} gangs");
    }

    // 快枪口径：这回合才进的手牌、从手里打出——结算同战吼，只有一个复制，不是两个。
    private static void DrawnThisTurnStillOneCopy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);   // SetHand 记进手回合：这张苦囚算这一回合进的手牌
        MechanicProof.Mana(player, 10);
        var gang = MechanicProof.InHand(player, Id);
        Check(SabberStoneCore.Actions.KeywordRules.EnteredHandThisTurn(gang), "the freshly armed gang entered the hand this turn (the Quickdraw premise)");
        MechanicProof.Play(player, gang);
        Check(player.BoardZone.Count == 2, $"the quickdraw play still summons exactly one copy: {player.BoardZone.Count} minions");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("azerite-chain-gang", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Azerite Chain Gang was played in the smoke games");
        Console.WriteLine($"  Azerite Chain Gang was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
