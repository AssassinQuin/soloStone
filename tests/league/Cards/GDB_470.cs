using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 大主教玛拉达尔（GDB_470）战吼把本回合下一张牌的支付方式改为残骸。
internal static class ExarchMaladaarProof
{
    private const string Id = "GDB_470";

    [GroupProof("card-GDB_470")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        var deck = Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 16);
        var game = new Game(new SabberStoneCore.Config.GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true, EnableCorpses = true,
            Player1Deck = deck.ToList(), Player2Deck = deck.ToList() });
        game.StartGame();
        var p = game.Player1;
        MechanicProof.SetHand(p, Id, MechanicProof.Raptor, MechanicProof.Taunt);
        MechanicProof.Mana(p, 10);
        MechanicProof.Play(p, MechanicProof.InHand(p, Id));
        var next = MechanicProof.InHand(p, MechanicProof.Raptor);
        Check(MechanicProof.Finds(p, PlayerTaskType.PLAY_CARD, next).Length == 0, "insufficient corpses");
        SabberStoneCore.Actions.CorpseRules.Gain(p, 2);
        MechanicProof.Play(p, next);
        Check(p.RemainingMana == 4 && SabberStoneCore.Actions.CorpseRules.Available(p) == 0, "paid two corpses");
        MechanicProof.Play(p, MechanicProof.InHand(p, MechanicProof.Taunt));
        Check(p.RemainingMana == 0, "second card costs mana");
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 6 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.DEATHKNIGHT && card.Rarity == Rarity.LEGENDARY,
            $"Exarch Maladaar is a 6 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} deathknight legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: The next card you play this turn costs Corpses in"), $"its text: {text}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
