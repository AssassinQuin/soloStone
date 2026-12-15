using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 羁押装置（TTN_700，引擎文件 Sets/League/TTN_700.cs）：7 费 6/6 的中立普通机械随从，磁力，
// 「亡语：随机召唤一个法力值消耗为（8）的随从。」
// 一张牌一组断言：卡表数值和磁力、单独打出时亡语召唤一只 8 费、并到右边的机械身上时那台机械吃到攻血、满场不召唤、冒烟。
internal static class TTN_700Proof
{
    private const string Id = "TTN_700";

    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-TTN_700")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "TTN_700e1");
        Numbers();
        StandaloneDeathSummons();
        MergesIntoTheRight();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 7 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1
            && card[GameTag.MODULAR] == 1 && card.IsRace(Race.MECHANICAL),
            $"Containment Unit is a 7 mana 6/6 neutral common Mech with Magnetic and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, MODULAR {card[GameTag.MODULAR]}");
    }

    // 单独打出（场上没有机械可并）：6/6 正常入场，死时召唤一只 8 费。
    private static void StandaloneDeathSummons()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].AttackDamage == 6 && player.BoardZone[0].Health == 6,
            $"played standalone as a 6/6: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Cost == 8,
            $"an 8-Cost minion answered the Deathrattle: {Board(player)}");
    }

    // 右边摆一台机械再打出：并上去，机械的攻血增加（磁力的合并），身上的亡语还在。
    private const string Mech = "GVG_044";

    private static void MergesIntoTheRight()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Mech);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.Count == 1, $"a Mech on the right: {Board(player)}");
        int attackBefore = player.BoardZone[0].AttackDamage;
        int healthBefore = player.BoardZone[0].Health;
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 1
            && player.BoardZone[0].AttackDamage == attackBefore + 6 && player.BoardZone[0].Health == healthBefore + 6,
            $"merged into the Mech: {attackBefore}/{healthBefore} -> {player.BoardZone[0].AttackDamage}/{player.BoardZone[0].Health}");
        MechanicProof.Damage(game, player.BoardZone[0], healthBefore + 6);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Cost == 8,
            $"the merged Mech's Deathrattle still summons an 8-Cost minion: {Board(player)}");
    }

    private static void FullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers)
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull, $"full board: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Cost == 8) == 1,
            $"the freed slot took exactly one 8-Cost minion: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("containment-unit", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Containment Unit was played in the smoke games");
        Console.WriteLine("  Containment Unit was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
