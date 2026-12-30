// 枪手库尔特鲁斯 的行为证明。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 枪手库尔特鲁斯（WW_401）的手牌伤害不走战场命中和死亡事件。
internal static class WW_401Proof
{
    [GroupProof("card-WW_401")]
    internal static void Card() => Run();

    [GroupProof("audit-damage")]
    internal static void Run()
    {
        Shot(1);
        Shot(12);
        Shot(15);
    }

    private static void Shot(int health)
    {
        var deck = new[] { "CS2_120", "CS2_121", "CS2_168", "CS2_179", "CS2_200",
            "CS2_118", "CS2_142", "CS2_171", "CS2_029", "NEW1_018" }.Select(id => Cards.FromId(id));
        var game = MechanicProof.NewGame(deck, deck);
        var actor = game.Player1;
        var owner = game.Player2;
        MechanicProof.SetHand(actor, "WW_401");
        MechanicProof.SetHand(owner, "CS2_168", "CS2_029");
        var target = (Minion)MechanicProof.InHand(owner, "CS2_168");
        target.Health = health;
        target.HasDivineShield = true;
        int destroyed = GameCountersRules.Of(owner, GameCountersRules.Destroyed);
        MechanicProof.Mana(actor, 10);
        MechanicProof.Play(actor, MechanicProof.InHand(actor, "WW_401"));
        MechanicProof.Check(target.HasDivineShield && target.Damage == (health == 1 ? 2 : 12)
            && MechanicProof.InHand(owner, "CS2_029")[GameTag.DAMAGE] == 0, "shots ignore shield and skip spells");
        MechanicProof.Check(GameCountersRules.Of(owner, GameCountersRules.Destroyed) == destroyed
            && !target.ToBeDestroyed, "removing a hand minion does not destroy it");
        if (health <= 12)
        {
            MechanicProof.Check(!owner.HandZone.Contains(target) && owner.GraveyardZone.Contains(target),
                "lethal damage removes the target before any further shot");
            return;
        }
        MechanicProof.Check(owner.HandZone.Contains(target) && target.Health == 3, "survivor retains its wound");
        MechanicProof.EndTurn(actor);
        MechanicProof.Mana(owner, 10);
        MechanicProof.Play(owner, target);
        HandDamageRules.Hit(target, 2);
        MechanicProof.Check(owner.BoardZone.Contains(target) && target.Health == 3 && target.HasDivineShield,
            "the wounded minion enters play without losing its shield");
    }
}
