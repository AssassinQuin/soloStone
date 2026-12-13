using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 液力压裂（WW_092）和维希度斯的窟穴（WON_103）：在指定的几张现有牌里选一张（T2 任务 4）。
// 选中必须是原实体：炉底燃料被选中弃掉、没被选中被销毁时，它自己的效果都照发。
// 液力压裂回答后按选项的顺序逐张结算这三张（真实对局两局的日志）：轮到选中的抽上来，轮到没选中的销毁这一张，
// 炉底燃料“被销毁”抽 2 当场结算。手牌里“炉底燃料抽的两张”和“选中的那张”谁在前，取决于燃料在选项里
// 排在选中的之前还是之后。
// 轮到某一张时它已经不在牌库（被燃料抽走，或者抽到时手牌满烧掉了）就不再动它；两张燃料、手牌满、疲劳把英雄打死
// 这三种边角也各有一个场景钉着。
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
        FrackingChosenBeforeFuel();
        FrackingSmallDeck();
        FrackingFuelLast();
        FrackingFullHand();
        FrackingTwoFuels();
        FrackingFuelLethal();
        ChamberOfViscidus();
        TooFewCards();
        Snapshots();
        Console.WriteLine("PASS league fracking viscidus: Fracking and Chamber of Viscidus offer existing entities"
            + " through an engine-owned choice; Fracking settles the three offered cards one by one in option order,"
            + " drawing the chosen one and destroying each other card as it comes, so a destroyed Furnace Fuel draws"
            + " two cards ahead of the chosen card when it is offered first and behind it when it is offered last;"
            + " a card Furnace Fuel has drawn or burnt is left alone when its turn comes; two Furnace Fuels each draw"
            + " where they sit in the order; and fatigue that kills the hero mid-settlement still ends the game cleanly;"
            + " Chamber of Viscidus discards the chosen original through the proper block; and the pending choice"
            + " survives a snapshot round-trip");
    }

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    // 墓地里的卡牌 ID（从下标 0 起）。
    private static string[] GraveyardIds(Controller player) => player.GraveyardZone.Select(c => c.Card.Id).ToArray();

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

    // 牌库只剩给的那几张：原来的牌挪到搁置区，再把这几张照 PutAtBottom 的顺序（从上往下）放到牌库底。
    private static void DeckOfOnly(Controller player, params string[] idsUpperToBottom)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        PutAtBottom(player, idsUpperToBottom);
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

    // 液力压裂：牌库底三张 168/120/121，手牌只有它自己。选 120：手里就是那个原实体，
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

    // 液力压裂挑走炉底燃料旁边那张，炉底燃料在选项里排在最前（选项顺序 [炉底燃料, 选中的, 另一张]，和真实对局
    // 第二局一样）：燃料先销毁（进墓地）并抽 2，另一张再销毁，最后才轮到选中的那张抽上来。
    // 所以手牌从左到右是 [燃料抽到的第一张, 燃料抽到的第二张, 选中的那张]。
    // 期望值的依据：引擎原来把没选中的两张当成一次销毁、放在抽选中的之前，在这个摆法下结果碰巧一样，所以原来只查了
    // 手牌张数和“选中的在手里”；按选项顺序逐张结算之后，手牌顺序在两局日志里有了依据，补上顺序的断言把它钉住。
    private static void FrackingFuel()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        PutAtBottom(player, "CS2_121", "CS2_120", "WW_441");
        var bottom = BottomThree(player);
        Check(bottom.Select(p => p.Card.Id).SequenceEqual(new[] { "WW_441", "CS2_120", "CS2_121" }),
            "from the bottom up the deck ends with Furnace Fuel, CS2_120, CS2_121: " + string.Join(",", bottom.Select(p => p.Card.Id)));
        int deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, "WW_092");
        Check(player.Choice.Choices.SequenceEqual(bottom.Select(p => p.Id)), "the options come in deck order, Furnace Fuel first");
        var fuel = bottom[0];
        var chosen = bottom[1];
        var drawn = new[] { player.DeckZone[deck - 1], player.DeckZone[deck - 2] };   // 牌库顶的两张，先抽到的在前
        Answer(player, chosen);
        Check(fuel.Zone.Type == Zone.GRAVEYARD, "the unchosen Furnace Fuel is destroyed into the graveyard");
        Check(player.HandZone.Select(c => c.Id).SequenceEqual(new[] { drawn[0].Id, drawn[1].Id, chosen.Id }),
            $"the hand holds the two cards Furnace Fuel drew, then the chosen card: [{string.Join(",", HandIds(player))}]");
        Check(player.DeckZone.Count == deck - 5, $"the deck lost the offered three and the two Furnace Fuel drew: {player.DeckZone.Count} left, was {deck}");
        Check(bottom[2].Zone.Type == Zone.GRAVEYARD, "the other unchosen card is destroyed into the graveyard too");
    }

    // 真实对局第一局的选项顺序：[选中的, 另一张, 炉底燃料]。选中的先进手牌，另一张再销毁，燃料最后才销毁并抽 2，
    // 所以手牌从左到右是 [选中的那张, 燃料抽到的第一张, 燃料抽到的第二张]。
    // 这是和旧顺序差别最直接的一种摆法：引擎原来先销毁没选中的两张、再抽选中的，手牌会是 [抽到的, 抽到的, 选中的]。
    private static void FrackingChosenBeforeFuel()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        PutAtBottom(player, "WW_441", "CS2_121", "CS2_120");
        var bottom = BottomThree(player);
        Check(bottom.Select(p => p.Card.Id).SequenceEqual(new[] { "CS2_120", "CS2_121", "WW_441" }),
            "from the bottom up the deck ends with CS2_120, CS2_121, Furnace Fuel: " + string.Join(",", bottom.Select(p => p.Card.Id)));
        int deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, "WW_092");
        var chosen = bottom[0];
        var drawn = new[] { player.DeckZone[deck - 1], player.DeckZone[deck - 2] };   // 牌库顶的两张，先抽到的在前
        Answer(player, chosen);
        Check(player.HandZone.Select(c => c.Id).SequenceEqual(new[] { chosen.Id, drawn[0].Id, drawn[1].Id }),
            $"the hand holds the chosen card, then the two cards Furnace Fuel drew: [{string.Join(",", HandIds(player))}]");
        Check(player.DeckZone.Count == deck - 5, $"the deck lost the offered three and the two Furnace Fuel drew: {player.DeckZone.Count} left, was {deck}");
        Check(bottom[1].Zone.Type == Zone.GRAVEYARD && bottom[2].Zone.Type == Zone.GRAVEYARD,
            "the other card and Furnace Fuel are destroyed into the graveyard");
        // 三张里被销毁的是 121 和燃料；打出的 WW_092 自己照旧排在墓地最后。
        Check(GraveyardIds(player).SequenceEqual(new[] { "CS2_121", "WW_441", "WW_092" }),
            $"the graveyard holds the two destroyed cards, then the cast Fracking itself: [{string.Join(",", GraveyardIds(player))}]");
    }

    // 牌库只剩牌库底那三张，炉底燃料在选项里排在最前（选项顺序 [炉底燃料, 120, 168]），选 120：
    // 燃料先销毁并抽 2，把 168 和 120 都抽进手；轮到 120 时它已经在手牌，不再抽；轮到 168 时它也已经在手牌，不销毁。
    // 手牌是 [168, 120]，牌库空，没有疲劳，三张里只有燃料进了墓地。
    // 期望值的依据是真实对局两局的日志：结算顺序是选项顺序，不是“没选中的先一次销毁、再抽选中的”。
    // 引擎原来是后一种，这里的期望值曾是“燃料和 168 都进墓地、燃料抽到 120、第二次抽牌吃 1 点疲劳、手里只有 120”。
    // 更早的引擎在自对弈打到这一步时会抛“要抽的牌不在牌库里”。
    private static void FrackingSmallDeck()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        DeckOfOnly(player, "CS2_168", "CS2_120", "WW_441");
        var bottom = BottomThree(player);
        Check(player.DeckZone.Count == 3, $"the deck holds exactly the three offered cards: {player.DeckZone.Count}");
        int health = player.Hero.Health;
        LeagueCardsProof.Play(game, "WW_092");
        Answer(player, bottom[1]);
        Check(player.HandZone.Select(c => c.Id).SequenceEqual(new[] { bottom[2].Id, bottom[1].Id }),
            $"the hand holds CS2_168, then the chosen CS2_120, both drawn by Furnace Fuel: [{string.Join(",", HandIds(player))}]");
        Check(player.DeckZone.IsEmpty, $"the deck is empty: {player.DeckZone.Count} left");
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0,
            $"no draw hit fatigue: hero at {player.Hero.Health}, was {health}; fatigue {player.Hero.Fatigue}");
        Check(bottom[0].Zone.Type == Zone.GRAVEYARD && bottom[1].Zone.Type == Zone.HAND && bottom[2].Zone.Type == Zone.HAND,
            "of the offered three only Furnace Fuel is destroyed: zones " + string.Join(",", bottom.Select(p => p.Zone.Type)));
        // 打出的 WW_092 自己在回答结算完之后才进墓地，排在燃料后面。
        Check(GraveyardIds(player).SequenceEqual(new[] { "WW_441", "WW_092" }),
            $"the graveyard holds Furnace Fuel and the cast Fracking itself, nothing else: [{string.Join(",", GraveyardIds(player))}]");
    }

    // 炉底燃料在选项里排在最后（牌库底那一段里燃料在最上面：选项顺序 [168, 120, 炉底燃料]），选 120，牌库只剩这三张：
    // 168 先销毁，选中的 120 抽上来，最后燃料销毁、抽 2 时牌库已空，两次都吃疲劳。疲劳伤害一次比一次多 1
    // （Generic.PreDrawPhase：第一次 1 点，第二次 2 点），所以英雄掉 3 点血，疲劳计数到 2。
    // 三张里被销毁的是 168 和燃料这两张；墓地里除了它们，只有回答结算完才进墓地的 WW_092 自己。
    // 选中的在燃料之前进手牌，和真实对局第一局是同一边的先后（那一局牌库没抽空，燃料照样抽到了两张）。
    private static void FrackingFuelLast()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        DeckOfOnly(player, "WW_441", "CS2_120", "CS2_168");
        var bottom = BottomThree(player);
        Check(player.DeckZone.Count == 3, $"the deck holds exactly the three offered cards: {player.DeckZone.Count}");
        int health = player.Hero.Health;
        LeagueCardsProof.Play(game, "WW_092");
        Answer(player, bottom[1]);
        Check(player.HandZone.Select(c => c.Id).SequenceEqual(new[] { bottom[1].Id }),
            $"the hand holds only the chosen CS2_120: [{string.Join(",", HandIds(player))}]");
        Check(player.DeckZone.IsEmpty, $"the deck is empty: {player.DeckZone.Count} left");
        Check(player.Hero.Health == health - 3 && player.Hero.Fatigue == 2,
            $"Furnace Fuel's two draws hit fatigue for 1 and 2: hero at {player.Hero.Health}, was {health}; fatigue {player.Hero.Fatigue}");
        Check(bottom[0].Zone.Type == Zone.GRAVEYARD && bottom[1].Zone.Type == Zone.HAND && bottom[2].Zone.Type == Zone.GRAVEYARD,
            "CS2_168 and Furnace Fuel are destroyed and the chosen CS2_120 is in hand: zones " + string.Join(",", bottom.Select(p => p.Zone.Type)));
        // 和上面一样，打出的 WW_092 自己排在最后。
        Check(GraveyardIds(player).SequenceEqual(new[] { "CS2_168", "WW_441", "WW_092" }),
            $"the graveyard holds the two destroyed cards, then the cast Fracking itself: [{string.Join(",", GraveyardIds(player))}]");
    }

    // 手牌 10 张时打出液力压裂（手里剩 9 张），牌库只剩 [炉底燃料, 选中的 120, 121]：燃料先销毁并抽 2，
    // 第一张 121 进手（手牌满 10），第二张抽到的是选中的 120，手牌满被烧掉。轮到 120 时它已经不在牌库
    // （在墓地，是烧掉的，不是销毁的），不再动它：选中的那张没拿到，也不补抽。轮到 121 时它已经在手牌，不动。
    // 没有疲劳：第二次抽牌时牌库里还有牌，只是手牌满。手牌是 [原来的 9 张, 121]。
    private static void FrackingFullHand()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Enumerable.Repeat("CS2_168", 9).Append("WW_092").ToArray());
        DeckOfOnly(player, "CS2_121", "CS2_120", "WW_441");
        var bottom = BottomThree(player);
        int health = player.Hero.Health;
        LeagueCardsProof.Play(game, "WW_092");
        Check(player.HandZone.Count == 9, $"casting Fracking from a full hand leaves nine cards: {player.HandZone.Count}");
        Answer(player, bottom[1]);
        Check(player.HandZone.Count == 10 && player.HandZone.Last().Id == bottom[2].Id && player.HandZone.All(c => c.Id != bottom[1].Id),
            $"the hand is full again: the nine cards and CS2_121 drawn first, without the chosen card: [{string.Join(",", HandIds(player))}]");
        Check(bottom[1].Zone.Type == Zone.GRAVEYARD, "the chosen CS2_120, drawn second into a full hand, is burnt and not drawn again");
        Check(player.DeckZone.IsEmpty, $"the deck is empty: {player.DeckZone.Count} left");
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0,
            $"no draw hit fatigue, the second draw found a card and burnt it: hero at {player.Hero.Health}, was {health}; fatigue {player.Hero.Fatigue}");
        // 燃料是销毁的、120 是烧掉的，都进墓地；打出的 WW_092 自己照旧排在最后。
        Check(GraveyardIds(player).SequenceEqual(new[] { "WW_441", "CS2_120", "WW_092" }),
            $"the graveyard holds the destroyed Furnace Fuel, the burnt CS2_120, then the cast Fracking itself: [{string.Join(",", GraveyardIds(player))}]");
    }

    // 两张炉底燃料。选中的夹在中间（选项顺序 [燃料, 选中的, 燃料]）：每张燃料抽的两张落在它自己在选项里的位置上，
    // 手牌从左到右是 [前一张燃料抽的 2 张, 选中的那张, 后一张燃料抽的 2 张]，牌库少 7 张（三张选项加四张抽牌）。
    // 手牌满时（手里 9 张，牌库只剩 [燃料, 燃料, 选中的 168]，选项顺序 [燃料, 燃料, 选中的]）：前一张燃料抽到 168
    // （手牌满 10），抽到第二张燃料时手牌满、被烧掉。烧掉也算“被销毁”，它当场抽 2，牌库已空、吃两次疲劳（掉 3 点血）；
    // 轮到它时它已经在墓地，不再动它，不会再抽一次，所以疲劳计数正好是 2。
    // 牌库只剩 [燃料, 燃料, 选中的 120]（选项顺序同上）：前一张燃料抽到 120 和第二张燃料，第二张燃料进了手牌，
    // 轮到它时不在牌库，既不销毁也不触发；手里是 [120, 第二张燃料]，没有疲劳，墓地里的选项只有第一张燃料。
    private static void FrackingTwoFuels()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        PutAtBottom(player, "WW_441", "CS2_120", "WW_441");
        var bottom = BottomThree(player);
        Check(bottom.Select(p => p.Card.Id).SequenceEqual(new[] { "WW_441", "CS2_120", "WW_441" }),
            "from the bottom up the deck ends with Furnace Fuel, CS2_120, Furnace Fuel: " + string.Join(",", bottom.Select(p => p.Card.Id)));
        int deck = player.DeckZone.Count;
        int health = player.Hero.Health;
        LeagueCardsProof.Play(game, "WW_092");
        var drawn = Enumerable.Range(1, 4).Select(i => player.DeckZone[deck - i]).ToArray();   // 牌库顶的四张，先抽到的在前
        Answer(player, bottom[1]);
        Check(player.HandZone.Select(c => c.Id).SequenceEqual(new[] { drawn[0].Id, drawn[1].Id, bottom[1].Id, drawn[2].Id, drawn[3].Id }),
            $"the hand holds two cards drawn by the first Furnace Fuel, the chosen card, then two drawn by the second: [{string.Join(",", HandIds(player))}]");
        Check(player.DeckZone.Count == deck - 7, $"the deck lost the offered three and the four cards the two Furnace Fuels drew: {player.DeckZone.Count} left, was {deck}");
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0,
            $"no draw hit fatigue: hero at {player.Hero.Health}, was {health}; fatigue {player.Hero.Fatigue}");
        Check(GraveyardIds(player).SequenceEqual(new[] { "WW_441", "WW_441", "WW_092" }),
            $"the graveyard holds the two destroyed Furnace Fuels, then the cast Fracking itself: [{string.Join(",", GraveyardIds(player))}]");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Enumerable.Repeat("CS2_168", 9).Append("WW_092").ToArray());
        DeckOfOnly(player, "CS2_168", "WW_441", "WW_441");
        bottom = BottomThree(player);
        health = player.Hero.Health;
        LeagueCardsProof.Play(game, "WW_092");
        Answer(player, bottom[2]);
        Check(player.HandZone.Count == 10 && player.HandZone.All(c => c.Card.Id == "CS2_168"),
            $"the hand is full: the nine cards it had and the chosen CS2_168, drawn first: [{string.Join(",", HandIds(player))}]");
        Check(player.DeckZone.IsEmpty, $"the deck is empty: {player.DeckZone.Count} left");
        Check(player.Hero.Health == health - 3 && player.Hero.Fatigue == 2,
            $"the burnt Furnace Fuel drew twice from the empty deck, and only once: hero at {player.Hero.Health}, was {health}; fatigue {player.Hero.Fatigue}");
        Check(bottom[0].Zone.Type == Zone.GRAVEYARD && bottom[1].Zone.Type == Zone.GRAVEYARD && bottom[2].Zone.Type == Zone.HAND,
            "one Furnace Fuel is destroyed, the other is burnt, the chosen CS2_168 is in hand: zones " + string.Join(",", bottom.Select(p => p.Zone.Type)));
        Check(GraveyardIds(player).SequenceEqual(new[] { "WW_441", "WW_441", "WW_092" }),
            $"the graveyard holds the destroyed and the burnt Furnace Fuel, then the cast Fracking itself: [{string.Join(",", GraveyardIds(player))}]");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        DeckOfOnly(player, "CS2_120", "WW_441", "WW_441");
        bottom = BottomThree(player);
        health = player.Hero.Health;
        LeagueCardsProof.Play(game, "WW_092");
        Answer(player, bottom[2]);
        Check(player.HandZone.Select(c => c.Id).SequenceEqual(new[] { bottom[2].Id, bottom[1].Id }),
            $"the hand holds the chosen CS2_120, then the second Furnace Fuel, both drawn by the first: [{string.Join(",", HandIds(player))}]");
        Check(player.DeckZone.IsEmpty, $"the deck is empty: {player.DeckZone.Count} left");
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0,
            $"only the destroyed Furnace Fuel drew, and it drew the two other offered cards: hero at {player.Hero.Health}, was {health}; fatigue {player.Hero.Fatigue}");
        Check(bottom[0].Zone.Type == Zone.GRAVEYARD && bottom[1].Zone.Type == Zone.HAND && bottom[2].Zone.Type == Zone.HAND,
            "one Furnace Fuel is destroyed, the other and the chosen CS2_120 are in hand: zones " + string.Join(",", bottom.Select(p => p.Zone.Type)));
        Check(GraveyardIds(player).SequenceEqual(new[] { "WW_441", "WW_092" }),
            $"the graveyard holds the one destroyed Furnace Fuel, then the cast Fracking itself: [{string.Join(",", GraveyardIds(player))}]");
    }

    // 英雄只剩 1 点血，牌库和 FrackingFuelLast 一样只剩 [168, 选中的 120, 炉底燃料]：168 销毁、120 抽上手之后燃料销毁，
    // 第一次抽牌的疲劳（1 点）就把英雄打死了。燃料的“抽 2”和这一轮结算照常走完，不抛异常，对局正常结束
    // （一号玩家输、二号玩家赢，挂着的选择清掉）；三张牌的去向和英雄没死时一样。英雄最后多少血不钉：
    // 死后那一次抽牌照不照常结算，日志里没有依据。
    private static void FrackingFuelLethal()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WW_092");
        DeckOfOnly(player, "WW_441", "CS2_120", "CS2_168");
        var bottom = BottomThree(player);
        player.Hero.Damage += player.Hero.Health - 1;
        Check(player.Hero.Health == 1, $"the hero starts at 1 health: {player.Hero.Health}");
        LeagueCardsProof.Play(game, "WW_092");
        Answer(player, bottom[1]);
        Check(player.Hero.Health <= 0, $"the first fatigue kills the hero: hero at {player.Hero.Health}; fatigue {player.Hero.Fatigue}");
        Check(game.State == State.COMPLETE, $"the game is over: {game.State}");
        Check(player.PlayState == PlayState.LOST && game.Player2.PlayState == PlayState.WON,
            $"player 1 lost and player 2 won: {player.PlayState}/{game.Player2.PlayState}");
        Check(player.Choice == null, "no choice is left pending");
        Check(player.HandZone.Select(c => c.Id).SequenceEqual(new[] { bottom[1].Id }),
            $"the hand holds the chosen CS2_120, drawn before the hero died: [{string.Join(",", HandIds(player))}]");
        Check(player.DeckZone.IsEmpty, $"the deck is empty: {player.DeckZone.Count} left");
        Check(bottom[0].Zone.Type == Zone.GRAVEYARD && bottom[1].Zone.Type == Zone.HAND && bottom[2].Zone.Type == Zone.GRAVEYARD,
            "CS2_168 and Furnace Fuel are destroyed and the chosen CS2_120 is in hand: zones " + string.Join(",", bottom.Select(p => p.Zone.Type)));
        Check(GraveyardIds(player).SequenceEqual(new[] { "CS2_168", "WW_441", "WW_092" }),
            $"the graveyard holds the two destroyed cards, then the cast Fracking itself: [{string.Join(",", GraveyardIds(player))}]");
    }

    // 维希度斯的窟穴：手里 4 张（有一张炉底燃料），打出后手里 3 张；激活给 3 个来自手牌的选项；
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

    // 不够三张：牌库只剩 1 张时液力压裂给 1 个选项；手里只剩 2 张时地标给 2 个。其余效果照做。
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

    // 快照：液力压裂的选择挂着时存一份、读回来，同一个控制者还有同一个选择，读回后作答照样把选中的抽上来。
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
