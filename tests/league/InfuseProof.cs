using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 注能（Actions/HandProgressRules 的 FriendlyDeaths）的规则，一条一个场景；规则出处写在 HandProgressRules.AfterMinionDeaths 的说明里，
// 最后一段是冒烟局。两张卡自己的效果在 tests/league/Cards/。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class InfuseProof
{
    private const string Door = "REV_938";          // 暗影之门：注能（2）
    private const string DoorInfused = "REV_938t";
    private const string Axe = "REV_933";           // 灌能战斧：注能（2）
    private const string AxeInfused = "REV_933t";
    private const string Wisp = "CS2_231";

    // 冒烟局的牌表：两张注能卡、会送掉随从的经典牌、便宜的法术和随从，各两张。
    private static readonly string[] SmokeDeck = {
        Door, Axe, "CS2_027", "CS2_231", "CS2_168", "CS2_172", "CS2_179", "CS2_200", "CS2_120",
        "CS2_029", "CS2_023", "CS2_025", "CS2_024", "CS2_093", "CS2_087",
    };
    private const int Seeds = 16;   // 冒烟局的局数：种子 1..Seeds，先手轮流

    [GroupProof("infuse")]
    internal static void Run()
    {
        FriendlyDeathsWhileInHand();
        OnlyFriendlyDeaths();
        NotWhileInDeck();
        CountdownRestarts();
        InfusedStays();
        KeepsEnchantments();
        EachCardCounts();
        Smoke();
    }

    // 在手里时友方随从每死去一个减一；召唤出来的随从也算；减到 0，手里这张换成「已注能」的那张（还是同一张牌）。
    private static void FriendlyDeathsWhileInHand()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Door);
        var door = InHand(player, Door);
        Check(Left(door) == 2, $"it starts at Infuse 2: {Left(door)}");
        Kill(game, LeagueCardsProof.Summon(player, Wisp));
        Check(door.Zone.Type == Zone.HAND && Left(door) == 1, $"one friendly death takes it to 1: zone {door.Zone.Type}, left {Left(door)}");
        Kill(game, LeagueCardsProof.Summon(player, Wisp));
        var infused = InHand(player, DoorInfused);
        Check(player.HandZone.Count == 1 && infused.Id == door.Id && Left(infused) == 0,
            $"the second friendly death turns the card in hand into the Infused one: hand [{string.Join(',', Hand(player))}], left {Left(infused)}");
    }

    private static void OnlyFriendlyDeaths()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Door);
        var door = InHand(player, Door);
        Kill(game, LeagueCardsProof.Summon(game.Player2, Wisp));
        Kill(game, LeagueCardsProof.Summon(game.Player2, Wisp));
        Check(Left(door) == 2 && door.Card.Id == Door, $"the opponent's minions dying do not count: left {Left(door)}");
    }

    // 在牌库里不数：抽到手里以后才开始。
    private static void NotWhileInDeck()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, Door);
        var inDeck = player.DeckZone.TopCard;
        Check(inDeck.Card.Id == Door, "the card is on top of the deck");
        Kill(game, LeagueCardsProof.Summon(player, Wisp));
        Kill(game, LeagueCardsProof.Summon(player, Wisp));
        Check(inDeck.Zone.Type == Zone.DECK && Left(inDeck) == 2, $"deaths while it is in the deck do not count: left {Left(inDeck)}");
        Generic.Draw(player);
        Kill(game, LeagueCardsProof.Summon(player, Wisp));
        Check(inDeck.Zone.Type == Zone.HAND && Left(inDeck) == 1, $"once drawn, the next friendly death takes it to 1: zone {inDeck.Zone.Type}, left {Left(inDeck)}");
    }

    // 没注满就离开手牌，回来时从头数。
    private static void CountdownRestarts()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Door);
        var door = InHand(player, Door);
        Kill(game, LeagueCardsProof.Summon(player, Wisp));
        Check(Left(door) == 1, $"one death takes it to 1: {Left(door)}");
        Generic.ShuffleIntoDeck(player, null, door);
        Generic.Draw(player, player.DeckZone.ToList().IndexOf(door));
        Check(door.Zone.Type == Zone.HAND && door.Card.Id == Door && Left(door) == 2,
            $"shuffled back into the deck and drawn again, it counts from 2 again: {door.Card.Id}, left {Left(door)}");
    }

    // 已注能的卡不会变回去：洗回牌库再抽到，还是已注能的那张。
    private static void InfusedStays()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Door);
        Infuse(game, player, Door);
        var infused = InHand(player, DoorInfused);
        Generic.ShuffleIntoDeck(player, null, infused);
        Generic.Draw(player, player.DeckZone.ToList().IndexOf(infused));
        Check(infused.Zone.Type == Zone.HAND && infused.Card.Id == DoorInfused,
            $"an Infused card drawn back from the deck stays Infused: {infused.Card.Id}");
    }

    // 注能时保留手里的附魔。
    private static void KeepsEnchantments()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Door);
        var door = InHand(player, Door);
        CostRules.AddModifier((Playable)door, EffectOperator.SUB, 1);
        Check(door.Cost == 0, $"it costs 0 with a (1) discount: {door.Cost}");
        Infuse(game, player, Door);
        var infused = InHand(player, DoorInfused);
        Check(infused.Card.Id == DoorInfused && infused.Cost == 0, $"the Infused card keeps the discount: {infused.Card.Id} costs {infused.Cost}");
    }

    // 手里几张注能卡各数各的。
    private static void EachCardCounts()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Door, Axe);
        var held = player.HandZone.ToArray();
        Kill(game, LeagueCardsProof.Summon(player, Wisp));
        Check(held.All(c => Left(c) == 1) && held[0].Card.Id == Door && held[1].Card.Id == Axe,
            $"each Infuse card in hand counts the death on its own: {string.Join(",", held.Select(Left))}");
    }

    // 冒烟：两张注能卡加经典牌，贪心策略打对镜子。局局打完，两张卡都被打出过，实战里有卡注能过。
    private static void Smoke()
    {
        var counts = new Dictionary<int, int>();
        foreach (string id in SmokeDeck)
            counts[Cards.FromId(id).AssetId] = counts.GetValueOrDefault(Cards.FromId(id).AssetId) + 2;
        var code = DeckSerializer.Serialize(new Deck {
            HeroDbfId = Cards.FromId("HERO_08").AssetId, CardDbfIds = counts, Format = FormatType.FT_WILD }, false);
        var deck = DeckList.FromCode(code, "infuse-smoke", "Infuse smoke");
        Check(deck.Cards.Count == 30, $"the smoke deck holds 30 cards: {deck.Cards.Count}");

        var played = new Dictionary<string, int>();
        var infused = new HashSet<string>();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        var clock = Stopwatch.StartNew();
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                    // 手里（或者刚打出去的）已注能的那两张。
                    for (int side = 0; side < 2; side++)
                        foreach (var card in (side == 0 ? game.Player1 : game.Player2).HandZone)
                            if (card.Card.Id == DoorInfused || card.Card.Id == AxeInfused) infused.Add(side + ":" + card.Id);
                }, check: true);
            Check(result.Finished, $"greedy mirror, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2, $"greedy mirror, seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  infuse mirror, {Seeds} greedy games: player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}"
            + $" in {clock.Elapsed.TotalSeconds:F1} s");
        int doorPlays = played.GetValueOrDefault(Door) + played.GetValueOrDefault(DoorInfused);
        int axePlays = played.GetValueOrDefault(Axe) + played.GetValueOrDefault(AxeInfused);
        Check(doorPlays > 0 && axePlays > 0, $"both Infuse cards were played: door {doorPlays}, axe {axePlays}");
        Check(infused.Count > 0, "no card was Infused in the mirror games");
        Console.WriteLine($"  Infused in play: {infused.Count} cards; plays: door {doorPlays} (Infused {played.GetValueOrDefault(DoorInfused)}), "
            + $"axe {axePlays} (Infused {played.GetValueOrDefault(AxeInfused)})");
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);

    private static Game NewGame()
    {
        var filler = Enumerable.Repeat(Cards.FromId(Wisp), 20);
        return LeagueCardsProof.NewGame(true, filler, filler);
    }

    private static IPlayable InHand(Controller player, string id) => player.HandZone.Single(c => c.Card.Id == id);
    private static string[] Hand(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();
    private static int Left(IPlayable card) => card[GameTag.TAG_SCRIPT_DATA_NUM_1];
    private static void Kill(Game game, Minion minion) { minion.Destroy(); game.DeathProcessingAndAuraUpdate(); }
    private static void Infuse(Game game, Controller player, string id)
    {
        for (int i = 0; i < 2; i++) Kill(game, LeagueCardsProof.Summon(player, Wisp));
    }
}
