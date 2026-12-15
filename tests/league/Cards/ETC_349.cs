using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 过气明星（ETC_349，引擎文件 Sets/League/ETC_349.cs）：6 费 5/5 的中立史诗亡灵随从，
// 「亡语：随机召唤一个来自过去的法力值消耗为（5）的随从。」
// 一张牌一组断言：卡表数值和亡灵、亡语召唤一只 5 费（「来自过去」的池，PoolScope.Past）、满场不召唤、冒烟。
internal static class ETC_349Proof
{
    private const string Id = "ETC_349";

    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-ETC_349")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        OnePastFiveCost();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.EPIC && card[GameTag.DEATHRATTLE] == 1
            && card.IsRace(Race.UNDEAD),
            $"Unpopular Has-Been is a 6 mana 5/5 neutral epic Undead with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void OnePastFiveCost()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 5);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Cost == 5,
            $"a 5-Cost minion from the past answered the Deathrattle: {Board(player)}");
    }

    private static void FullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers)
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull, $"full board: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 5);
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Cost == 5) == 1,
            $"the freed slot takes exactly one 5-Cost minion: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("unpopular-has-been", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Unpopular Has-Been was played in the smoke games");
        Console.WriteLine("  Unpopular Has-Been was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
