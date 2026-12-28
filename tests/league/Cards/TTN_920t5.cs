// 冷却液（TTN_920t5，引擎文件 Sets/League/TTN_920t5.cs）登记证明：facts 行数值（0 费法术）、
// 行为登记、Power 非空。行为面（下一张牌减 2 费、打出后恢复）由本体 proof card-TTN_920 覆盖
// （CoolantDiscountsOnlyTheNextCard）。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class MimironsCoolantProof
{
    private const string Id = "TTN_920t5";

    [GroupProof("card-TTN_920t5")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 0,
            $"Mimiron's Coolant is a 0 mana spell: {card.Cost} mana, type {card.Type}");
        Check(card.Power != null && card.Power.PowerTask != null,
            "the enchant-hanging task is declared on the card-table instance");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
