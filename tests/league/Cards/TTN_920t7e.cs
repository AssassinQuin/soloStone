// 身体互换（TTN_920t7e，引擎文件 Sets/League/TTN_920t7e.cs）登记证明：facts 行数值（附魔）、
// 行为登记（白板，无 Power）。行为面（互换时作为历史附魔挂上）由本体 proof card-TTN_920
// 覆盖（SwitchSwapsStats）。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class BodySwapProof
{
    private const string Id = "TTN_920t7e";

    [GroupProof("card-TTN_920t7e")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.ENCHANTMENT, $"Body Swap is an enchantment: {card.Type}");
        Check(card.Implemented && card.Power == null,
            "Body Swap is implemented as a plain card: no Power (it only records the swap event)");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
