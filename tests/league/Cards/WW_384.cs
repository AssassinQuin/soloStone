using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;

// 和善的银行职员（WW_384，引擎文件 Sets/League/WW_384.cs）：3 费 2/4 的牧师随从，「战吼：从你的牌库中
// 发现一张法术牌。快枪：改为从敌方牌库。」
// 断言：卡表数值；非快枪时从自己的牌库发现（选项是牌库原实体、全是法术，选中的被抽走、没选中的留在
// 牌库里，选完发一次「在你发现一张牌后」）；快枪时改为从敌方牌库（选中的进我的手牌）；牌库里没有法术
// 就什么都不发生；冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WW_384Proof
{
    private const string Id = "WW_384";
    private const string Fireball = "CS2_029";           // 火球术，法术
    private const string ArcaneIntellect = "CS2_023";    // 奥术智慧，法术
    private const string Frostbolt = "CS2_024";          // 寒冰箭，法术
    private static readonly string[] DeckSpells = { Fireball, ArcaneIntellect, Frostbolt };

    [GroupProof("card-WW_384")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DiscoversSpellFromOwnDeck();
        QuickdrawDiscoversFromEnemyDeck();
        NoSpellsNothingHappens();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.PRIEST && card[GameTag.BATTLECRY] == 1 && card[(GameTag)2905] == 1
            && card[GameTag.DISCOVER] == 1,
            $"Benevolent Banker is a 3 mana 2/4 Priest minion with Battlecry, Quickdraw (tag 2905) and Discover: "
            + $"class {card.Class}, tags battlecry {card[GameTag.BATTLECRY]}, quickdraw {card[(GameTag)2905]}");
    }

    // 牌表：小精灵铺满，spells 放在深位（开局发走的只有顶上几张，深位的法术留在牌库里）。
    private static List<Card> DeckWithSpells(params string[] spells)
    {
        var deck = Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30).ToList();
        for (int i = 0; i < spells.Length; i++) deck[15 + i] = Cards.FromId(spells[i]);
        return deck;
    }

    // 读挂着的选择的选项实体（PickExisting 的选项就是牌库原实体）。
    private static IPlayable[] Offers(Game game, Controller player)
    {
        var pending = game.GetPendingDecisions().First(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options);
        return pending.Options.Select(o => (IPlayable)game.IdEntityDic[o.EntityId]).ToArray();
    }

    private static void DiscoversSpellFromOwnDeck()
    {
        var game = MechanicProof.NewGame(DeckWithSpells(DeckSpells), MechanicProof.Deck());
        var player = game.Player1;
        var opponent = game.Player2;
        // SetHand 走 AddHandPhase，KeywordRules 记进手的回合——第一回合摆进手，过两个回合它就不再是
        // 「这回合进的手牌」，战吼走非快枪的那一路（自己的牌库）。
        MechanicProof.SetHand(player, Id);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == 3, "the battlecry opens the discover with three options");
        var offers = Offers(game, player);
        Check(offers.All(o => o.Zone == player.DeckZone && o.Card.Type == CardType.SPELL),
            "the offers are the deck's own spells: " + string.Join(", ", offers.Select(o => o.Card.Id)));
        Check(offers.Select(o => o.Card.Id).OrderBy(p => p).SequenceEqual(DeckSpells.OrderBy(p => p)),
            "the three deck spells are offered once each");
        var listener = new MechanicProof.DiscoverListener(player);
        var picked = MechanicProof.AnswerRaisesDiscoverEvent(game, player, listener, prefer: c => c.Card.Id == Fireball);
        Check(picked.Zone == player.HandZone, $"the discovered spell was drawn into hand: {picked.Zone.Type}");
        Check(player.DeckZone.All(p => p.Card.Id != Fireball), "the deck no longer holds the picked spell");
        Check(player.DeckZone.Count(p => DeckSpells.Contains(p.Card.Id)) == 2,
            $"the spells not picked stay in the deck: {player.DeckZone.Count(p => DeckSpells.Contains(p.Card.Id))}");
    }

    private static void QuickdrawDiscoversFromEnemyDeck()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), DeckWithSpells(DeckSpells));
        var player = game.Player1;
        var opponent = game.Player2;
        int enemyDeckBefore = opponent.DeckZone.Count;
        // 快枪的前一半：这张牌是这一回合进的手牌（牌顶抽上来，QuickdrawProof 同款）。
        LeagueCardsProof.PutOnTop(player, Id);
        Generic.Draw(player);
        var banker = MechanicProof.InHand(player, Id);
        Check(KeywordRules.EnteredHandThisTurn(banker), "the banker was drawn this turn");
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, banker);
        Check(MechanicProof.PendingOptions(game, player) == 3, "the quickdraw battlecry opens the discover");
        var offers = Offers(game, player);
        Check(offers.All(o => o.Zone == opponent.DeckZone && o.Card.Type == CardType.SPELL),
            "on the quickdraw turn the offers come from the enemy deck: " + string.Join(", ", offers.Select(o => o.Card.Id)));
        var listener = new MechanicProof.DiscoverListener(player);
        var picked = MechanicProof.AnswerRaisesDiscoverEvent(game, player, listener, prefer: c => c.Card.Id == Fireball);
        Check(picked.Zone == player.HandZone && picked.Controller == player,
            $"the stolen spell is in my hand and mine now: {picked.Zone.Type}, controller {picked.Controller.Name}");
        Check(opponent.DeckZone.Count == enemyDeckBefore - 1,
            $"the enemy deck lost the picked spell: {opponent.DeckZone.Count} vs {enemyDeckBefore}");
        Check(player.DeckZone.Count(p => DeckSpells.Contains(p.Card.Id)) == 0, "my own deck never lost a spell");
    }

    private static void NoSpellsNothingHappens()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == 0, "no spells in the deck: no discover opens");
        Check(player.BoardZone.Count == 1, "the banker itself came down");
        Check(player.HandZone.Count == 0, "nothing was added to the hand");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("benevolent-banker", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Benevolent Banker was played in the smoke games");
        Console.WriteLine("  Benevolent Banker was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
