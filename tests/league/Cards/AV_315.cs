// 超脱（AV_315，引擎文件 Sets/League/AV_315.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class DeliveranceProof
{
    private const string Id = "AV_315";
    private const string Salvation = "AV_315e2";
    private const string Raptor = MechanicProof.Raptor;   // 2 费 3/2
    private const string Taunt = MechanicProof.Taunt;     // 4 费 3/5 嘲讽
    private const string Wisp = MechanicProof.Wisp;       // 0 费 1/1

    [GroupProof("card-AV_315")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        NeedsAMinionTarget();
        DealsThreeToAMinion();
        ExactKillSummonsA33Copy();
        OverkillAndNonLethalSummonNothing();
        FullBoardSummonsNothing();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card[GameTag.ATK] == 0 && card[GameTag.HEALTH] == 0
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.COMMON,
            $"Deliverance is a 3 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} priest common: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Deal $3 damage to a minion. Honorable Kill: Summon a new 3/3"), $"its text: {text}");
        // 救赎（AV_315e2）是运行时构造的定义（REV_316e 的同一条）：在卡表里查得到、
        // 行为声明在卡表实例上、且没有联赛行。
        var salvation = Cards.FromId(Salvation);
        Check(salvation != null && salvation.Power != null && salvation.Implemented
            && !SabberStoneCore.Loader.LeagueFacts.HasCardTableRow(Salvation),
            "the Salvation enchantment declares its behaviour on the runtime card-table instance");
        Check(salvation.Type == CardType.ENCHANTMENT && salvation.Text.Contains("Attack and Health set to 3."),
            $"the Salvation enchantment carries the retail text: {salvation.Text}");
    }

    // 只能指定随从：英雄不是合法目标，没目标放不出去。
    private static void NeedsAMinionTarget()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        var foe = game.Player2;
        ProofScaffold.Summon(foe, Raptor);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);   // 3 费牌要有得付，选项生成才认它
        var options = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id));
        Check(options.Length > 0 && options.All(t => t.Target is Minion),
            $"Deliverance is offered only on minions ({options.Length} options)");
        Check(options.All(t => t.Target != foe.Hero), "the enemy hero is not a legal target");
    }

    // $3 伤害。
    private static void DealsThreeToAMinion()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        var minion = ProofScaffold.Summon(game.Player2, Taunt);   // 3/5
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), minion);
        Check(minion.Damage == 3, $"the minion took 3 damage: {minion.Damage}");
    }

    // 荣誉击杀：正好打死 → 自己场面召一个同名 3/3 的新复制（不带伤害，改名前的卡牌走救赎附魔）。
    private static void ExactKillSummonsA33Copy()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        var minion = ProofScaffold.Summon(game.Player2, Taunt);   // 3/5
        MechanicProof.Damage(game, minion, 2);                    // 剩 3 血：正好打死
        Check(minion.Health == 3, "the setup puts the minion at exactly 3 Health");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), minion);
        game.DeathProcessingAndAuraUpdate();
        Check(minion.Zone.Type == Zone.GRAVEYARD, "the minion died to the exact hit");
        var copy = player.BoardZone.Single(m => m.Card.Id == Taunt);
        Check(copy.Id != minion.Id, "the copy is a new entity");
        Check(copy.AttackDamage == 3 && copy.Health == 3,
            $"the copy is a 3/3: {copy.AttackDamage}/{copy.Health}");
        Check(ProofScaffold.Enchantments(copy, Salvation) == 1, "the Salvation enchantment sets its stats");
    }

    // 过度击杀（3 点打到 1 血剩 -2）与没打死（3 点打到 3/5 剩 2）都不召。
    private static void OverkillAndNonLethalSummonNothing()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        var raptor = ProofScaffold.Summon(game.Player2, Raptor);   // 3/2：3 点正好过度（打到 -1）
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), raptor);
        Check(game.Player1.BoardZone.IsEmpty, "an overkill summons nothing");

        game = ProofScaffold.NewGame(CardClass.PRIEST);
        player = game.Player1;
        var taunt = ProofScaffold.Summon(game.Player2, Taunt);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), taunt);
        Check(taunt.Zone.Type == Zone.PLAY && taunt.Health == 2, "a non-lethal hit leaves the minion alive");
        Check(game.Player1.BoardZone.IsEmpty, "a non-lethal hit summons nothing");
    }

    // 满场不召：自己场上 7 个随从时正好打死也不召。
    private static void FullBoardSummonsNothing()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        var minion = ProofScaffold.Summon(game.Player2, Raptor);
        for (int i = 0; i < 7; i++)
            ProofScaffold.Summon(player, Wisp);
        Check(player.BoardZone.Count == 7, "the setup fills my board");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), minion);
        Check(player.BoardZone.Count == 7, "with a full board the copy is not summoned");
    }

    private static void Smoke()
    {
        var deck = ProofScaffold.SmokeDeck(Cards.FromId("HERO_09").AssetId, "deliverance-smoke",
            new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        var run = MechanicProof.SmokeList("deliverance", deck, null, 8);
        Check(run.Played.GetValueOrDefault(Id) > 0, "Deliverance was played in the smoke games");
        Console.WriteLine($"  Deliverance was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
