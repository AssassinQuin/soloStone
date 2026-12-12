using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// 法术迸发（Actions/SpellburstRules）的规则，一条一个场景；规则出处写在 SpellburstRules 的说明里，最后一段是冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SpellburstProof
{
    private const string Mechanic = "GDB_463";      // 困窘的机械师：2 费 2/1，圣盾，法术迸发：抽一张德莱尼
    private const string Researcher = "GDB_728";    // 星际研究员：2 费 2/2，战吼和法术迸发：抽一张圣契；它自己是德莱尼
    private const string Oracle = "GDB_310";        // 虚灵神谕者：3 费 2/3，法术伤害 +1，法术迸发：抽两张法术牌
    private const string Coin = "GAME_005";
    private const string Wisp = "CS2_231";
    private static readonly string[] Librams = { "BT_025", "GDB_137" };

    // 冒烟局的牌表：三张带法术迸发的卡、经典法术、便宜的中立随从，各两张。
    private static readonly string[] SmokeDeck = {
        Researcher, Oracle, Mechanic,
        "CS2_027", "CS2_023", "CS2_029", "CS2_025", "CS2_024", "CS2_093", "CS2_087",
        "CS2_168", "CS2_179", "CS2_120", "CS2_172", "CS2_231",
    };
    private const int Seeds = 16;   // 冒烟局的局数：种子 1..Seeds，先手轮流

    [GroupProof("spellburst")]
    internal static void Run()
    {
        OnlyInPlay();
        NotTheOpponents();
        NotCastByAnEffect();
        AfterTheSpell();
        MustSurvive();
        SecretException();
        Silenced();
        Countered();
        FreshAgain();
        Smoke();
    }

    // 只在场上算：随从还在手里时打的法术不触发；打出以后下一个法术触发一次；再打就不触发了。
    private static void OnlyInPlay()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Mechanic, Coin);
        LeagueCardsProof.PutOnTop(player, Researcher);                 // 牌库顶一张德莱尼
        int deck = Deck(player);
        Play(player, Coin);
        Check(Hand(player).Length == 1 && Deck(player) == deck,
            $"a spell cast while the minion is still in hand does not trigger it: hand [{string.Join(',', Hand(player))}]");

        Play(player, Mechanic);
        var mechanic = Board(player, Mechanic);
        Check(mechanic.ActivatedTrigger != null, "the Spellburst is armed when the minion enters play");
        LeagueCardsProof.SetHand(game, player, Coin);
        deck = Deck(player);
        Play(player, Coin);
        Check(Hand(player).SequenceEqual(new[] { Researcher }) && Deck(player) == deck - 1 && mechanic.ActivatedTrigger == null,
            $"the next spell cast triggers it once and uses it up: hand [{string.Join(',', Hand(player))}], deck {Deck(player)} was {deck}");

        LeagueCardsProof.SetHand(game, player, Coin);
        deck = Deck(player);
        Play(player, Coin);
        Check(Hand(player).Length == 0 && Deck(player) == deck, $"a second spell does not trigger it again: deck {Deck(player)} was {deck}");
    }

    // 对手的法术不触发；之后自己的法术照常触发。
    private static void NotTheOpponents()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        LeagueCardsProof.SetHand(game, player, Mechanic);
        Play(player, Mechanic);
        var mechanic = Board(player, Mechanic);
        LeagueCardsProof.PutOnTop(player, Researcher, Wisp);           // 最上面一张小精灵留给下一回合的抽牌，德莱尼在它下面
        int deck = Deck(player);
        EndTurn(player);
        LeagueCardsProof.SetHand(game, opponent, Coin);
        Play(opponent, Coin);
        Check(mechanic.ActivatedTrigger != null && Deck(player) == deck,
            $"the opponent's spell does not trigger it: deck {Deck(player)} was {deck}");
        EndTurn(opponent);                                             // 我抽到小精灵

        LeagueCardsProof.SetHand(game, player, Coin);
        deck = Deck(player);
        Play(player, Coin);
        Check(Hand(player).SequenceEqual(new[] { Researcher }) && Deck(player) == deck - 1 && mechanic.ActivatedTrigger == null,
            $"my own next spell triggers it: hand [{string.Join(',', Hand(player))}]");
    }

    // 效果施放的法术不算：同一张幸运币，由效果施放不触发，从手里打出才触发。
    private static void NotCastByAnEffect()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Mechanic);
        Play(player, Mechanic);
        var mechanic = Board(player, Mechanic);
        LeagueCardsProof.PutOnTop(player, Researcher);
        int deck = Deck(player);
        var coin = (Spell)Entity.FromCard(player, Cards.FromId(Coin));
        Generic.CastSpell.Invoke(player, game, coin, null, 0);
        Check(mechanic.ActivatedTrigger != null && Deck(player) == deck,
            $"a spell cast by an effect does not trigger it: deck {Deck(player)} was {deck}");

        LeagueCardsProof.SetHand(game, player, Coin);
        Play(player, Coin);
        Check(Hand(player).SequenceEqual(new[] { Researcher }) && Deck(player) == deck - 1,
            $"the same spell played from hand triggers it: hand [{string.Join(',', Hand(player))}]");
    }

    // 法术结算完才触发，亡语排在它前面：火球打死自己的战利品贮藏者，亡语抽到牌库顶那张，法术迸发抽的圣契排在它后面。
    private static void AfterTheSpell()
    {
        var game = NewGame();
        var player = game.Player1;
        LibramsUnderAWisp(player);
        LeagueCardsProof.SetHand(game, player, Researcher, "CS2_029");
        LeagueCardsProof.Play(game, Researcher);                       // 战吼：抽一张圣契
        string[] hand = Hand(player);
        Check(hand.Length == 2 && Librams.Contains(hand[1]), $"the battlecry draws a Libram: hand [{string.Join(',', hand)}]");
        var researcher = Board(player, Researcher);
        var hoarder = LeagueCardsProof.Summon(player, "EX1_096");     // 战利品贮藏者：亡语抽一张牌
        int deck = Deck(player);
        LeagueCardsProof.Play(game, "CS2_029", hoarder.Id);           // 火球打自己的战利品贮藏者
        hand = Hand(player);
        Check(hoarder.Zone.Type == Zone.GRAVEYARD && hand.Length == 3 && hand[1] == Wisp && Librams.Contains(hand[2]),
            $"the deathrattle draws first (the top card), the Spellburst after the spell (a Libram from under it): hand [{string.Join(',', hand)}]");
        Check(Deck(player) == deck - 2 && researcher.ActivatedTrigger == null, $"two cards left the deck: {Deck(player)} was {deck}");
    }

    // 随从没活到法术结算完就不触发：被这个法术打死（地狱烈焰），或者被法术引出的亡语打死（火球打自己的憎恶）。
    private static void MustSurvive()
    {
        var game = NewGame();
        var player = game.Player1;
        LibramsUnderAWisp(player);
        LeagueCardsProof.SetHand(game, player, Researcher);
        LeagueCardsProof.Play(game, Researcher);
        var researcher = Board(player, Researcher);
        LeagueCardsProof.SetHand(game, player, "CS2_062");            // 地狱烈焰：对所有角色造成 3 点
        int deck = Deck(player);
        LeagueCardsProof.Play(game, "CS2_062");
        Check(researcher.Zone.Type == Zone.GRAVEYARD && Deck(player) == deck && Hand(player).Length == 0,
            $"killed by the spell itself, its Spellburst does not go off: hand [{string.Join(',', Hand(player))}], deck {Deck(player)} was {deck}");

        game = NewGame();
        player = game.Player1;
        LibramsUnderAWisp(player);
        LeagueCardsProof.SetHand(game, player, Researcher);
        LeagueCardsProof.Play(game, Researcher);
        researcher = Board(player, Researcher);
        var abomination = LeagueCardsProof.Summon(player, "EX1_097"); // 憎恶：亡语对所有角色造成 2 点
        LeagueCardsProof.SetHand(game, player, "CS2_029");
        deck = Deck(player);
        LeagueCardsProof.Play(game, "CS2_029", abomination.Id);
        Check(abomination.Zone.Type == Zone.GRAVEYARD && researcher.Zone.Type == Zone.GRAVEYARD
            && Deck(player) == deck && Hand(player).Length == 0,
            $"killed by a deathrattle of the spell, its Spellburst does not go off: hand [{string.Join(',', Hand(player))}], deck {Deck(player)} was {deck}");
    }

    // 例外：被「对手施放法术后」的奥秘打死，法术迸发照常触发（奥秘先结算）。
    // 引擎里还没有带这个行为的卡（压力板 ULD_152 没写行为），所以照压力板的写法（AFTER_CAST，来源是对手，
    // 消灭一个随机敌方随从，Sets/CORE/HunterRogue/PressurePlate.cs）用引擎的触发器在对手那边挂一个。
    private static void SecretException()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var plateOwner = Entity.FromCard(opponent, Cards.FromId("KAR_004"));
        var plate = new Trigger(TriggerType.AFTER_CAST) {
            TriggerSource = TriggerSource.ENEMY,
            SingleTask = ComplexTask.DestroyRandomTargets(1, EntityType.OP_MINIONS)
        }.Activate(plateOwner);
        LibramsUnderAWisp(player);
        LeagueCardsProof.SetHand(game, player, Researcher, Coin);
        LeagueCardsProof.Play(game, Researcher);
        var researcher = Board(player, Researcher);
        int deck = Deck(player);
        Play(player, Coin);
        string[] hand = Hand(player);
        Check(researcher.Zone.Type == Zone.GRAVEYARD && hand.Length == 2 && Librams.Contains(hand[1]) && Deck(player) == deck - 1,
            $"destroyed by an after-cast Secret, its Spellburst still goes off: minion in {researcher.Zone.Type}, hand [{string.Join(',', hand)}], deck {Deck(player)} was {deck}");
        plate?.Remove();
    }

    // 被沉默就没了（负责人 2026-12-12 定：用沉默法术沉默它，沉默不触发它的法术迸发）：
    // 沉默那一张法术自己不触发，之后的法术也不触发。
    private static void Silenced()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Mechanic, "EX1_332");
        Play(player, Mechanic);
        var mechanic = Board(player, Mechanic);
        LeagueCardsProof.PutOnTop(player, Researcher);
        int deck = Deck(player);
        Play(player, "EX1_332", mechanic.Id);                           // 沉默：一张法术
        Check(mechanic.ActivatedTrigger == null && Deck(player) == deck,
            $"the Silence spell removes the Spellburst and does not trigger it: deck {Deck(player)} was {deck}");
        LeagueCardsProof.SetHand(game, player, Coin);
        Play(player, Coin);
        Check(Hand(player).Length == 0 && Deck(player) == deck,
            $"a silenced minion's Spellburst never goes off: hand [{string.Join(',', Hand(player))}], deck {Deck(player)} was {deck}");
    }

    // 被法术反制反制的法术没有施放完：不触发，也不消耗；下一个法术照常触发。
    private static void Countered()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        LeagueCardsProof.SetHand(game, player, Mechanic);
        Play(player, Mechanic);
        var mechanic = Board(player, Mechanic);
        LeagueCardsProof.PutOnTop(player, Researcher, Wisp);           // 最上面一张小精灵留给下一回合的抽牌
        EndTurn(player);
        LeagueCardsProof.SetHand(game, opponent, "EX1_287");
        Play(opponent, "EX1_287");                                     // 法术反制
        EndTurn(opponent);
        int deck;
        LeagueCardsProof.SetHand(game, player, Coin);
        deck = Deck(player);
        Play(player, Coin);
        Check(mechanic.ActivatedTrigger != null && Deck(player) == deck,
            $"a Counterspelled spell neither triggers the Spellburst nor uses it up: deck {Deck(player)} was {deck}");
        LeagueCardsProof.SetHand(game, player, Coin);
        deck = Deck(player);
        Play(player, Coin);
        Check(Hand(player).SequenceEqual(new[] { Researcher }) && Deck(player) == deck - 1 && mechanic.ActivatedTrigger == null,
            $"the next spell that is really cast triggers it: hand [{string.Join(',', Hand(player))}]");
    }

    // 再进一次场重新算：回手再打出、直接召唤进战场（复活出来的也是新的一张）都重新带着法术迸发。
    private static void FreshAgain()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, Researcher, Researcher);
        LeagueCardsProof.SetHand(game, player, Mechanic, Coin);
        Play(player, Mechanic);
        var mechanic = Board(player, Mechanic);
        LeagueCardsProof.SetHand(game, player, Coin);
        Play(player, Coin);
        Check(Hand(player).SequenceEqual(new[] { Researcher }) && mechanic.ActivatedTrigger == null, "used once");

        LeagueCardsProof.SetHand(game, player, "EX1_049");             // 年轻的酒仙：战吼把一个友方随从回手
        Play(player, "EX1_049", mechanic.Id);
        Check(mechanic.Zone.Type == Zone.HAND, $"returned to hand: {mechanic.Zone.Type}");
        Play(player, Mechanic);
        Check(mechanic.Zone.Type == Zone.PLAY && mechanic.ActivatedTrigger != null, "played again, its Spellburst is back");
        LeagueCardsProof.SetHand(game, player, Coin);
        Play(player, Coin);
        Check(Hand(player).SequenceEqual(new[] { Researcher }), $"it triggers again after a replay: hand [{string.Join(',', Hand(player))}]");

        LeagueCardsProof.PutOnTop(player, Researcher);
        var summoned = LeagueCardsProof.Summon(player, Mechanic);
        Check(summoned.ActivatedTrigger != null, "one summoned straight to the board has its Spellburst armed");
        LeagueCardsProof.SetHand(game, player, Coin);
        Play(player, Coin);
        Check(Hand(player).SequenceEqual(new[] { Researcher }) && summoned.ActivatedTrigger == null,
            $"a summoned one triggers too: hand [{string.Join(',', Hand(player))}]");
    }

    // 冒烟：三张带法术迸发的卡加经典法术和随从，贪心策略打对镜子。局局打完，三张牌都被打出过，法术迸发在实战里触发过。
    private static void Smoke()
    {
        var counts = new Dictionary<int, int>();
        foreach (string id in SmokeDeck)
            counts[Cards.FromId(id).AssetId] = counts.GetValueOrDefault(Cards.FromId(id).AssetId) + 2;
        var code = DeckSerializer.Serialize(new Deck {
            HeroDbfId = Cards.FromId("HERO_08").AssetId, CardDbfIds = counts, Format = FormatType.FT_WILD }, false);
        var deck = DeckList.FromCode(code, "spellburst-smoke", "Spellburst smoke");
        Check(deck.Cards.Count == 30, $"the smoke deck holds 30 cards: {deck.Cards.Count}");

        var played = new Dictionary<string, int>();
        var fired = new HashSet<string>();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        var clock = Stopwatch.StartNew();
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                    // 场上带着法术迸发的标签、触发却已经不在的随从：法术迸发触发过（或者被沉默）。
                    for (int side = 0; side < 2; side++)
                        foreach (var minion in (side == 0 ? game.Player1 : game.Player2).BoardZone)
                            if (minion.Card[SpellburstRules.Tag] != 0 && minion.ActivatedTrigger == null) fired.Add(side + ":" + minion.Id);
                }, check: true);
            Check(result.Finished, $"greedy mirror, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2, $"greedy mirror, seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  spellburst mirror, {Seeds} greedy games: player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}"
            + $" in {clock.Elapsed.TotalSeconds:F1} s");
        string[] never = new[] { Researcher, Oracle, Mechanic }.Where(id => !played.ContainsKey(id)).ToArray();
        Check(never.Length == 0, $"never played in {Seeds} mirror games: {string.Join(", ", never)}");
        Check(fired.Count > 0, "Spellburst never went off in the mirror games");
        Console.WriteLine($"  Spellburst went off (or was silenced) on {fired.Count} minions; plays: "
            + string.Join(", ", played.OrderBy(pair => pair.Key).Select(pair => pair.Key + " " + pair.Value)));
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);

    private static Game NewGame()
    {
        var filler = Enumerable.Repeat(Cards.FromId(Wisp), 20);
        return LeagueCardsProof.NewGame(true, filler, filler);
    }

    // 牌库里放两张圣契，上面压一张小精灵：按条件抽牌要越过小精灵去抽。
    private static void LibramsUnderAWisp(Controller player) => LeagueCardsProof.PutOnTop(player, Librams[0], Librams[1], Wisp);

    private static void Play(Controller player, string id, int target = -1)
    {
        var game = player.Game;
        var source = player.HandZone.First(c => c.Card.Id == id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    private static void EndTurn(Controller player) => Check(player.Game.Process(EndTurnTask.Any(player)), "end turn is accepted");

    private static Minion Board(Controller owner, string id) => owner.BoardZone.Single(m => m.Card.Id == id);
    private static string[] Hand(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();
    private static int Deck(Controller player) => player.DeckZone.Count;
}
