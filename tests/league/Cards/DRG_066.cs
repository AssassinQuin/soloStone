// DRG_066 的定义与实际进场属性。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class EvasiveChimaeraProof
{
    private const string Id = "DRG_066";

    [GroupProof("card-DRG_066")]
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
        Check(body.Card.Id == Id && body.AttackDamage == body.Card[GameTag.ATK] && body.Health == body.Card[GameTag.HEALTH] && body[GameTag.POISONOUS] == 1 && body[GameTag.CANT_BE_TARGETED_BY_SPELLS] == 1 && body[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] == 1, "minion in play");
    }

    // 卡表行（facts）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 1 && card.Collectible && card.Cost == 2 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.POISONOUS] == 1 && card[GameTag.CANT_BE_TARGETED_BY_SPELLS] == 1 && card[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] == 1,
            $"Evasive Chimaera is a 2 mana 2/1 neutral common {card.Cost}-cost card, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(text.Contains("Poisonous Can't be targeted by spells or Hero Powers."), $"its text: {text}");
    }
    private static void Check(bool ok, string message) => MechanicProof.Check(ok, message);
}
