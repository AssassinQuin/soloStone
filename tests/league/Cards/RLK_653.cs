using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 感染的食尸鬼（RLK_653，引擎文件 Sets/League/RLK_653.cs）：5 费 5/4 的中立稀有亡灵随从，
// 「亡语：随机使一个友方随从获得「亡语：召唤一个感染的食尸鬼。」」断言：卡表数值和亡灵、
// 亡语把附魔挂到另一个随从身上（场上唯一候选）、那个随从死时召唤一只 5/4 的食尸鬼复制（满场不放）、
// 场上没有别的随从就什么都不发生、冒烟。
internal static class RLK_653Proof
{
    private const string Id = "RLK_653";

    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-RLK_653")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "RLK_653e");
        Numbers();
        GrantsTheDeathrattle();
        NoOtherMinionNothingHappens();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && card[GameTag.DEATHRATTLE] == 1
            && card.IsRace(Race.UNDEAD),
            $"Infectious Ghoul is a 5 mana 5/4 neutral rare Undead with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void GrantsTheDeathrattle()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var ogre = player.BoardZone[0];
        // 先打死食尸鬼本体：它的亡语把「感染」挂到场上的牛头人身上；再打死牛头人，附魔的亡语召唤一个复制。
        var ghoul = player.BoardZone.First(m => m.Card.Id == Id);
        MechanicProof.Damage(game, ghoul, 4);
        var boardOgre = player.BoardZone.First(m => m.Card.Id == MechanicProof.Ogre);
        Check(player.BoardZone.Count == 1, "the Ogre remains on the board");
        MechanicProof.Damage(game, boardOgre, 7);
        var copy = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(copy.AttackDamage == 5 && copy.Health == 4,
            $"the Ogre's death summoned an Infectious Ghoul copy (5/4): {Board(player)}");
    }

    private static void NoOtherMinionNothingHappens()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 1, $"played alone: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.BoardZone.Count == 0, "no other friendly minion, no grant, no copy");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("infectious-ghoul", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Infectious Ghoul was played in the smoke games");
        Console.WriteLine("  Infectious Ghoul was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
