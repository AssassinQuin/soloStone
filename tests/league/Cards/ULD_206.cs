// ULD_206 的定义与实际进场属性。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class RestlessMummyProof
{
    private const string Id = "ULD_206";

    [GroupProof("card-ULD_206")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        var game = MechanicProof.NewGame();
        var p = game.Player1;
        MechanicProof.SetHand(p, Id);
        MechanicProof.Mana(p, 10);
        MechanicProof.Play(p, MechanicProof.InHand(p, Id));
        var body = p.BoardZone[0];
        Check(body.Card.Id == Id && body.AttackDamage == body.Card[GameTag.ATK] && body.Health == body.Card[GameTag.HEALTH] && body[GameTag.RUSH] == 1 && body[GameTag.REBORN] == 1, "minion in play");
    }

    // 卡表行（facts）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 2 && card.Collectible && card.Cost == 4 && card.Class == CardClass.WARRIOR && card.Rarity == Rarity.COMMON && card[GameTag.RUSH] == 1 && card[GameTag.REBORN] == 1,
            $"Restless Mummy is a 4 mana 3/2 warrior common {card.Cost}-cost card, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(text.Contains("Rush Reborn"), $"its text: {text}");
    }
    private static void Check(bool ok, string message) => MechanicProof.Check(ok, message);
}
