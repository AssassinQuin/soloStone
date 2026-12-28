// 交换（TTN_920t7，引擎文件 Sets/League/TTN_920t7.cs）登记证明：facts 行数值（1 费法术）、
// 行为登记、Power 非空、目标需求（任意随从）。行为面（属性互换、随机配对）由本体 proof
// card-TTN_920 覆盖（SwitchSwapsStats）。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class MimironsSwitchProof
{
    private const string Id = "TTN_920t7";

    [GroupProof("card-TTN_920t7")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1,
            $"Mimiron's Switch is a 1 mana spell: {card.Cost} mana, type {card.Type}");
        Check(card.Power != null && card.Power.PowerTask != null,
            "the swap task is declared on the card-table instance");
        Check(card.PlayRequirements != null
            && card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
            && !card.PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET),
            "the play requirements allow any minion target");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
