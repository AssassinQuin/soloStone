using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 酸喉（AT_063，dbf 2633，行为在引擎文件 Sets/League/AT_063.cs）：2 费 4/3 猎人传说随从。
// 卡表文本「每当一个敌方随从受到伤害，便将其消灭。」——上游套件按「所有其他随从」触发，
// 己方随从受击会被误灭；这组断言钉住敌我分界：敌方受击被灭、己方受击不灭、自己受击不灭。
// 酸喉从手里打出（触发挂 PLAY 激活）；两边身体随从用 LeagueCardsProof.Summon 直接入场。
internal static class AT_063Proof
{
    private const string Id = "AT_063";
    private const string Body = "GVG_056";   // 战争魔像（GVG_056）：卡表现值 6 费 6/5 的中性随从，当身体用

    [GroupProof("card-AT_063")]
    internal static void Run()
    {
        var card = Cards.FromId(Id);
        Check(card != null, "the base card is in the registry");
        Check(card.Type == CardType.MINION && card.Cost == 3
            && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 2,
            $"Acidmaw is a 3 mana 4/2 minion (facts 现值): {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        EnemyMinionsAreDestroyed();
        FriendlyMinionsSurvive();
    }

    private static void Setup(Game game, Controller p1, Controller p2)
    {
        MechanicProof.SetHand(p1, Id, Body);
        MechanicProof.Mana(p1, 10);
        MechanicProof.Play(p1, MechanicProof.InHand(p1, Id));
        MechanicProof.Play(p1, MechanicProof.InHand(p1, Body));
        LeagueCardsProof.Summon(p2, Body);
    }

    private static void EnemyMinionsAreDestroyed()
    {
        var game = MechanicProof.NewGame();
        Setup(game, game.Player1, game.Player2);
        var enemy = game.Player2.BoardZone.Single(m => m.Card.Id == Body);
        MechanicProof.Damage(game, enemy, 1);
        Check(!game.Player2.BoardZone.Any(m => m.Card.Id == Body),
            "an enemy minion taking damage is destroyed");
    }

    private static void FriendlyMinionsSurvive()
    {
        var game = MechanicProof.NewGame();
        Setup(game, game.Player1, game.Player2);
        var own = game.Player1.BoardZone.Single(m => m.Card.Id == Body);
        MechanicProof.Damage(game, own, 1);
        Check(game.Player1.BoardZone.Count == 2,
            "a friendly minion taking damage is not destroyed");
        var acidmaw = game.Player1.BoardZone.Single(m => m.Card.Id == Id);
        MechanicProof.Damage(game, acidmaw, 1);
        Check(game.Player1.BoardZone.Count == 2,
            "Acidmaw itself taking damage is not destroyed by its own trigger");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
