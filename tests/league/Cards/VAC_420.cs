using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 纳瑞安·柔想（VAC_420，引擎文件 Sets/League/VAC_420.cs）的逐卡证明：卡表数值、卡面文本、
// 预知命运记号牌不在注册表（运行时口径不造）、战吼按牌库顶拿两张复制（牌库不动、手里两张同牌）、
// 复制打出去就是那张牌（火球照打）、牌库空时什么都没有、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class NarainSoothfancyProof
{
    private const string Id = "VAC_420";
    private const string Fortune = "VAC_420t";
    private const string Fireball = "CS2_029";

    [GroupProof("card-VAC_420")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        GetsTwoCopiesOfTheTopCard();
        ACopyPlaysLikeTheCard();
        EmptyDeckGetsNothing();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.LEGENDARY,
            $"Narain Soothfancy is a 4 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} {card.Class} legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: Get two Fortunes that are copies of the top card of your deck."), $"its text: {text}");
        Check(Cards.FromId(Fortune) != null,
            "the Fortune token VAC_420t has a league row (facts definition; this build takes plain copies as declared, the token row is spare)");
    }

    // 牌库顶是火球：手里多两张火球（复制的复制品也照火球打），牌库一张不少。
    private static void GetsTwoCopiesOfTheTopCard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Fireball);
        PutOnTop(player, Fireball);
        int deckBefore = player.DeckZone.Count;
        int handBefore = player.HandZone.Count;
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.Hand(player).Count(p => p == Fireball) == 2,
            $"two Fortunes that are copies of the top card: {MechanicProof.Hand(player).Count(p => p == Fireball)} fireballs");
        Check(player.HandZone.Count == handBefore - 1 + 2, "the two copies entered the hand");
        Check(player.DeckZone.Count == deckBefore, "the deck is not touched");
    }

    // 复制照原牌打：牌库顶火球的复制打出去烧对手英雄 6 点，花火球的费用（4）。
    private static void ACopyPlaysLikeTheCard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, Fireball);
        PutOnTop(player, Fireball);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Mana(player, 10);
        var copy = player.HandZone.Last(p => p.Card.Id == Fireball);
        MechanicProof.Play(player, copy, foe.Hero);
        Check(foe.Hero.Damage == 6, $"the copy hit the enemy hero: {foe.Hero.Damage} damage");
        Check(player.RemainingMana == 6, $"it cost the fireball's 4 mana: {player.RemainingMana} left");
    }

    // 牌库空：一张预知命运都没有，手里只有纳瑞安自己（已下场）——即手牌不变。
    private static void EmptyDeckGetsNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        while (player.DeckZone.Count > 0) Generic.Draw(player);
        MechanicProof.Mana(player, 10);
        int handBefore = player.HandZone.Count;
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.DeckZone.IsEmpty && player.HandZone.Count == handBefore - 1,
            "an empty deck yields nothing");
    }

    // 冒烟：他在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("narain", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Narain Soothfancy was played in the smoke games");
        Console.WriteLine($"  Narain Soothfancy was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    // 置顶（MechanicProof 没有置顶 API）：SetHand 先把牌放手里，再塞回牌库顶——DeckZone 的顶是
    // 末端（TopCard = _entities[_count-1]），Add 不带 position 落在末尾就是顶；Shuffle=false 测试局顶序完全可控。
    private static void PutOnTop(Controller player, string id)
    {
        var playable = MechanicProof.InHand(player, id);
        player.DeckZone.Add(player.HandZone.Remove(playable));
    }
}
