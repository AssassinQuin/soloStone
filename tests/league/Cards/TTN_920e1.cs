// 出其不意（TTN_920e1，引擎文件 Sets/League/TTN_920e1.cs）登记证明：facts 行数值（附魔）、
// 行为登记、Power 非空。行为面（+3 攻与潜行到下回合）由本体 proof card-TTN_920 覆盖
// （CloakfieldStealthsUntilMyNextTurn）。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class ElementOfSurpriseProof
{
    private const string Id = "TTN_920e1";

    [GroupProof("card-TTN_920e1")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.ENCHANTMENT, $"Element of Surprise is an enchantment: {card.Type}");
        Check(card.Power != null && card.Power.Enchant != null,
            "the +3 attack enchant is declared on the card-table instance");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
