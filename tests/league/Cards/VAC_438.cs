using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 旅行社职员（VAC_438，引擎文件 Sets/League/VAC_438.cs）：2 费 2/2 的中立海盗随从，
// 「战吼：发现一张任意职业的地标牌。」
// 断言：卡表数值；发现开着时战吼等答案；池子声明是任意职业（classMode Any）；离线池候选全是地标、
// 候选数点名（池子大小随实现数涨，不钉死）；选完发一次「在你发现一张牌后」、选中的地标进手牌；冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class VAC_438Proof
{
    private const string Id = "VAC_438";

    [GroupProof("card-VAC_438")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        PoolIsAnyClass();
        DiscoversLocation();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 2 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 2
            && card.Class == CardClass.NEUTRAL && card.Races.Contains(Race.PIRATE)
            && card[GameTag.BATTLECRY] == 1 && card[GameTag.DISCOVER] == 1,
            $"Travel Agent is a 2 mana 2/2 neutral Pirate minion with Battlecry and Discover: "
            + $"class {card.Class}, race {card.Races[0]}");
    }

    // 「任意职业」钉在池子声明上：filter 的 classMode 是 Any（Discover() 工厂是 ControllerAndNeutral，
    // 那是职业+中立的普通口径，不是这张的）；ClassDomain 按印的职业填 NEUTRAL。
    private static void PoolIsAnyClass()
    {
        Check(TravelAgent.AnyClassLocation().ClassMode == PoolClassMode.Any,
            "the declared location pool spans every class (classMode Any)");
        var requirement = TravelAgent.LocationPools().Single();
        Check(requirement.Name == "any-class-location" && requirement.Filter.Type == CardType.LOCATION,
            $"the pool requirement is the any-class location one: {requirement.Name}");
    }

    private static void DiscoversLocation()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var candidates = OfflineCardPools.Candidates(game, player.HeroClass, TravelAgent.AnyClassLocation(), TravelAgent.DbfId);
        Console.WriteLine("  location pool for this build: " + candidates.Count + " cards ("
            + string.Join(", ", candidates.Select(c => c.Id).OrderBy(c => c)) + ")");
        Check(candidates.Count > 0 && candidates.All(c => c.Type == CardType.LOCATION),
            $"the pool holds implemented locations only: {candidates.Count} candidates");
        Check(candidates.Select(c => c.Class).Distinct().Count() >= 2,
            "the pool spans more than one class: " + string.Join(", ", candidates.Select(c => c.Class).Distinct()));
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == Math.Min(3, candidates.Count),
            $"the battlecry opens the discover: {MechanicProof.PendingOptions(game, player)} options");
        var listener = new MechanicProof.DiscoverListener(player);
        var picked = MechanicProof.AnswerRaisesDiscoverEvent(game, player, listener);
        Check(MechanicProof.PendingOptions(game, player) == 0, "the choice is answered");
        Check(picked.Zone == player.HandZone && picked.Card.Type == CardType.LOCATION,
            $"the discovered location is in hand: {picked.Zone.Type}, type {picked.Card.Type}");
        Check(player.DeckZone.Count == deckBefore, $"the offline pool leaves the deck alone: {player.DeckZone.Count} vs {deckBefore}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("travel-agent", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Travel Agent was played in the smoke games");
        Console.WriteLine("  Travel Agent was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
