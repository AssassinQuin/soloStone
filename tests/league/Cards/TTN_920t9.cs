// 倒带器（TTN_920t9，引擎文件 Sets/League/TTN_920t9.cs）登记证明：facts 行数值（1 费法术）、
// 行为登记、Power 非空、目标需求（任意随从）。行为面（移回拥有者手牌）由本体 proof card-TTN_920
// 覆盖（HornAndRewinder 的后半段）。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class MimironsRewinderProof
{
    private const string Id = "TTN_920t9";

    [GroupProof("card-TTN_920t9")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1,
            $"Mimiron's Rewinder is a 1 mana spell: {card.Cost} mana, type {card.Type}");
        Check(card.Power != null && card.Power.PowerTask != null,
            "the return-to-hand task is declared on the card-table instance");
        Check(card.PlayRequirements != null
            && card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET),
            "the play requirements demand a minion target");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
