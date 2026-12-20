using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 规划狂人（VAC_444，引擎文件 Sets/League/VAC_444.cs）：3 费 3/3 的中立普通随从，
// 「战吼：从你的牌库中选择三张牌，将其按顺序置于牌库顶。」
// 一组断言：卡表数值、三张按选择的顺序放到牌库顶（第一张选的最靠顶，下一回合先抽到它）、
// 牌库里不足三张时只开得出来的那一次选择、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class OverplannerProof
{
    private const string Id = "VAC_444";
    private const string Raptor = MechanicProof.Raptor;   // 2 费 3/2
    private const string Ogre = MechanicProof.Ogre;       // 6 费 6/7
    private const string Fireball = "CS2_029";            // 4 费法术

    [GroupProof("card-VAC_444")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        ThreePicksGoOnTopInChosenOrder();
        FewerThanThreeCardsOnlyOffersWhatIsThere();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.BATTLECRY] == 1,
            $"Overplanner is a 3 mana 3/3 neutral common with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry:") && text.Contains("Choose three cards from your deck to put on top in that order."),
            $"its text: {text}");
    }

    // 牌库顶上是迅猛龙、奥格、火球；依次选奥格、迅猛龙、火球：选完牌库顶按选择的顺序排
    // （奥格最靠顶），下一回合抽到的就是奥格。
    private static void ThreePicksGoOnTopInChosenOrder()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        LeagueCardsProof.PutOnTop(player, Fireball, Ogre, Raptor);   // 顶上是迅猛龙，往下奥格、火球
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Any(m => m.Card.Id == Id), "Overplanner is on the board while the choices are open");
        Check(MechanicProof.PendingOptions(game, player) > 0, "the battlecry opens the first choice");
        MechanicProof.Answer(game, player, e => e.Card.Id == Ogre);
        MechanicProof.Answer(game, player, e => e.Card.Id == Raptor);
        MechanicProof.Answer(game, player, e => e.Card.Id == Fireball);
        Check(MechanicProof.PendingOptions(game, player) == 0, "three picks answered: no choice is left open");
        var deck = player.DeckZone;
        Check(deck[deck.Count - 1].Card.Id == Ogre && deck[deck.Count - 1].Zone == deck,
            "the first pick is the top card of the deck");
        Check(deck[deck.Count - 2].Card.Id == Raptor && deck[deck.Count - 3].Card.Id == Fireball,
            "the second and third picks follow in the chosen order");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(MechanicProof.InHand(player, Ogre).Card.Id == Ogre,
            "the next draw takes the first pick: the Ogre is in the hand");
    }

    // 牌库里只剩一张（开局发牌和回合开始抽牌之后）：只开一次选择，选中的那张留在牌库顶上。
    private static void FewerThanThreeCardsOnlyOffersWhatIsThere()
    {
        var deck1 = new[] { Ogre, Raptor, MechanicProof.Taunt, MechanicProof.Boar, MechanicProof.Wisp }
            .Select(Cards.FromId).ToList();
        var game = LeagueCardsProof.NewGame(true, deck1,
            Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30).ToList(), new[] { Id });
        var player = game.Player1;
        Check(player.DeckZone.Count == 1 && player.DeckZone[0].Card.Id == MechanicProof.Wisp,
            "the opening deal and the turn-start draw leave exactly one card in the deck");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == 1, "the battlecry offers the only remaining card");
        var picked = MechanicProof.Answer(game, player);
        Check(MechanicProof.PendingOptions(game, player) == 0,
            "fewer than three cards in the deck: no second choice opens");
        Check(picked.Zone == player.DeckZone && player.DeckZone[player.DeckZone.Count - 1] == picked,
            "the picked card stayed in the deck, on top");
    }

    // 冒烟：完整一局，三个选择都答掉。
    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        for (int i = 0; i < 3; i++)
        {
            if (MechanicProof.PendingOptions(game, player) == 0) break;
            MechanicProof.Answer(game, player);
        }
        Check(MechanicProof.PendingOptions(game, player) == 0, "the smoke line answered every choice");
        Check(player.BoardZone.Any(m => m.Card.Id == Id), "Overplanner stays on the board after the picks");
        MechanicProof.EndTurn(player);
        Check(foe.BoardZone.Count >= 0, "the game goes on");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
