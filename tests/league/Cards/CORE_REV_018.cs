using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 雷纳索尔王子（CORE_REV_018，核心系列的重印，引擎文件 Sets/League/CORE_REV_018.cs）：3 费 3/4 中立传说，效果是被动的
// （牌表带他开局 40 血），卡上没有 Power；规则在 Actions/DeckbuildingRules，同 REV_018（原版的规则场景在 RenathalProof）。
// 这里钉的是重印版自己也吃到那两条规则（开局 40 血、和阿扎莉娜不同牌表），乐队也拒收它。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CORE_REV_018Proof
{
    private const string Id = "CORE_REV_018";

    [GroupProof("card-CORE_REV_018")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 4 && card.Type == CardType.MINION
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.BATTLECRY] == 0,
            "Prince Renathal (Core) is a 3 mana 3/4 neutral legend without a Battlecry");
        Check(card.Power == null, "his rule is passive: the card has no Power");
        Check(card.Identity.Equals(Cards.FromId(DeckbuildingRules.Renathal).Identity),
            "the Core reprint is one card with Prince Renathal (REV_018) for every rule that compares cards");
        StartsAt40();
        NoChangeAfterwards();
        RefusedWithAzalina();
        NotInTheBand();
    }

    private static List<Card> DeckOf(string card, int count) =>
        new List<Card> { Cards.FromId(card) }.Concat(Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), count - 1)).ToList();
    private static List<Card> Wisps(int count) => Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), count).ToList();

    // 开局牌表里有他：那名玩家开局 40 血，对面还是 30。
    private static void StartsAt40()
    {
        var game = SideboardProof.NewGame(DeckOf(Id, 40), Wisps(30));
        Check(game.Player1.Hero.BaseHealth == 40 && game.Player1.Hero.Health == 40
            && game.Player2.Hero.BaseHealth == 30 && game.Player2.Hero.Health == 30,
            $"the deck with the Core Prince Renathal starts at 40 Health, the other at 30: {game.Player1.Hero.Health} / {game.Player2.Hero.Health}");
    }

    // 开局牌表里没有他的对局：打出一支什么都不改，他就是一张普通的 3/4。
    private static void NoChangeAfterwards()
    {
        var game = SideboardProof.NewGame(Wisps(30), Wisps(30));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Raptor);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.BaseHealth == 30 && player.Hero.Health == 30,
            $"playing him in a game whose decks did not start with him changes nothing: {player.Hero.Health}");
        Check(player.BoardZone.Any(m => m.Card.Id == Id && m.AttackDamage == 3 && m.Health == 4), "he is in play as an ordinary 3/4");
    }

    // 带他和裂魂者阿扎莉娜的牌表拒开：Validate 说出来，建对局也开不起来。
    private static void RefusedWithAzalina()
    {
        var both = DeckOf(Id, 29);
        both.Add(Cards.FromId(DeckbuildingRules.Azalina));
        string message = null;
        try { DeckbuildingRules.Validate(both.Select(c => c.Id), null, FormatType.FT_WILD, heroClass: CardClass.INVALID); }
        catch (InvalidOperationException e) { message = e.Message; }
        Check(message != null && message.Contains("Renathal") && message.Contains(DeckbuildingRules.Azalina),
            "Validate refuses a deck that holds the Core Prince Renathal and Azalina and names both: " + message);
        var mixed = DeckOf(Id, 40);
        mixed.Add(Cards.FromId(DeckbuildingRules.Azalina));
        try { SideboardProof.NewGame(mixed, Wisps(30)); }
        catch (InvalidOperationException e)
        {
            Check(e.Message.Contains("Renathal") && e.Message.Contains(DeckbuildingRules.Azalina), "building the game refuses the deck: " + e.Message);
            return;
        }
        Check(false, "a game whose decks hold both cards is refused");
    }

    // 乐队拒收他，同原版 REV_018（SideboardProof 的乐队校验里钉了同一条）。
    private static void NotInTheBand()
    {
        var deck = new[] { SideboardProof.Manager }.Concat(Enumerable.Repeat(MechanicProof.Wisp, 29)).ToArray();
        string message = null;
        try
        {
            DeckbuildingRules.Validate(deck, SideboardProof.Band(MechanicProof.Raptor, MechanicProof.Ogre, Id),
                FormatType.FT_WILD, heroClass: CardClass.INVALID);
        }
        catch (InvalidOperationException e) { message = e.Message; }
        Check(message?.Contains("Invalid deckbuilding sideboard") == true,
            "a band that holds the Core Prince Renathal is refused: " + message);
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
