// 烈焰猛兽：战吼从对局随机池取磁力机械并减费。
using System.Linq;
using SabberStoneCore.Enums;
using static MechanicProof;

// 烈焰猛兽（TTN_716）的战吼只生成磁力机械，并分别减费。
internal static class TTN_716Proof
{
    [GroupProof("card-TTN_716", "audit-missing")]
    internal static void Run()
    {
        const string id = "TTN_716";
        Registered(id);
        var player = NewGame().Player1;
        SetHand(player, id, Golem);
        var bystander = InHand(player, Golem);
        Mana(player, 10);
        Play(player, InHand(player, id));

        var generated = player.HandZone.Where(card => card != bystander).ToArray();
        Check(generated.Length == 2, "the battlecry generates two cards");
        Check(generated.All(card => card.Card.Modular && card.Card.IsRace(Race.MECHANICAL)
            && card.Cost == System.Math.Max(0, card.Card.Cost - 2)), "both Magnetic Mechs are discounted by two");
        Check(bystander.Cost == 7, "the battlecry leaves existing hand cards alone");
    }
}
