using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 赤鳞驯龙者（DMF_194）亡语只从己方牌库抽龙。
internal static class RedscaleDragontamerProof
{
    private const string Id = "DMF_194";

    [GroupProof("card-DMF_194")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        foreach (string top in new[] { "EX1_561", MechanicProof.Wisp })
        {
            var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId(top), 12),
                Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 12));
            var p = game.Player1;
            MechanicProof.SetHand(p, Id);
            MechanicProof.Mana(p, 10);
            MechanicProof.Play(p, MechanicProof.InHand(p, Id));
            ProofScaffold.Kill(game, p.BoardZone[0]);
            Check(MechanicProof.Hand(p).SequenceEqual(top == "EX1_561" ? new[] { top } : System.Array.Empty<string>()),
                "only a Dragon may be drawn");
        }
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 2 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.PALADIN && card.Rarity == Rarity.COMMON,
            $"Redscale Dragontamer is a 2 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} paladin common: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Deathrattle: Draw a Dragon."), $"its text: {text}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
