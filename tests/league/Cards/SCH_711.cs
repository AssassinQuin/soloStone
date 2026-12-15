using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 魔药始祖龙（SCH_711，引擎文件 Sets/League/SCH_711.cs）：8 费 8/8 的中立普通随从，龙/亡灵双种族，
// 「亡语：随机召唤一个法力值消耗为（7）的随从。」
// 一张牌一组断言：卡表数值和双种族、亡语召唤一只 7 费、满场不召唤、冒烟。
internal static class SCH_711Proof
{
    private const string Id = "SCH_711";

    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-SCH_711")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        OneSevenCost();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 8 && card[GameTag.ATK] == 8 && card[GameTag.HEALTH] == 8
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1
            && card.IsRace(Race.DRAGON) && card.IsRace(Race.UNDEAD),
            $"Plagued Protodrake is an 8 mana 8/8 neutral common Undead Dragon with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void OneSevenCost()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 8);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Cost == 7,
            $"a 7-Cost minion answered the Deathrattle: {Board(player)}");
    }

    private static void FullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers)
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull, $"full board: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 8);
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Cost == 7) == 2,
            $"the freed slot took one 7-Cost minion (the Golem filler is one too): {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("plagued-protodrake", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Plagued Protodrake was played in the smoke games");
        Console.WriteLine("  Plagued Protodrake was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
