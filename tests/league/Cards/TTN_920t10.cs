// 利刃（TTN_920t10，引擎文件 Sets/League/TTN_920t10.cs）登记证明：facts 行数值（1 费法术）、
// 行为登记、Power 非空。行为面（无目标随机敌人 3 点伤害）由本体 proof card-TTN_920 覆盖
// （BladesDealsDamageToAnEnemy）。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class MimironsBladesProof
{
    private const string Id = "TTN_920t10";

    [GroupProof("card-TTN_920t10")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1,
            $"Mimiron's Blades is a 1 mana spell: {card.Cost} mana, type {card.Type}");
        Check(card.Power != null && card.Power.PowerTask != null,
            "the damage task is declared on the card-table instance");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
