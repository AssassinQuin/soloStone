// 尤顿的迅捷（TTN_842t1，引擎文件 Sets/League/TTN_842t1.cs）登记证明：facts 行数值（附魔）、
// 行为登记、Power 非空。行为面（抽到第一张法术施放复制）与快照往返闸（五发实爆回归）由本体
// proof card-TTN_842 覆盖（FirstSpellDrawnIsCastAtEnemies / SnapshotKeepsWorking）。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class JotunSwiftnessProof
{
    private const string Id = "TTN_842t1";

    [GroupProof("card-TTN_842t1")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.ENCHANTMENT, $"Jotun's Swiftness is an enchantment: {card.Type}");
        Check(card.Power != null && card.Power.Trigger != null,
            "the draw trigger is declared on the card-table instance");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
