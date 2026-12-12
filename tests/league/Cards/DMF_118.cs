using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 提克特斯（DMF_118，引擎文件 Sets/League/DMF_118.cs）：6 费 8/8 恶魔；腐化版 DMF_118t。
// 「战吼：移除你牌库顶的五张牌。腐化：改为你对手的牌库。」腐化本身的规则在 CorruptProof。
internal static class DMF_118Proof
{
    private const string Id = "DMF_118";
    private const string Corrupted = "DMF_118t";

    [GroupProof("card-DMF_118")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Corrupted);
        Card card = Cards.FromId(Id);
        Check(card.Cost == 6 && card[GameTag.ATK] == 8 && card[GameTag.HEALTH] == 8 && card[GameTag.BATTLECRY] == 1,
            $"6 mana 8/8 with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card.HandProgress?.TargetId == Corrupted && card.HandProgress.Mode == HandProgressMode.HigherCostPlayed,
            "it is a Corrupt card that turns into DMF_118t");
        var corrupted = Cards.FromId(Corrupted);
        Check(corrupted.Cost == 6 && corrupted[GameTag.ATK] == 8 && corrupted[GameTag.HEALTH] == 8 && corrupted.HandProgress == null,
            "the Corrupted version is a 6 mana 8/8 that is no longer a Corrupt card");
        RemoveTop(Id, true);
        RemoveTop(Corrupted, false);
        ShortDeck();
    }

    // 打出哪一张，哪一边的牌库顶少五张：移出游戏（搁置区），另一边的牌库不动。
    private static void RemoveTop(string played, bool own)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var victim = own ? player : enemy;
        var other = own ? enemy : player;
        MechanicProof.SetHand(player, played);
        int deck = victim.DeckZone.Count, otherDeck = other.DeckZone.Count;
        var top = victim.DeckZone.TopCard;
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, played));
        Check(victim.DeckZone.Count == deck - 5 && top.Zone.Type == Zone.SETASIDE && other.DeckZone.Count == otherDeck
            && player.BoardZone[0].Card.Id == played,
            $"{played} removes the top 5 of {(own ? "its owner's" : "the opponent's")} deck: {deck} -> {victim.DeckZone.Count}, other {other.DeckZone.Count}");
    }

    // 牌库不足五张：移到空，不抽疲劳。
    private static void ShortDeck()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        while (player.DeckZone.Count > 3) Generic.Draw(player);
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.DeckZone.IsEmpty && player.Hero.Health == 30 && player.Hero.Armor == 0,
            $"three cards left: all three removed, no fatigue: {player.DeckZone.Count} left");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
