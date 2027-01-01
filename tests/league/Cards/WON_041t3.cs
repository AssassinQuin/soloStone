// 逃离敦霍尔德（克罗米衍生）。
using System.Linq;
using SabberStoneCore.Enums;
using static MechanicProof;

// 逃离敦霍尔德（WON_041t3）抽到时随机获取两张法术。
internal static class WON_041t3Proof
{
    [GroupProof("card-WON_041t3", "audit-missing")]
    internal static void Run()
    {
        const string id = "WON_041t3";
        Registered(id);
        var player = NewGame().Player1;
        SetHand(player);
        WON_041Proof.DrawEpoch(player, id);
        var generated = player.HandZone.Where(card => card.Card.Id != Wisp).ToArray();
        Check(generated.Length == 2 && generated.All(card => card.Card.Type == CardType.SPELL),
            "two spells enter the hand");
    }
}
