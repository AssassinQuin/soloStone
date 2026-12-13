using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks.PlayerTasks;

// 「在你交易此牌后」（Actions/TradeRules.cs，判定在交易动作 TradeCardTask 的结尾，出处是 Tradeable 页的备注）。
// 正面：交易走完（替代牌抽到手、被交易的牌回牌库的随机位置），被交易的铁匠锤在牌库里带着 +2 耐久；
// 抽回来打出去是 5/3。反面：交易抽到的替代牌哪怕是同一张卡的另一份，它不是被交易的那张，不加；
// 别的可交易的牌（哈特之森 ETC_208，没有声明交易后任务）交易时什么都不发生。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class AfterTradeProof
{
    private const string Hammer = "DED_527";
    private const string Stranglethorn = "ETC_208";      // 可交易、没有交易后任务的猎人法术
    private const string Raptor = MechanicProof.Raptor;  // 2 费 3/2，交易抽到的替代牌

    [GroupProof("after-trade")]
    internal static void Run()
    {
        MechanicProof.Registered(Hammer);
        TradedHammerForgesInTheDeck();
        TheDrawnReplacementIsNotTraded();
        OtherTradeableCardsDoNothing();
    }

    private static TradeCardTask TradeOf(Controller player, IPlayable card) =>
        player.Options().OfType<TradeCardTask>().FirstOrDefault(t => t.Source.Id == card.Id);

    // 交易走完：1 费、替代牌抽到手、被交易的铁匠锤回牌库并且耐久是 3；抽回来打出去是 5/3。
    private static void TradedHammerForgesInTheDeck()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Hammer);
        LeagueCardsProof.PutOnTop(player, Raptor);   // 替代牌：一个随从，肯定不是铁匠锤
        int deckBefore = player.DeckZone.Count;
        var hammer = player.HandZone.Single(c => c.Card.Id == Hammer);
        MechanicProof.Mana(player, 10);
        var trade = TradeOf(player, hammer);
        Check(trade != null, "trading the hammer is a legal action");
        Check(game.Process(trade), "trading the hammer is accepted");
        Check(player.UsedMana == 1, $"the trade costs 1 mana: {player.UsedMana} used");
        Check(player.HandZone.Count == 1 && player.HandZone.Single().Card.Id == Raptor,
            $"the replacement was drawn from the top of the deck: [{string.Join(", ", player.HandZone.Select(c => c.Card.Id))}]");
        Check(player.DeckZone.Count == deckBefore, $"the deck is back to {deckBefore} cards: {player.DeckZone.Count}");
        Check(hammer.Zone.Type == Zone.DECK, "the traded hammer is back in the deck");
        Check(hammer[GameTag.DURABILITY] == 3,
            $"the traded hammer forged to 3 Durability in the deck: {hammer[GameTag.DURABILITY]}");

        // 再抽回来：交易把它放进了随机位置，用引擎自己的牌库顶移动（不洗牌）把它摆到顶上，抽一次就是它。
        // 一路抽会把手牌抽满，锤就烧掉了。
        player.DeckZone.PutOnTop(hammer);
        Generic.Draw(player);
        Check(hammer.Zone == player.HandZone, "the traded hammer was drawn back into the hand");
        MechanicProof.Play(player, hammer);
        Check(player.Hero.Weapon == hammer && player.Hero.Weapon.AttackDamage == 5 && player.Hero.Weapon.Durability == 3,
            $"played, the traded hammer is an equipped 5/3: {player.Hero.Weapon?.AttackDamage}/{player.Hero.Weapon?.Durability}");
    }

    // 替代牌就是另一把铁匠锤：它不是被交易的那张，不加耐久；打出去是 5/1。被交易的那把再抽回来打出去还是 5/3。
    private static void TheDrawnReplacementIsNotTraded()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Hammer);
        LeagueCardsProof.PutOnTop(player, Hammer);   // 牌库顶是另一把
        var traded = player.HandZone.Single(c => c.Card.Id == Hammer);
        MechanicProof.Mana(player, 10);
        var trade = TradeOf(player, traded);
        Check(trade != null, "trading the hammer is a legal action");
        Check(game.Process(trade), "trading the hammer is accepted");
        var replacement = player.HandZone.Single(c => c.Card.Id == Hammer);
        Check(replacement.Id != traded.Id, "the drawn copy is another entity");
        Check(traded.Zone.Type == Zone.DECK && traded[GameTag.DURABILITY] == 3,
            $"the traded one forged in the deck: {traded[GameTag.DURABILITY]}");
        Check(replacement[GameTag.DURABILITY] == 1,
            $"the drawn copy was not traded and is still 5/1: {replacement[GameTag.DURABILITY]}");
        MechanicProof.Play(player, replacement);
        Check(player.Hero.Weapon == replacement && player.Hero.Weapon.Durability == 1,
            "played, the untraded copy is a 5/1");

        player.DeckZone.PutOnTop(traded);
        Generic.Draw(player);
        Check(traded.Zone == player.HandZone, "the traded hammer was drawn back into the hand");
        MechanicProof.Play(player, traded);
        Check(player.Hero.Weapon == traded && player.Hero.Weapon.Durability == 3,
            $"played, the traded hammer is an equipped 5/3: {player.Hero.Weapon?.Durability}");
    }

    // 别的可交易的牌（哈特之森，没有交易后任务）交易时什么都不发生：交易照走，牌回牌库，身上什么都不挂。
    private static void OtherTradeableCardsDoNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Stranglethorn);
        MechanicProof.Mana(player, 10);
        var card = player.HandZone.Single(c => c.Card.Id == Stranglethorn);
        Check(Cards.FromId(Stranglethorn)[GameTag.TRADEABLE] == 1, "Stranglethorn Heart is tradeable");
        int deckBefore = player.DeckZone.Count;
        var trade = TradeOf(player, card);
        Check(trade != null, "trading Stranglethorn Heart is a legal action");
        Check(game.Process(trade), "trading Stranglethorn Heart is accepted");
        Check(card.Zone.Type == Zone.DECK && player.DeckZone.Count == deckBefore,
            "the traded card is back in the deck and the replacement was drawn");
        Check(card.AppliedEnchantments == null || card.AppliedEnchantments.Count == 0,
            "nothing attached to a card without an after-trade task");
        Check(card.Cost == Cards.FromId(Stranglethorn).Cost,
            $"its cost is untouched: {card.Cost}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
