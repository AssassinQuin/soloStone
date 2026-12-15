using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 沉睡者伊瑟拉（LEG_CS3_033，引擎文件 Sets/League/LEG_CS3_033.cs，登记在 LeagueCards.cs）：9 费 4/12 的中立传说龙，
// 「战吼：将每种梦境牌各一张置入你的手牌。」
// 一张牌一组断言：有行为、卡表数值、五种梦境牌（DREAM_01 到 DREAM_05，引擎里已有行为）各一张进手、
// 满手时五张全烧掉、伊瑟拉本体是 4/12、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LEG_CS3_033Proof
{
    private const string Id = "LEG_CS3_033";
    private static readonly string[] Dreams = { "DREAM_01", "DREAM_02", "DREAM_03", "DREAM_04", "DREAM_05" };

    [GroupProof("card-LEG_CS3_033")]
    internal static void Run()
    {
        // 没有带指纹的联赛行，挂不了 [LeagueCard]，LeagueVersions 里没有它：登记唯一由卡表加载成功本身担保，
        // 照 ULD_208/ULD_177 的 proof 直接断言行为在。
        var card = Cards.FromId(Id);
        Check(card.Implemented && card.Power?.PowerTask != null, "Ysera the Dreamer has a behaviour: a Battlecry Power");
        Numbers();
        AddsAllFiveDreams();
        FullHandBurns();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 9 && card[GameTag.ATK] == 4
            && card[GameTag.HEALTH] == 12 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY
            && card[GameTag.CARDRACE] == (int)Race.DRAGON && card[GameTag.BATTLECRY] == 1,
            $"Ysera the Dreamer is a 9 mana 4/12 neutral legendary Dragon with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 空手打伊瑟拉：五种梦境牌各一张在手，伊瑟拉本体 4/12 上场。
    private static void AddsAllFiveDreams()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        foreach (string dream in Dreams)
            Check(Cards.FromId(dream).Implemented, dream + " is one of the five Dream cards with a behaviour");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var hand = MechanicProof.Hand(player);
        Check(hand.Length == 5 && hand.Distinct().Count() == 5 && Dreams.All(id => hand.Contains(id)),
            $"one of each Dream card is in the hand: {string.Join(", ", hand)}");
        var ysera = player.BoardZone[0];
        Check(ysera.Card.Id == Id && ysera.AttackDamage == 4 && ysera.Health == 12,
            $"Ysera the Dreamer herself is a 4/12 on the board: {ysera.AttackDamage}/{ysera.Health}");
    }

    // 满手（伊瑟拉加九张经典牌）：打出去腾出一个位子，进一张梦境牌，其余四张在路上烧掉。
    private static void FullHandBurns()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, new[] { Id }.Concat(MechanicProof.Classics.Take(9)).ToArray());
        var before = MechanicProof.Hand(player);
        Check(before.Length == 10 && !before.Any(id => Dreams.Contains(id)), "the hand is full without any Dream card");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var hand = MechanicProof.Hand(player);
        Check(hand.Length == 10 && hand.Take(9).SequenceEqual(before.Skip(1)) && Dreams.Contains(hand[9]),
            $"a full hand fits exactly one Dream card and burns the other four: last is {hand[9]}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("ysera-the-dreamer", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Ysera the Dreamer was played in the smoke games");
        Console.WriteLine("  Ysera the Dreamer was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
