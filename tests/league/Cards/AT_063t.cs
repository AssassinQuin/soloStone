using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 恐鳞（AT_063t，dbf 2634，行为在引擎文件 Sets/League/AT_063t.cs）：2 费 4/3 猎人传说随从。
// 卡表文本「在你的回合结束时，对所有敌人造成 1 点伤害。」——上游套件打「所有其他随从」，
// 己方随从也挨打；这组断言钉住敌我分界：敌方随从和英雄各吃 1 点，己方全场不吃。
// 恐鳞从手里打出（触发挂 PLAY 激活）；两边身体随从用 LeagueCardsProof.Summon 直接入场。
internal static class AT_063tProof
{
    private const string Id = "AT_063t";
    private const string Body = "GVG_056";   // 战争魔像（GVG_056）：卡表现值 6 费 6/5 的中性随从，当身体用

    [GroupProof("card-AT_063t")]
    internal static void Run()
    {
        var card = Cards.FromId(Id);
        Check(card != null, "the base card is in the registry");
        Check(card.Type == CardType.MINION && card.Cost == 3
            && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 2,
            $"Dreadscale is a 3 mana 4/2 minion (facts 现值): {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        EndOfTurnHitsOnlyEnemies();
    }

    private static void EndOfTurnHitsOnlyEnemies()
    {
        var game = MechanicProof.NewGame();
        var p1 = game.Player1;
        var p2 = game.Player2;
        MechanicProof.SetHand(p1, Id);
        MechanicProof.Mana(p1, 10);
        MechanicProof.Play(p1, MechanicProof.InHand(p1, Id));
        LeagueCardsProof.Summon(p1, Body);
        LeagueCardsProof.Summon(p2, Body);

        MechanicProof.EndTurn(p1);

        Check(p2.BoardZone.Single(m => m.Card.Id == Body).Damage == 1,
            "the enemy minion took one damage at the turn end");
        Check(p2.Hero.Damage == 1, "the enemy hero took one damage at the turn end");
        Check(p1.BoardZone.Single(m => m.Card.Id == Body).Damage == 0,
            "the friendly minion took no damage");
        Check(p1.Hero.Damage == 0, "the friendly hero took no damage");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
