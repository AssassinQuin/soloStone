// 开启黑暗之门（克罗米衍生）。
using System.Linq;
using SabberStoneCore.Enums;
using static MechanicProof;

// 开启黑暗之门（WON_041t）抽到时随机获取两张传说随从。
internal static class WON_041tProof
{
    [GroupProof("card-WON_041t", "audit-missing")]
    internal static void Run()
    {
        const string id = "WON_041t";
        Registered(id);
        var player = NewGame().Player1;
        SetHand(player);
        WON_041Proof.DrawEpoch(player, id);
        var generated = player.HandZone.Where(card => card.Card.Id != Wisp).ToArray();
        Check(generated.Length == 2 && generated.All(card => card.Card.Type == CardType.MINION
            && card.Card.Rarity == Rarity.LEGENDARY), "two Legendary minions enter the hand");
    }
}
