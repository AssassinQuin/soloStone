using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 狗头人幻术师（LOOT_412，dbf 45936，行为在引擎文件 Sets/League/LOOT_412.cs）：3 费 3/5 中立稀有随从。
// 卡表文本「亡语：从你的手牌中召唤一个随从，并将其属性值变为 1/1。」——旧实现召的是复制（原牌留手）；
// 这组断言钉住现行为：本体离开手牌上场，属性值定成 1/1。
internal static class LOOT_412Proof
{
    private const string Id = "LOOT_412";
    private const string Body = "GVG_056";   // 战争魔像（GVG_056）：卡表现值 6 费 6/5 的中性随从，当身体用

    [GroupProof("card-LOOT_412")]
    internal static void Run()
    {
        var card = Cards.FromId(Id);
        Check(card != null, "the base card is in the registry");
        Check(card.Type == CardType.MINION && card.Cost == 5
            && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 3 && card[GameTag.DEATHRATTLE] == 1,
            $"Kobold Illusionist is a 5 mana 3/3 minion with a deathrattle (facts 现值): {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.HEALTH]}, deathrattle {card[GameTag.DEATHRATTLE]}");
        SummonsTheHandMinion();
    }

    private static void SummonsTheHandMinion()
    {
        var game = MechanicProof.NewGame();
        var p1 = game.Player1;
        MechanicProof.SetHand(p1, Id, Body);
        MechanicProof.Mana(p1, 10);
        MechanicProof.Play(p1, MechanicProof.InHand(p1, Id));
        Check(p1.HandZone.Count == 1, "only the body minion stays in hand");
        var illusionist = p1.BoardZone.Single(m => m.Card.Id == Id);
        MechanicProof.Damage(game, illusionist, 3);
        Check(!p1.HandZone.Any(c => c.Card.Id == Body),
            "the chosen hand minion left the hand (no copy is made)");
        var summoned = p1.BoardZone.Single(m => m.Card.Id == Body);
        Check(summoned.AttackDamage == 1 && summoned.Health == 1,
            $"the summoned minion is set to 1/1: {summoned.AttackDamage}/{summoned.Health}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
