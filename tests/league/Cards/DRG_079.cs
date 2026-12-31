// DRG_079 的定义与实际进场属性。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class EvasiveWyrmProof
{
    private const string Id = "DRG_079";

    [GroupProof("card-DRG_079")]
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
        Check(body.Card.Id == Id && body.AttackDamage == body.Card[GameTag.ATK] && body.Health == body.Card[GameTag.HEALTH] && body[GameTag.RUSH] == 1 && body[GameTag.DIVINE_SHIELD] == 1 && body[GameTag.CANT_BE_TARGETED_BY_SPELLS] == 1 && body[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] == 1, "minion in play");
    }

    // 卡表行（facts）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 3 && card.Collectible && card.Cost == 6 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.RUSH] == 1 && card[GameTag.DIVINE_SHIELD] == 1 && card[GameTag.CANT_BE_TARGETED_BY_SPELLS] == 1 && card[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] == 1,
            $"Evasive Wyrm is a 6 mana 5/3 neutral common {card.Cost}-cost card, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(text.Contains("Divine Shield. Rush. Can't be targeted by spells or Hero Pow"), $"its text: {text}");
    }
    private static void Check(bool ok, string message) => MechanicProof.Check(ok, message);
}
