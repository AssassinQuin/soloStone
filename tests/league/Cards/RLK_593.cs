using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 洛瑟玛·塞隆（RLK_593，引擎文件 Sets/League/RLK_593.cs）：7 费 7/7 的中立传说随从，
// 「战吼：使你牌库中所有随从牌的属性值翻倍。」
// 一组断言：卡表数值（本体和精英战术附魔）、牌库里的随从牌攻血翻倍（法术牌不动）、
// 手牌里的随从牌不动、翻过倍的牌抽到手还是翻倍的、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LorthemarTheronProof
{
    private const string Id = "RLK_593", Enchant = "RLK_593e";
    private const string Raptor = MechanicProof.Raptor;   // 2 费 3/2
    private const string Ogre = MechanicProof.Ogre;       // 6 费 6/7
    private const string Fireball = "CS2_029";            // 4 费法术，6 点伤害

    [GroupProof("card-RLK_593")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        DoublesDeckMinionsOnly();
        DoubledCardStaysDoubledWhenDrawn();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 7 && card[GameTag.ATK] == 7 && card[GameTag.HEALTH] == 7
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.BATTLECRY] == 1,
            $"Lor'themar Theron is a 7 mana 7/7 neutral legend with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Battlecry:") && text.Contains("Double the stats of all minions in your deck."),
            $"his text: {text}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT, "Superior Strategy is the doubling enchantment of the battlecry");
    }

    // 牌库里顶上三张：迅猛龙（3/2）、奥格（6/7）、火球（法术）。战吼后随从牌翻倍、法术牌不动，
    // 手里另一张迅猛龙也不动。
    private static void DoublesDeckMinionsOnly()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Raptor);
        LeagueCardsProof.PutOnTop(player, Fireball, Ogre, Raptor);   // 顶上是迅猛龙，往下奥格、火球
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var deck = player.DeckZone;
        var deckRaptor = deck[deck.Count - 1];
        var deckOgre = deck[deck.Count - 2];
        var deckFireball = deck[deck.Count - 3];
        Check(deckRaptor.Card.Id == Raptor && deckRaptor[GameTag.ATK] == 6 && deckRaptor[GameTag.HEALTH] == 4,
            $"the deck Raptor doubled to 6/4: {deckRaptor[GameTag.ATK]}/{deckRaptor[GameTag.HEALTH]}");
        Check(deckOgre.Card.Id == Ogre && deckOgre[GameTag.ATK] == 12 && deckOgre[GameTag.HEALTH] == 14,
            $"the deck Ogre doubled to 12/14: {deckOgre[GameTag.ATK]}/{deckOgre[GameTag.HEALTH]}");
        Check(deckFireball.Card.Id == Fireball && deckFireball.Cost == 4
            && deckFireball[GameTag.ATK] == 0 && deckFireball[GameTag.HEALTH] == 0,
            "the Fireball spell is untouched");
        var handRaptor = MechanicProof.InHand(player, Raptor);
        Check(handRaptor[GameTag.ATK] == 3 && handRaptor[GameTag.HEALTH] == 2,
            $"a Raptor already in the hand did not double: {handRaptor[GameTag.ATK]}/{handRaptor[GameTag.HEALTH]}");
    }

    // 翻倍落在牌库的实体上：下一回合抽到手还是翻倍的（6/4）。
    private static void DoubledCardStaysDoubledWhenDrawn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        LeagueCardsProof.PutOnTop(player, Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        var drawn = MechanicProof.InHand(player, Raptor);
        Check(drawn[GameTag.ATK] == 6 && drawn[GameTag.HEALTH] == 4,
            $"the doubled Raptor comes off the deck doubled: {drawn[GameTag.ATK]}/{drawn[GameTag.HEALTH]}");
    }

    // 冒烟：他在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("lorthemar", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Lor'themar Theron was played in the smoke games");
        Console.WriteLine($"  Lor'themar Theron was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
