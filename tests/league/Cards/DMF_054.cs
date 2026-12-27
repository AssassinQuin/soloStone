// 洞察（DMF_054/DMF_054t，引擎文件 Sets/League/DMF_054.cs）：2 费牧师法术「抽一张随从牌」，
// 腐蚀版多一句「使其法力值消耗减少（2）点」。
// 一组断言：卡表数值、打它抽一张随从（牌库没随从就不抽也不吃疲劳）、打出费用更高的牌之后手里换成
// 腐蚀版（HandProgressRules 的 HigherCostPlayed）、腐蚀版抽到的随从 −2 费（1 费随从抽到 0 费）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class DMF_054Proof
{
    private const string Id = "DMF_054", Token = "DMF_054t", Visions = "UNG_029";

    [GroupProof("card-DMF_054")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        DrawsAMinionFromTheDeck();
        LeavesTheDeckAloneWithoutMinions();
        TheHigherPlayedCardCorruptsIt();
        CorruptedDrawReducesCost();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Class == CardClass.PRIEST && card.Cost == 2,
            $"Insight is a 2 mana priest spell: {card.Cost} mana, {card.Class}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.SPELL && !token.Collectible && token.Cost == 2,
            $"Corrupted Insight is a 2 mana spell token: {token.Cost} mana, collectible {token.Collectible}");
    }

    private static System.Collections.Generic.IEnumerable<Card> WispDeck() =>
        Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30);

    // 抽的是牌库里随机一张随从：牌库全是随从时打它=抽一张上手。
    private static void DrawsAMinionFromTheDeck()
    {
        var game = LeagueCardsProof.NewGame(false, WispDeck(), WispDeck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        int deck = player.DeckZone.Count, hand = player.HandZone.Count;
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        // 打出的洞察本身离手，抽上来的随从补位：手牌总数不变，但里面多了一张随从。
        Check(player.DeckZone.Count == deck - 1 && player.HandZone.Count == hand
                && player.HandZone.Any(c => c.Card.Type == CardType.MINION),
            $"casting Insight draws a minion (the cast itself leaves the hand): deck {player.DeckZone.Count} (was {deck}), "
            + $"hand {player.HandZone.Count} (was {hand}), minions in hand {player.HandZone.Count(c => c.Card.Type == CardType.MINION)}");
    }

    // 牌库里没有随从：什么都不抽、不吃疲劳。
    private static void LeavesTheDeckAloneWithoutMinions()
    {
        var spellDeck = Enumerable.Repeat(Cards.FromId(Visions), 30);
        var game = LeagueCardsProof.NewGame(false, spellDeck, spellDeck);
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        int deck = player.DeckZone.Count, hand = player.HandZone.Count, health = player.Hero.Health;
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        // 打出的洞察离手、没有随从可抽：手牌少一张、牌库不动、不吃疲劳。
        Check(player.DeckZone.Count == deck && player.HandZone.Count == hand - 1 && player.Hero.Health == health,
            $"a minionless deck draws nothing and no fatigue: deck {player.DeckZone.Count} (was {deck}), hand {player.HandZone.Count} (was {hand}), health {player.Hero.Health}");
    }

    // 腐化（HandProgressRules 的 HigherCostPlayed）：手里 2 费的洞察在打出的牌更贵（食人魔 6 费）之后换成腐蚀版。
    private static void TheHigherPlayedCardCorruptsIt()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Ogre);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Ogre));
        var hand = player.HandZone.Select(c => c.Card.Id).ToArray();
        Check(hand.Contains(Token) && !hand.Contains(Id),
            $"playing a pricier card corrupts the held Insight: hand [{string.Join(", ", hand)}]");
    }

    // 腐蚀版：抽到的随从挂实体级 −2 费（1 费的仙灵抽到 0 费）。
    private static void CorruptedDrawReducesCost()
    {
        var game = LeagueCardsProof.NewGame(false, WispDeck(), WispDeck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Token);
        MechanicProof.Mana(player, 2);
        int deck = player.DeckZone.Count, hand = player.HandZone.Count;
        MechanicProof.Play(player, MechanicProof.InHand(player, Token));
        var discounted = player.HandZone.FirstOrDefault(c => c.Card.Type == CardType.MINION && c.Cost == 0);
        // 打出的腐蚀洞察本身离手，抽上来的随从补位：手牌总数不变，随从带着 −2 费（1 费仙灵到 0 费）。
        Check(player.DeckZone.Count == deck - 1 && player.HandZone.Count == hand && discounted != null,
            $"Corrupted Insight draws a minion with its Cost reduced by 2 (the cast itself leaves the hand): deck {player.DeckZone.Count} (was {deck}), "
            + $"hand {player.HandZone.Count} (was {hand}), a 0-cost minion {(discounted == null ? "missing" : "in hand")}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
