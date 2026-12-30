// 夜影花茶（VAC_404，引擎文件 Sets/League/VAC_404.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class NightshadeTeaProof
{
    private const string Id = "VAC_404";
    private const string Second = "VAC_404t1";
    private const string Last = "VAC_404t2";
    private const string Raptor = MechanicProof.Raptor;   // 2 费 3/2
    private const string Taunt = MechanicProof.Taunt;     // 4 费 3/5 嘲讽

    [GroupProof("card-VAC_404")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        NeedsAMinionTarget();
        DealsTwoAndTwoAndPoursTheSecondCup();
        TheChainEndsAtTheLastDrink();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1 && card[GameTag.ATK] == 0 && card[GameTag.HEALTH] == 0
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.RARE,
            $"Nightshade Tea is a 1 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} priest rare: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Deal $2 damage to a minion. Deal $2 damage to your hero. <i>(3 Drinks left!)</i>"), $"its text: {text}");
    }

    // 只能指定随从（敌我都行，重演真局里第二杯打的是自己场的随从）；没目标放不出去。
    private static void NeedsAMinionTarget()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        var foe = game.Player2;
        var mine = ProofScaffold.Summon(player, Taunt);
        ProofScaffold.Summon(foe, Raptor);
        MechanicProof.SetHand(player, Id);
        var options = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id));
        Check(options.Length > 0 && options.All(t => t.Target is Minion),
            $"Nightshade Tea is offered only on minions ({options.Length} options)");
        Check(options.Any(t => t.Target == mine), "my own minions are legal targets too");
        Check(options.All(t => t.Target != foe.Hero), "heroes are not legal targets");
    }

    // 第一杯：随吃 2、自己英雄吃 2，第二杯（还剩 2 杯）进手牌。
    private static void DealsTwoAndTwoAndPoursTheSecondCup()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        var minion = ProofScaffold.Summon(game.Player2, Taunt);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), minion);
        Check(minion.Damage == 2, $"the minion took 2 damage: {minion.Damage}");
        Check(player.Hero.Damage == 2, $"my hero took 2 damage: {player.Hero.Damage}");
        Check(ProofScaffold.CountIn(player, Second) == 1, "the 2-Drinks cup is poured into the hand");
    }

    // 3 杯 → 2 杯 → 最后一杯：逐杯打出，最后一杯打完手里再没有夜影花茶。
    private static void TheChainEndsAtTheLastDrink()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        var foe = game.Player2;
        var enemy = ProofScaffold.Summon(foe, Taunt);
        var mine = ProofScaffold.Summon(player, Taunt);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), enemy);
        Check(ProofScaffold.CountIn(player, Second) == 1, "the first cup pours the second one");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Second), mine);
        Check(ProofScaffold.CountIn(player, Last) == 1, "the second cup pours the last one");
        MechanicProof.Mana(player, 10);
        int handSize = player.HandZone.Count;
        MechanicProof.Play(player, MechanicProof.InHand(player, Last), enemy);
        Check(player.HandZone.Count == handSize - 1,
            $"the last drink pours nothing: hand went {handSize} to {player.HandZone.Count}");
        Check(!player.HandZone.Any(c => c.Card.Id.StartsWith("VAC_404")), "no Nightshade Tea is left in the hand");
    }

    private static void Smoke()
    {
        var deck = ProofScaffold.SmokeDeck(Cards.FromId("HERO_09").AssetId, "nightshade-smoke",
            new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        var run = MechanicProof.SmokeList("nightshade", deck, null, 8);
        Check(run.Played.GetValueOrDefault(Id) > 0, "Nightshade Tea was played in the smoke games");
        Console.WriteLine($"  Nightshade Tea was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
