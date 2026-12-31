using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 士兵车队（BAR_871）在己方回合开始召唤白银之手新兵。
internal static class SoldiersCaravanProof
{
    private const string Id = "BAR_871";

    [GroupProof("card-BAR_871")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        var game = MechanicProof.NewGame();
        var p = game.Player1;
        MechanicProof.SetHand(p, Id);
        MechanicProof.Mana(p, 10);
        MechanicProof.Play(p, MechanicProof.InHand(p, Id));
        MechanicProof.EndTurn(p);
        Check(p.BoardZone.Count == 1, "no opposing turn trigger");
        MechanicProof.EndTurn(game.Player2);
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_101t") == 2, "two recruits at friendly turn start");
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 2 && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.PALADIN && card.Rarity == Rarity.RARE,
            $"Soldier's Caravan is a 2 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} paladin rare: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("At the start of your turn, summon two {0} Silver Hand Recrui"), $"its text: {text}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
