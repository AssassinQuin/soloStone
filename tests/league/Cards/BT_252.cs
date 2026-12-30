// 复苏（BT_252，引擎文件 Sets/League/BT_252.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class RenewProof
{
    private const string Id = "BT_252";
    private const string Taunt = MechanicProof.Taunt;   // 4 费 3/5 嘲讽

    [GroupProof("card-BT_252")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        NeedsATarget();
        HealsThreeHealth();
        DiscoversASpell();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1 && card[GameTag.ATK] == 0 && card[GameTag.HEALTH] == 0
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.COMMON,
            $"Renew is a 1 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} priest common: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Restore #3 Health. Discover a spell."), $"its text: {text}");
    }

    // 目标必需：任意角色都能指（含对方英雄），但没有目标放不出去。
    private static void NeedsATarget()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        ProofScaffold.Summon(player, Taunt);
        MechanicProof.SetHand(player, Id);
        var options = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id));
        Check(options.Length > 0 && options.All(t => t.Target != null),
            $"Renew is offered only with a target ({options.Length} options)");
        Check(options.Any(t => t.Target == game.Player2.Hero), "the enemy hero is a legal target");
    }

    // 回 3 点生命：随从封顶回满，英雄也回 3。
    private static void HealsThreeHealth()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        var minion = ProofScaffold.Summon(player, Taunt);   // 3/5
        MechanicProof.Damage(game, minion, 3);              // 剩 2 血：回 3 封顶回满
        Check(minion.Health == 2, "the setup puts the minion at 2 Health");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), minion);
        Check(minion.Damage == 0, $"the minion is healed to full: {minion.Damage} damage left");

        game = ProofScaffold.NewGame(CardClass.PRIEST);
        player = game.Player1;
        MechanicProof.Damage(game, player.Hero, 3);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), player.Hero);
        Check(player.Hero.Damage == 0, $"the hero is healed by 3: {player.Hero.Damage} damage left");
    }

    // 发现一张法术牌：挂起的选择给 3 个选项，全是法术；选中的那张进手牌。
    private static void DiscoversASpell()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        ProofScaffold.Summon(player, Taunt);
        MechanicProof.Damage(game, player.BoardZone.Single(m => m.Card.Id == Taunt), 1);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id),
            player.BoardZone.Single(m => m.Card.Id == Taunt));
        Check(MechanicProof.PendingOptions(game, player) == 3,
            $"the discover offers 3 options: {MechanicProof.PendingOptions(game, player)}");
        var offers = game.GetPendingDecisions()
            .First(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options)
            .Options.Select(o => (IPlayable)game.IdEntityDic[o.EntityId]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.SPELL), "every discover option is a spell");
        var picked = MechanicProof.Answer(game, player);
        Check(player.HandZone.Any(c => c.Card.Id == picked.Card.Id), "the discovered spell joins the hand");
    }

    private static void Smoke()
    {
        var deck = ProofScaffold.SmokeDeck(Cards.FromId("HERO_09").AssetId, "renew-smoke",
            new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        var run = MechanicProof.SmokeList("renew", deck, null, 8);
        Check(run.Played.GetValueOrDefault(Id) > 0, "Renew was played in the smoke games");
        Console.WriteLine($"  Renew was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
