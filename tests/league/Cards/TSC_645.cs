using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 积雷母舰（TSC_645，引擎文件 Sets/League/TSC_645.cs）：6 费 5/4 的中立稀有机械随从，突袭，
// 「亡语：随机召唤两个法力值消耗小于或等于（3）点的机械。」
// 一张牌一组断言：卡表数值、两只都是 3 费及以下的机械、满场时一只都不召唤、冒烟。
internal static class TSC_645Proof
{
    private const string Id = "TSC_645";

    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-TSC_645")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        TwoCheapMechs();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.RUSH] == 1
            && card.IsRace(Race.MECHANICAL),
            $"Stormcoil Mothership is a 6 mana 5/4 neutral rare Mech with Rush and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void TwoCheapMechs()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.BoardZone.Count == 2 && player.BoardZone.All(m => m.Card.Cost <= 3 && m.Card.IsRace(Race.MECHANICAL)),
            $"two Mechs that cost (3) or less answered the Deathrattle: {Board(player)}");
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
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Id == Id) == 0,
            $"nothing summoned on a full board: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("stormcoil-mothership", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Stormcoil Mothership was played in the smoke games");
        Console.WriteLine("  Stormcoil Mothership was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
