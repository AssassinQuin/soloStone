using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 流形泥浆怪（RLK_540，引擎文件 Sets/League/RLK_540.cs）：5 费 5/3 的中立史诗随从，
// 「战吼：随机弃掉一张亡灵牌。亡语：召唤被弃掉的亡灵的一个复制。」断言：卡表数值、
// 战吼弃掉手里唯一的一张亡灵（记号附魔挂上、弃牌进了墓地）、亡语召唤它的复制（5/4，落在它死的位置）、
// 手里没有亡灵就不弃、亡语也不召唤、冒烟。被弃的亡灵用本批的感染食尸鬼 RLK_653。
internal static class RLK_540Proof
{
    private const string Id = "RLK_540";
    private const string Ghoul = "RLK_653";

    [GroupProof("card-RLK_540")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Ghoul, "RLK_540e");
        Numbers();
        DiscardsThenSumsACopy();
        NoUndeadNothingHappens();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.WARLOCK && card.Rarity == Rarity.EPIC && card[GameTag.DEATHRATTLE] == 1,
            $"Amorphous Slime is a 5 mana 5/3 neutral epic with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void DiscardsThenSumsACopy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Boar, Ghoul, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count(p => p.Card.Id == Ghoul) == 0, "the Ghoul was discarded from hand");
        Check(player.GraveyardZone.Any(p => p.Card.Id == Ghoul), "the Ghoul is in the graveyard");
        Check(player.BoardZone[0][(AmorphousSlime.MorphingDiscard)] != 0, "the slime remembers the discard");
        MechanicProof.Damage(game, player.BoardZone[0], 3);
        var copy = player.BoardZone.Last(m => m.Card.Id == Ghoul);
        Check(copy.AttackDamage == 5 && copy.Health == 4,
            $"a copy of the discarded Undead (5/4) was summoned where the slime died: {Board(player)}");
    }

    private static void NoUndeadNothingHappens()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Boar, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == 1, $"no Undead in hand, the Boar stays: hand {player.HandZone.Count}");
        MechanicProof.Damage(game, player.BoardZone[0], 3);
        Check(player.BoardZone.Count == 0, "nothing was summoned on death");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("amorphous-slime", new[] { Id, Ghoul }.Concat(MechanicProof.Classics.Take(13)).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Amorphous Slime was played in the smoke games");
        Console.WriteLine("  Amorphous Slime was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
