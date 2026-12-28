// 隐形力场（TTN_920t6，引擎文件 Sets/League/TTN_920t6.cs）登记证明：facts 行数值（1 费法术）、
// 行为登记、Power 非空、目标需求（限友方随从）。行为面（+3 攻与潜行到下回合）由本体 proof
// card-TTN_920 覆盖（CloakfieldStealthsUntilMyNextTurn）。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class MimironsCloakfieldProof
{
    private const string Id = "TTN_920t6";

    [GroupProof("card-TTN_920t6")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1,
            $"Mimiron's Cloakfield is a 1 mana spell: {card.Cost} mana, type {card.Type}");
        Check(card.Power != null && card.Power.PowerTask != null,
            "the cloak task is declared on the card-table instance");
        // 目标需求（卡表行不导出 reqs）：限友方随从。
        Check(card.PlayRequirements != null
            && card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
            && card.PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET),
            "the play requirements demand a friendly minion target");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
