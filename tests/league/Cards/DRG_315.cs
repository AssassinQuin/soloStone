using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

// 森然巨化（DRG_315，引擎文件 Sets/League/DRG_315.cs，登记在 LeagueCards.cs）：0 费德鲁伊自然法术，
// 「使你牌库中的所有随从牌获得+2/+2，且法力值消耗增加（1）点（最高不超过10点）。」
// 一张牌一组断言：有行为（DRG_315、DRG_315e、DRG_315e2）、卡表数值、牌库随从 +2/+2 且费用 +1（10 费封顶不挂 +1）、
// 法术牌不动、两连发封顶不变、抽出来打出去读到 +2/+2 和新费用、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DRG_315Proof
{
    private const string Id = "DRG_315";

    [GroupProof("card-DRG_315")]
    internal static void Run()
    {
        // 没有带指纹的联赛行，挂不了 [LeagueCard]，LeagueVersions 里没有它：登记唯一由卡表加载成功本身担保
        // （登记两份会让整张卡表加载不了），照 ULD_208/ULD_177 的 proof 直接断言行为在。
        var card = Cards.FromId(Id);
        Check(card.Implemented && card.Power?.PowerTask != null, "Embiggen has a behaviour: a spell Power");
        Check(Cards.FromId("DRG_315e").Implemented && Cards.FromId("DRG_315e").Power?.Enchant != null,
            "the stats enchantment DRG_315e has a behaviour");
        Check(Cards.FromId("DRG_315e2").Implemented && Cards.FromId("DRG_315e2").Power?.Enchant != null,
            "the cost enchantment DRG_315e2 has a behaviour");
        Numbers();
        BuffsDeckAndCapsCost();
        LeavesNonMinionsAlone();
        DrawsIntoPlay();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 0 && card.Class == CardClass.DRUID
            && card.Rarity == Rarity.EPIC,
            $"Embiggen is a 0 cost Druid epic spell: {card.Cost} mana, {card.Class}, {card.Rarity}");
    }

    // 牌库放 2 费的淡水鳄（2/3）和 10 费的瓦里安·乌瑞恩（AT_072，6/8）：打出森然巨化后淡水鳄 4/5 费 3，
    // 瓦里安 +2/+2 费还是 10；第二发再 +1/+1 和 +1 费，10 费封顶不变。
    private static void BuffsDeckAndCapsCost()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Id);
        LeagueCardsProof.PutOnTop(player, "CS2_120", "AT_072");
        var croc = player.DeckZone.First(p => p.Card.Id == "CS2_120");
        var giant = player.DeckZone.First(p => p.Card.Id == "AT_072");
        Check(croc.Cost == 2 && giant.Cost == 10,
            $"the deck starts with a 2 cost crocolisk and a 10 cost Varian Wrynn: {croc.Cost}/{giant.Cost}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(p => p.Card.Id == Id));
        Check(croc[GameTag.ATK] == 4 && croc[GameTag.HEALTH] == 5,
            $"the crocolisk is embiggened: {croc[GameTag.ATK]}/{croc[GameTag.HEALTH]}");
        Check(giant[GameTag.ATK] == giant.Card[GameTag.ATK] + 2 && giant[GameTag.HEALTH] == giant.Card[GameTag.HEALTH] + 2,
            $"Varian Wrynn gets +2/+2 while his cost stays capped at 10: {giant[GameTag.ATK]}/{giant[GameTag.HEALTH]}, cost {giant.Cost}");
        Check(croc.Cost == 3 && giant.Cost == 10,
            $"the crocolisk costs (1) more and Varian Wrynn is capped at 10: {croc.Cost}/{giant.Cost}");
        MechanicProof.Play(player, player.HandZone.First(p => p.Card.Id == Id));
        Check(croc[GameTag.ATK] == 6 && croc.Cost == 4 && giant.Cost == 10,
            $"a second Embiggen adds again and keeps the cap: {croc[GameTag.ATK]}, {croc.Cost}/{giant.Cost}");
    }

    // 牌库里没有随从（30 张火球）：法术什么都不动，火球还是 4 费。
    private static void LeavesNonMinionsAlone()
    {
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId("CS2_029"), 30), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.DeckZone.All(p => p.Cost == 4 && p[GameTag.ATK] == 0 && p[GameTag.HEALTH] == 0),
            "the spells in the deck are untouched: still 4 cost, no stats");
    }

    // 抽出来再打出去：费用跟着牌走，进场读到 4/5。
    private static void DrawsIntoPlay()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        LeagueCardsProof.PutOnTop(player, "CS2_120");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        new DrawTask(1).Process(game, player, null, null, null);
        var drawn = player.HandZone.Single(p => p.Card.Id == "CS2_120");
        Check(drawn.Cost == 3 && drawn[GameTag.ATK] == 4 && drawn[GameTag.HEALTH] == 5,
            $"the drawn crocolisk keeps 4/5 at cost 3: {drawn[GameTag.ATK]}/{drawn[GameTag.HEALTH]}, {drawn.Cost}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, drawn);
        var onBoard = player.BoardZone[0];
        Check(onBoard.Card.Id == "CS2_120" && onBoard.AttackDamage == 4 && onBoard.Health == 5,
            $"it enters play as a 4/5: {onBoard.AttackDamage}/{onBoard.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("embiggen", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Embiggen was played in the smoke games");
        Console.WriteLine("  Embiggen was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
