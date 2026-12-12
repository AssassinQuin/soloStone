using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 雷纳索尔王子（REV_018，引擎文件 Sets/League/REV_018.cs）：3 费 3/4 中立传说，效果是被动的
// （牌表带他开局 40 血），卡上没有 Power；规则场景在 RenathalProof。
internal static class REV_018Proof
{
    private const string Id = "REV_018";

    [GroupProof("card-REV_018")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 4 && card.Type == CardType.MINION
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY,
            "Prince Renathal is a 3 mana 3/4 neutral legendary");
        Check(card.Power == null, "his rule is passive: the card has no Power");
        Check(!DeckbuildingRules.HasSideboard(Id) && DeckbuildingRules.SlotCount(Id) == 0,
            "he carries no sideboard himself");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
