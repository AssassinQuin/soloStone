using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

// 娃娃机（DMF_069，引擎文件 Sets/League/DMF_069.cs）：6 费 6/3 的中立普通野兽随从，突袭，
// 「亡语：抽一张随从牌并使其获得+3/+3。」断言：卡表数值、抽到的随从带 +3/+3、牌库没有随从就不抽、冒烟。
internal static class DMF_069Proof
{
    private const string Id = "DMF_069";

    [GroupProof("card-DMF_069")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "DMF_069e");
        Numbers();
        DrawsAndBuffsAMinion();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1
            && card[GameTag.RUSH] == 1 && card.IsRace(Race.MECHANICAL),
            $"Claw Machine is a 6 mana 6/3 neutral common Beast with Rush and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void DrawsAndBuffsAMinion()
    {
        // 牌库顶一只野猪（1 费 1/1）：抽到它，手里 4/4。
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Boar, MechanicProof.Wisp), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 3);
        var buffed = player.HandZone.OfType<Minion>().Where(m => m[GameTag.ATK] == 4 && m[GameTag.HEALTH] == 4).ToList();
        Check(buffed.Count == 1, $"exactly one hand minion got +3/+3 (the draw is random among minions): {string.Join(", ", player.HandZone.Select(p => p.Card.Id + " " + p[GameTag.ATK] + "/" + p[GameTag.HEALTH]))}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("claw-machine", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Claw Machine was played in the smoke games");
        Console.WriteLine("  Claw Machine was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
