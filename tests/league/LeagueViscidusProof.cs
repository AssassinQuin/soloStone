using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 液压压裂（WW_092）和粘液虚空之室（WON_103）：在指定的几张现有牌里选一张（T2 任务 4）。
// 选中必须是原实体：炉底燃料被选中弃掉、没被选中被销毁时，它自己的效果都照发。
// 选择走引擎自己的 GENERAL 选择：Options() 里的 ChooseTask 和 GetPendingDecisions()/TryAnswer() 都答得了。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueViscidusProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-fracking-viscidus")]
    internal static void Run()
    {
        Fracking();
        FrackingFuel();
        FrackingSmallDeck();
        ChamberOfViscidus();
        TooFewCards();
        Snapshots();
        Console.WriteLine("PASS league fracking viscidus: Fracking and Chamber of Viscidus offer existing entities"
            + " through an engine-owned choice, keep the chosen original, destroy or discard the rest through"
            + " the proper blocks, Fracking with a three-card deck ends with the chosen card in hand,"
            + " and the pending choice survives a snapshot round-trip");
    }

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    // 双方 10 张 CS2_168 的牌表；开局发完一号玩家手里 4 张、牌库 6 张。
    private static Game NewGame() => LeagueCardsProof.NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10));

    // 按从上往下（bottomToTop 的逆序更好记：最后给的在最底下）把牌插到牌库底：Add(entity, 0) 是插到最底下，
    // 所以先给最上面的那张，最后给最底下的那张。
    private static void PutAtBottom(Controller player, params string[] idsUpperToBottom)
    {
        foreach (var id in idsUpperToBottom)
            player.DeckZone.Add(Entity.FromCard(player, Cards.FromId(id)), 0);
    }

    // 牌库底三张（下标 0 是最底下）。
    private static IPlayable[] BottomThree(Controller player) => player.DeckZone.Take(3).ToArray();

    // 回答挂起的选择：从 Options() 的 ChooseTask 里挑选中实体的那一个，照玩家那样答。
    private static void Answer(Controller player, IPlayable chosen)
    {
        var task = player.Options().OfType<ChooseTask>().SingleOrDefault(t => t.Choices[0] == chosen.Id);
        Check(task != null, "the offered choice shows as a ChooseTask in Options()");
        Check(player.Game.Process(task), "answering through ChooseTask is accepted");
    }

    // 液压压裂：牌库底三张 168/120/121，手牌只有它自己。选 120：手里就是那个原实体，
    // 牌库少 3 张，另外两张进墓地。
    private static void Fracking()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        PutAtBottom(player, "CS2_121", "CS2_120", "CS2_168");
        var bottom = BottomThree(player);
        Check(bottom.Select(p => p.Card.Id).SequenceEqual(new[] { "CS2_168", "CS2_120", "CS2_121" }),
            "the bottom three of the deck are as placed: " + string.Join(",", bottom.Select(p => p.Card.Id)));
        int deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, "WW_092");
        Check(player.HandZone.IsEmpty, "casting Fracking empties the hand");
        Check(player.Choice != null && player.Choice.ChoiceType == ChoiceType.GENERAL, "a general choice is pending");
        Check(player.Choice.Choices.SequenceEqual(bottom.Select(p => p.Id)),
            "the pending options are exactly the three bottom entities");
        var options = player.Options().OfType<ChooseTask>().ToArray();
        Check(options.Length == 3 && options.Select(t => t.Choices[0]).SequenceEqual(bottom.Select(p => p.Id)),
            "the pending choice shows as three ChooseTasks in Options()");
        var chosen = bottom[1];
        Answer(player, chosen);
        Check(player.HandZone.Count == 1 && player.HandZone.Single().Id == chosen.Id,
            "the hand holds the chosen CS2_120 entity itself");
        Check(player.DeckZone.Count == deck - 3, $"the deck lost exactly the three offered cards: {player.DeckZone.Count} left, was {deck}");
        Check(player.GraveyardZone.Any(c => c.Id == bottom[0].Id) && player.GraveyardZone.Any(c => c.Id == bottom[2].Id),
            "the two not chosen are in the graveyard");
    }

    // 液压压裂挑走炉底燃料旁边那张：没选中的炉底燃料被销毁（进墓地）并抽 2。
    private static void FrackingFuel()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        PutAtBottom(player, "CS2_121", "CS2_120", "WW_441");
        var bottom = BottomThree(player);
        int deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, "WW_092");
        var chosen = bottom[1];
        Answer(player, chosen);
        Check(player.GraveyardZone.Any(c => c.Id == bottom[0].Id), "the unchosen Furnace Fuel was destroyed into the graveyard");
        Check(player.HandZone.Count == 3, $"the hand holds the chosen card plus the two Furnace Fuel drew: [{string.Join(",", HandIds(player))}]");
        Check(player.HandZone.Any(c => c.Id == chosen.Id), "the chosen CS2_120 is in hand");
        Check(player.DeckZone.Count == deck - 5, $"the deck lost the offered three and the two Furnace Fuel drew: {player.DeckZone.Count} left, was {deck}");
    }

    // 牌库只剩牌库底那三张，其中有炉底燃料：没选中的两张一次销毁（都进墓地）之后燃料才抽 2——
    // 抽到的是选中的那张，第二次抽牌时牌库已空、吃 1 点疲劳；选中的那张已经在手里，不再抽。
    // 自对弈打到这一步时，引擎原来会抛“要抽的牌不在牌库里”。
    private static void FrackingSmallDeck()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        PutAtBottom(player, "CS2_168", "CS2_120", "WW_441");
        var bottom = BottomThree(player);
        Check(player.DeckZone.Count == 3, $"the deck holds exactly the three offered cards: {player.DeckZone.Count}");
        int health = player.Hero.Health;
        LeagueCardsProof.Play(game, "WW_092");
        Answer(player, bottom[1]);
        Check(player.GraveyardZone.Any(c => c.Id == bottom[0].Id) && player.GraveyardZone.Any(c => c.Id == bottom[2].Id),
            "the Furnace Fuel and the other unchosen card are both in the graveyard");
        Check(player.HandZone.Count == 1 && player.HandZone.Single().Id == bottom[1].Id,
            $"the hand holds the chosen card, which Furnace Fuel's draw took: [{string.Join(",", HandIds(player))}]");
        Check(player.DeckZone.IsEmpty, $"the deck is empty: {player.DeckZone.Count} left");
        Check(player.Hero.Health == health - 1,
            $"Furnace Fuel's second draw hits fatigue for 1: hero at {player.Hero.Health}, was {health}");
    }

    // 粘液虚空之室：手里 4 张（有一张炉底燃料），打出后手里 3 张；激活给 3 个来自手牌的选项；
    // 选炉底燃料：真的弃掉（进墓地、抽 2），地标再抽 2，手里 6 张，耐久 2 变 1。
    // 空手激活：没有选择，照样抽 2。
    private static void ChamberOfViscidus()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WON_103", "WW_441", "CS2_029", "CS2_029");
        LeagueCardsProof.Play(game, "WON_103");
        Check(player.HandZone.Count == 3, $"casting the location leaves three cards in hand: [{string.Join(",", HandIds(player))}]");
        var location = player.BoardZone.GetLocations().Single(l => l.Card.Id == "WON_103");
        Check(location.Durability == 2, "the location starts at durability 2");
        Check(game.Process(new ActivateLocationTask(player, location)), "activating the location is accepted");
        Check(player.Choice != null, "activating opens a choice");
        var offered = player.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offered.Length == 3 && offered.All(p => p.Zone == player.HandZone), "three offers, all from the hand");
        var fuel = InHand(player, "WW_441");
        Answer(player, fuel);
        Check(fuel.Zone.Type == Zone.GRAVEYARD, "the chosen Furnace Fuel is discarded into the graveyard");
        Check(player.HandZone.Count == 6, $"two others stay, Furnace Fuel drew 2 and the location drew 2: [{string.Join(",", HandIds(player))}]");
        Check(location.Durability == 1, "the activation spent one durability");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WON_103");
        LeagueCardsProof.Play(game, "WON_103");
        location = player.BoardZone.GetLocations().Single(l => l.Card.Id == "WON_103");
        Check(game.Process(new ActivateLocationTask(player, location)), "activating with an empty hand is accepted");
        Check(player.Choice == null, "no choice opens with an empty hand");
        Check(player.HandZone.Count == 2, $"the location still draws two cards: [{string.Join(",", HandIds(player))}]");
        Check(location.Durability == 1, "the activation still spent one durability");
    }

    // 不够三张：牌库只剩 1 张时液压压裂给 1 个选项；手里只剩 2 张时地标给 2 个。其余效果照做。
    private static void TooFewCards()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        var keep = player.DeckZone.Take(1).Single();
        foreach (var card in player.DeckZone.Skip(1).ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        Check(player.DeckZone.Count == 1 && player.DeckZone.Single().Id == keep.Id, "one card is left in the deck");
        LeagueCardsProof.Play(game, "WW_092");
        Check(player.Choice != null && player.Choice.Choices.Count == 1, "Fracking offers its single card");
        var offered = game.IdEntityDic[player.Choice.Choices[0]];
        Answer(player, offered);
        Check(player.HandZone.Count == 1 && player.HandZone.Single().Id == offered.Id, "answering draws the offered card");
        Check(player.DeckZone.IsEmpty, "the deck is empty after the draw");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WON_103", "CS2_029", "CS2_168");
        LeagueCardsProof.Play(game, "WON_103");
        var location = player.BoardZone.GetLocations().Single(l => l.Card.Id == "WON_103");
        Check(game.Process(new ActivateLocationTask(player, location)), "activating with two cards in hand is accepted");
        Check(player.Choice != null && player.Choice.Choices.Count == 2, "the location offers its two hand cards");
        Check(player.Choice.Choices.All(id => game.IdEntityDic[id].Zone == player.HandZone), "both offers come from the hand");
        var discard = game.IdEntityDic[player.Choice.Choices[0]];
        Answer(player, discard);
        Check(discard.Zone.Type == Zone.GRAVEYARD, "the chosen card is discarded");
        Check(player.HandZone.Count == 3, $"one card stays and the location draws two: [{string.Join(",", HandIds(player))}]");
    }

    // 快照：液压压裂的选择挂着时存一份、读回来，同一个控制者还有同一个选择，读回后作答照样把选中的抽上来。
    private static void Snapshots()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        PutAtBottom(player, "CS2_121", "CS2_120", "CS2_168");
        var bottom = BottomThree(player);
        LeagueCardsProof.Play(game, "WW_092");
        var pending = player.Choice;
        Check(pending != null, "Fracking's choice is pending");
        var before = game.GetPendingDecisions().Single(d => d.ControllerId == player.Id);
        byte[] bytes = game.SaveSnapshot();
        var loaded = Game.LoadSnapshot(bytes);
        var kept = loaded.Player1.Choice;
        Check(kept != null && kept.DecisionId == pending.DecisionId, "the loaded game keeps the same pending choice");
        Check(kept.Controller.Id == player.Id, "the choice still belongs to the same controller");
        Check(kept.Choices.SequenceEqual(pending.Choices), "the same offers are pending after the round-trip");
        var after = loaded.GetPendingDecisions().Single(d => d.ControllerId == loaded.Player1.Id);
        Check(after.Kind == DecisionKind.GeneralChoice && after.Options.Select(o => o.EntityId).SequenceEqual(pending.Choices),
            "GetPendingDecisions shows the same general choice for the same controller");
        int chosen = pending.Choices[1];
        Check(loaded.TryAnswer(new DecisionAnswer(after.Id, loaded.Player1.Id, new[] { chosen }), out var error),
            "answering the loaded choice through TryAnswer is accepted: " + error);
        Check(loaded.Player1.HandZone.Count == 1 && loaded.Player1.HandZone.Single().Id == chosen,
            "answering the loaded game puts the chosen card into the hand");
        Check(loaded.Player1.GraveyardZone.Any(c => c.Id == bottom[0].Id) && loaded.Player1.GraveyardZone.Any(c => c.Id == bottom[2].Id),
            "the two not chosen are destroyed in the loaded game too");
    }
}
