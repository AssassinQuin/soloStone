// 已隐形（TTN_920t6e1，引擎文件 Sets/League/TTN_920t6e1.cs）登记证明：facts 行数值（附魔）、
// 行为登记、Power 非空。行为面（潜行到下回合开始）由本体 proof card-TTN_920 覆盖
// （CloakfieldStealthsUntilMyNextTurn）。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class CloakedProof
{
    private const string Id = "TTN_920t6e1";

    [GroupProof("card-TTN_920t6e1")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.ENCHANTMENT, $"Cloaked is an enchantment: {card.Type}");
        Check(card.Power != null && card.Power.Enchant != null && card.Power.Trigger != null,
            "the stealth enchant and the turn-start remove trigger are declared on the card-table instance");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
