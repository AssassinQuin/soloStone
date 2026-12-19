using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 伊瑞尔，希望信标（GDB_141，引擎文件 Sets/League/GDB_141.cs）：3 费 3/3 的圣骑士传说德莱尼随从，突袭，
// 「亡语：从一条更古老的时间线里获取三张不同的圣契！」
// 一张牌一组断言：卡表数值（3 费 3/3、德莱尼、圣骑、传说、突袭+亡语标签）、三个圣契进手牌
// （智慧 BT_025、公正 BT_011、希望 BT_024 各一张，wiki 裁定的固定三张，不是随机池）、
// 没有审判圣契 YOP_011、满手时烧掉只进得下的、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class GDB_141Proof
{
    private const string Id = "GDB_141";
    private const string Wisdom = "BT_025", Justice = "BT_011", Hope = "BT_024", Judgment = "YOP_011";

    [GroupProof("card-GDB_141")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Wisdom, Justice, Hope);
        Numbers();
        DeathrattleAddsTheThreeLibrams();
        FullHandBurns();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 3 && card[GameTag.ATK] == 3
            && card[GameTag.HEALTH] == 3 && card.Class == CardClass.PALADIN && card.Rarity == Rarity.LEGENDARY
            && card.IsRace(Race.DRAENEI) && card[GameTag.RUSH] == 1 && card[GameTag.DEATHRATTLE] == 1,
            $"Yrel, Beacon of Hope is a 3 mana 3/3 Paladin legendary Draenei with Rush and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        foreach (var (id, name) in new[] { (Wisdom, "Wisdom"), (Justice, "Justice"), (Hope, "Hope") })
            Check(Cards.FromId(id).Type == CardType.SPELL && Cards.FromId(id).Class == CardClass.PALADIN,
                $"the Libram of {name} is a Paladin spell");
    }

    // 亡语进手牌的正好是那三张圣契、各一张；没有审判圣契（wiki 裁定它永远不会生成）。
    private static void DeathrattleAddsTheThreeLibrams()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var yrel = player.BoardZone.First(m => m.Card.Id == Id);
        Check(yrel.IsRush, "Yrel has Rush in play");
        Check(player.HandZone.Count == 0, "the hand is empty before the deathrattle");
        MechanicProof.Damage(game, yrel, 3);
        var hand = player.HandZone.Select(c => c.Card.Id).OrderBy(id => id).ToArray();
        Check(player.HandZone.Count == 3 && hand.SequenceEqual(new[] { Justice, Hope, Wisdom }.OrderBy(id => id).ToArray()),
            "the deathrattle adds one Libram of Wisdom, Justice and Hope: " + string.Join(", ", hand));
        Check(!hand.Contains(Judgment), "the Libram of Judgment is never generated");
    }

    // 满手前一步：九张法术占着手，亡语只进得下一张（第一张智慧），后两张烧掉。
    private static void FullHandBurns()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        // 手牌塞九张经典法术，留一个空位。
        MechanicProof.SetHand(player, "CS2_029", "CS2_024", "CS2_025", "CS2_023", "CS2_027",
            "CS2_093", "CS2_087", "CS2_084", "CS2_029");
        game.DeathProcessingAndAuraUpdate();
        var yrel = LeagueCardsProof.Summon(player, Id);
        Check(player.HandZone.Count == 9 && !player.HandZone.IsFull, "the hand holds nine spells when Yrel dies");
        MechanicProof.Damage(game, yrel, 3);
        Check(player.HandZone.Count == 10 && player.HandZone.IsFull
            && player.HandZone.Count(c => c.Card.Id == Wisdom) == 1
            && player.HandZone.All(c => c.Card.Id != Justice && c.Card.Id != Hope),
            $"only the first Libram fits: {player.HandZone.Count} cards, Wisdom in, Justice and Hope burnt");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("yrel-beacon-of-hope",
            new[] { Id, Wisdom, Justice, Hope }.Concat(MechanicProof.Classics.Take(11)).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Yrel was played in the smoke games");
        Console.WriteLine("  Yrel was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
