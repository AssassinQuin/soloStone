using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 不稳定的骷髅（CORE_REV_845）的定义与结算结果。
internal static class Card_CORE_REV_845Proof
{
    private const string Id = "CORE_REV_845";

    [GroupProof("card-CORE_REV_845")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        var game = MechanicProof.NewGame();
        var p = game.Player1;
        MechanicProof.SetHand(p, Id);
        MechanicProof.Mana(p, 10);
        var played = MechanicProof.InHand(p, Id);
        p.TemporaryMana = System.Math.Max(0, played.Cost - p.RemainingMana);
        var target = game.Player2.Hero;
        MechanicProof.Play(p, played);
        var body = p.BoardZone[0];
        MechanicProof.Damage(game, body, body.Health);
        Check(target.Damage == 2, "the intended enemy takes the stated damage");
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 2 && card.AssetId == 118140 && card.Cost == 2 && (int)card.Class == 12 && (int)card.Rarity == 1 && card.Collectible && card[GameTag.DEATHRATTLE] == 1,
            "不稳定的骷髅 matches its definition");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
