using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 安插证据（REV_313，引擎文件 Sets/League/REV_313.cs）：1 费德鲁伊自然法术，「发现一张法术牌。
// 在本回合中，其法力值消耗减少（2）点。」
// 断言：卡表数值；发现开着时打出的收尾等答案；选完发一次「在你发现一张牌后」、带着选中的那张；
// 发现池全是可在发现者（proof 局里是猎人）套牌里的法术；发现的法术进手且本回合 -2（选费用 >= 2 的）；
// 回合结束减费消失；冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class REV_313Proof
{
    private const string Id = "REV_313", Enchant = "REV_313e";

    [GroupProof("card-REV_313")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        DiscoversHoldsAndDiscounts();
        DiscountExpiresAtTurnEnd();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1 && card.Class == CardClass.DRUID
            && card[GameTag.SPELL_SCHOOL] == 4 && card[GameTag.DISCOVER] == 1,
            $"Planted Evidence is a 1 mana Druid nature spell with Discover: cost {card.Cost}, "
            + $"class {card.Class}, school {card[GameTag.SPELL_SCHOOL]}");
        Check(LeagueFacts.IsLeagueAdded(Id), "Planted Evidence is league-added, so it stays out of the legacy random pools");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant[GameTag.TAG_ONE_TURN_EFFECT] == 1,
            $"Ripe Spell is the one-turn enchantment: type {enchant.Type}, "
            + $"one-turn tag {enchant[GameTag.TAG_ONE_TURN_EFFECT]}");
    }

    private static void DiscoversHoldsAndDiscounts()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 1);
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) > 0, "the discover holds the play open");
        var listener = new MechanicProof.DiscoverListener(player);
        var chosen = MechanicProof.AnswerRaisesDiscoverEvent(game, player, listener,
            prefer: c => c.Card.Type == CardType.SPELL && c.Card.Cost >= 2);
        Check(MechanicProof.PendingOptions(game, player) == 0, "the choice is answered");
        Check(chosen.Card.Type == CardType.SPELL, $"the pool offered a spell: {chosen.Card.Type}");
        // 发现池按发现者的职业加中立走（CoreCostPools.Spell() 的 ControllerAndNeutral）：proof 局的一号
        // 玩家是猎人（GameConfig 默认），池里就应是可在猎人套牌里的法术。
        Check(CardClassRules.IsAllowedInDeck(chosen.Card, player.HeroClass),
            $"the offered spell fits the discoverer's deck: {chosen.Card.Class} for a {player.HeroClass} hero");
        Check(player.DeckZone.Count == deckBefore, $"the offline pool leaves the deck alone: {player.DeckZone.Count} vs {deckBefore}");
        Check(chosen.Zone == player.HandZone, $"the discovered spell is in hand: {chosen.Zone.Type}");
        var fromTable = Cards.FromId(chosen.Card.Id);
        Check(chosen.Cost == fromTable.Cost - 2,
            $"the discovered spell costs two less this turn: {fromTable.Cost} -> {chosen.Cost}");
        Console.WriteLine("  picked " + chosen.Card.Id + " (" + fromTable.Cost + " -> " + chosen.Cost + ")");
    }

    private static void DiscountExpiresAtTurnEnd()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var chosen = MechanicProof.Answer(game, player, prefer: c => c.Card.Type == CardType.SPELL && c.Card.Cost >= 2);
        var fromTable = Cards.FromId(chosen.Card.Id);
        Check(chosen.Cost == fromTable.Cost - 2, $"set up: the discount is on ({fromTable.Cost} -> {chosen.Cost})");
        MechanicProof.EndTurn(player);
        Check(chosen.Cost == fromTable.Cost,
            $"the one-turn discount is gone at the holder's turn end: {fromTable.Cost} vs {chosen.Cost}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("planted-evidence", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Planted Evidence was played in the smoke games");
        Console.WriteLine("  Planted Evidence was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
