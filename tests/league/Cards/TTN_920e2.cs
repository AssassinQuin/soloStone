// 冷却完毕（TTN_920e2，引擎文件 Sets/League/TTN_920e2.cs）登记证明：facts 行数值（附魔，
// 行带 TAG_ONE_TURN_EFFECT）、行为登记、Power 非空。行为面（下一张牌减 2 费、打出即撤）由
// 本体 proof card-TTN_920 覆盖（CoolantDiscountsOnlyTheNextCard）。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class CooledDownProof
{
    private const string Id = "TTN_920e2";

    [GroupProof("card-TTN_920e2")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.ENCHANTMENT && card[GameTag.TAG_ONE_TURN_EFFECT] == 1,
            $"Cooled Down is an enchantment with TAG_ONE_TURN_EFFECT (facts row 338): {card[GameTag.TAG_ONE_TURN_EFFECT]}");
        Check(card.Power != null && card.Power.Aura != null && card.Power.Trigger != null,
            "the hand-cost aura and the first-play remove trigger are declared on the card-table instance");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
