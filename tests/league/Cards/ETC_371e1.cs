// 超级凉爽（ETC_371e1，引擎文件 Sets/League/ETC_371e1.cs）登记证明：facts 行数值（附魔）、
// 行为登记、Power 非空。行为面（过载牌减 1 费、非过载不降、本局口径）由本体 proof card-ETC_371 覆盖。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class SuperCoolProof
{
    private const string Id = "ETC_371e1";

    [GroupProof("card-ETC_371e1")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.ENCHANTMENT, $"Super Cool is an enchantment: {card.Type}");
        Check(card.Power != null && card.Power.Aura != null,
            "the hand-cost aura is declared on the card-table instance");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
