using System.Text.Json;
using System.Text.Json.Nodes;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>一条题在引擎里的决定点：决策前的局面（反例已改）、行动方、合法清单和它们的键。Unreachable 非空表示这题做不了（原因在里面），不出结果行。</summary>
public sealed class BankPosition
{
    internal BankRecord Item;
    internal Game Game;
    internal int Actor;
    internal bool Mulligan;
    internal IReadOnlyList<PlayerTask> Legal;
    internal string[] Keys;
    /// <summary>重演到这一步时记录里实际做的动作的键；synthetic 局面没有。</summary>
    internal string RecordedKey;
    internal string Unreachable;
    internal List<string> Notes = new();
    /// <summary>Notes 的一行写法。</summary>
    public string Note => string.Join("; ", Notes);
}

/// <summary>
/// 题库的 position 落到引擎的决定点：replay-record / engine-record 按 K5-BANK 第 2 节的局面地址用 ReplayPlayer 重演
/// （和 Advise 同一条路，一遍重演服务同一记录上的全部题），synthetic 走 <see cref="BankBuilders"/>；反例在决定前照
/// changes 改一步并核对可见状态只差声明的那一项。
/// </summary>
public static class BankPositions
{
    /// <summary>重演一份记录，把地址指向它的题逐个交出去：走到了的带局面，走不到的带原因。report 是这份记录的重演报告。</summary>
    public static void ResolveRecorded(ReplayRecord record, List<BankRecord> items, Action<BankPosition> give, out ReplayReport report)
    {
        var wanted = new HashSet<(int Seat, int Step)>(items.Select(item => (item.Seat, item.Step)));
        var collected = new Dictionary<(int Seat, int Step), (ReplayDecision Point, string Key)>();
        void OnDecision(ReplayDecision point)
        {
            int step = point.Mulligan ? -1 : point.StepIndex;
            var key = (point.Actor, step);
            if (!wanted.Contains(key)) return;
            // 换牌只认第一次；普通步后到的替换先到的：一步被撤销重做后，重试采纳的那一遍才是记录真走的路（ReplaySamples 同一条）。
            if (point.Mulligan && collected.ContainsKey(key)) return;
            collected[key] = (point, RecordedKey(point));
        }
        report = ReplayPlayer.Replay(record, verbose: false, continueOnMismatch: true, onDecision: OnDecision);
        foreach (var item in items)
        {
            var position = new BankPosition { Item = item, Actor = item.Seat, Mulligan = item.Step == -1 };
            if (!collected.TryGetValue((item.Seat, item.Step), out var got))
            {
                position.Unreachable = Why(record, report, item);
                give(position);
                continue;
            }
            Cleanliness(position, report);
            Finish(position, got.Point.Game);
            position.RecordedKey = got.Key;
            give(position);
        }
    }

    /// <summary>
    /// 记录在这一步实际做的动作的键。决定是动作做完才发布的，<see cref="ReplayDecision.Chosen"/> 和 <see cref="ReplayDecision.Legal"/>
    /// 持有的是做完之后的实体（出牌的来源已经换到战场），而键的槽位读的是实体自己的区和位置；所以在动作前的快照
    /// <see cref="ReplayDecision.Game"/> 上重列合法清单，按 Chosen 在 Legal 里的下标取同一个任务算键。换牌列行动方自己的留牌选项。
    /// </summary>
    private static string RecordedKey(ReplayDecision point)
    {
        int index = -1;
        for (int i = 0; i < point.Legal.Count; i++)
            if (ReferenceEquals(point.Legal[i], point.Chosen)) { index = i; break; }
        if (index < 0) return null;
        var before = point.Mulligan ? BankLegal.Mulligan(BankState.Player(point.Game, point.Actor)) : Runner.Legal(point.Game);
        return index < before.Count ? Runner.Key(before[index], point.Game) : null;
    }

    /// <summary>synthetic 局面：构造器直接开局摆放；构造器抛了也记成做不了，不让一题拖垮整库。</summary>
    public static BankPosition ResolveSynthetic(BankRecord item)
    {
        var position = new BankPosition { Item = item, Actor = item.Seat };
        try
        {
            string error = BankBuilders.Build(item.Builder, item.Params, item.Seed, out Game game, out bool mulligan);
            if (error != null) { position.Unreachable = $"builder {item.Builder}: {error}"; return position; }
            position.Mulligan = mulligan;
            Finish(position, game);
        }
        catch (Exception caught)
        {
            position.Unreachable = $"builder {item.Builder} threw {caught.GetType().Name}: {caught.Message}";
        }
        return position;
    }

    /// <summary>在 pos 上再开一份副本（副本不带牌表画像，一并复制）。</summary>
    public static Game Copy(Game game)
    {
        Game copy = game.CloneExact();
        Archetypes.CopyOriginalDeck(game.Player1, copy.Player1);
        Archetypes.CopyOriginalDeck(game.Player2, copy.Player2);
        return copy;
    }

    // 决定前局面：重演给的决定快照再复制一份留住；反例在这里改，改完核对平铺只差声明的那一项；然后列合法清单。
    private static void Finish(BankPosition position, Game reached)
    {
        var item = position.Item;
        Game game = Copy(reached);
        if (item.IsNegative)
        {
            var before = BankState.Snapshot(game);
            foreach (var change in item.Changes)
            {
                string error = BankChanges.Apply(game, change);
                if (error != null) { position.Unreachable = $"counterfactual {change}: {error}"; return; }
            }
            game.AuraUpdate();
            var after = BankState.Snapshot(game);
            var diff = BankState.Diff(before, after);
            var declared = new SortedSet<string>(item.Changes.Select(BankChanges.SnapshotKey), StringComparer.Ordinal);
            if (!diff.SequenceEqual(declared))
            {
                position.Unreachable = $"the counterfactual ({string.Join("; ", item.Changes)}) changes [{string.Join(", ", diff)}] in the visible state,"
                    + $" not [{string.Join(", ", declared)}]";
                return;
            }
        }
        position.Game = game;
        position.Legal = BankLegal.Of(game, item.Seat);
        if (position.Legal.Count == 0) { position.Unreachable = "no legal decision at the position"; return; }
        if (!position.Mulligan && position.Legal[0].Controller.PlayerId != item.Seat)
        {
            position.Unreachable = $"p{item.Seat} is not to act at the position (p{position.Legal[0].Controller.PlayerId} is)";
            return;
        }
        position.Keys = position.Legal.Select(task => Runner.Key(task, game)).ToArray();
        if (item.Legal != null && !item.Legal.Select(node => (string)node).SequenceEqual(position.Keys))
            position.Notes.Add("the engine's legal list differs from the bank's (refill with --fill-legal)");
    }

    // 这一题为什么没走到：先看题库的地址对不对，再看重演报告在哪一步停的。
    private static string Why(ReplayRecord record, ReplayReport report, BankRecord item)
    {
        if (item.Step == -1)
            return record.MulliganOf(item.Seat)?.Keep == null ? $"the record has no mulligan of p{item.Seat}" : $"the replay did not reach p{item.Seat}'s mulligan ({report})";
        if (record.Steps == null || item.Step >= record.Steps.Count) return $"the record has {record.Steps?.Count ?? 0} steps; step {item.Step} is beyond it";
        var step = record.Steps[item.Step];
        if (step.Actor != item.Seat) return $"the record's step {item.Step} is p{step.Actor}'s, not p{item.Seat}'s";
        if (report.OpeningFailure != null) return $"the replay failed before the first step: {report.OpeningFailure}";
        int number = item.Step + 1;
        if (report.DeferredSteps.Contains(number)) return $"step {number}'s decision is bound to the step before it (a merged target); address the step before";
        if (report.SkippedSteps.Contains(number))
            return "the replay could not take this step: " + (report.Mismatches.FirstOrDefault(line => line.StartsWith($"step {number} ", StringComparison.Ordinal)) ?? "skipped");
        if (report.ResyncedSteps.Contains(number)) return $"the replay corrected the visible state at step {number} and still could not take the decision";
        return $"the replay never reached this decision ({report})";
    }

    // 走到了，但这一步之前重演干净不干净：重演对齐的检查结果只对同一个引擎构建成立，这里只报不拦。
    private static void Cleanliness(BankPosition position, ReplayReport report)
    {
        int number = position.Item.Step + 1;
        if (report.ResyncedSteps.Contains(number)) position.Notes.Add("reached after a resync: the engine's visible state was corrected to the record's at this step");
        if (report.RetriedSteps.Contains(number)) position.Notes.Add("this step was replayed on a retry (a random outcome was redrawn to match the record)");
        if (!report.FullyMatched)
            position.Notes.Add($"the record does not replay fully (first difference at step {report.FirstMismatchStep + 1}, {report.Mismatches.Count} place(s))");
        if (report.MissingCards.Count != 0 || report.BlankCards.Count != 0)
            position.Notes.Add("cards the engine lacks or plays blank in this game: " + string.Join(",", report.MissingCards.Concat(report.BlankCards)));
    }
}

/// <summary>
/// 规则复现局面（题库 position.kind = synthetic）：按 params 开一局、摆手牌、法力、英雄、战场，停在一号位（first 指定）的行动阶段，
/// 或停在换牌。构造器名进 position.builder，参数进 position.params：
/// <c>power</c>（按座位指定英雄技能 ID，省略则沿用职业技能）、
/// <c>first</c>（1|2）、<c>classes</c>（{"1": "MAGE", "2": "HUNTER"}）、<c>deck</c>（两座的牌表，从牌库顶往下；不到 30 张用填充卡补）、
/// <c>hand</c>（行动阶段的局面：发到的牌先还回牌库，手牌摆成这个；不写的座位手牌为空）、<c>mana</c>/<c>used</c>、<c>hero</c>（生命）、
/// <c>armor</c>、<c>board</c>（每座一列 {card, attack, health, taunt, ready}，按位置从左到右）、<c>mulligan</c>（true 停在换牌，
/// <c>opening</c> 核对两座的开局手牌，硬币不算）。
/// </summary>
public static class BankBuilders
{
    private delegate string Builder(JsonObject p, int seed, out Game game, out bool mulligan);

    private static readonly Dictionary<string, Builder> Registry = new(StringComparer.Ordinal) { ["state"] = State };

    /// <summary>按名字造局面；造不了返回原因。</summary>
    public static string Build(string name, JsonObject p, int seed, out Game game, out bool mulligan)
    {
        game = null;
        mulligan = false;
        if (name == null || !Registry.TryGetValue(name, out var build))
            return $"unknown builder '{name}' (known: {string.Join(", ", Registry.Keys)})";
        return build(p ?? new JsonObject(), seed, out game, out mulligan);
    }

    private static string State(JsonObject p, int seed, out Game game, out bool mulligan)
    {
        game = null;
        mulligan = Bool(p, "mulligan", false);
        int first = Int(p, "first", 1);
        if (first is not (1 or 2)) return "first must be 1 or 2";
        Card filler = DeckScripting.FillerCard();
        string error = null;
        List<Card> deck1 = Deck(p, "1", filler, ref error), deck2 = Deck(p, "2", filler, ref error);
        if (error != null) return error;
        var config = new GameConfig
        {
            RandomSeed = seed, StartPlayer = first, Shuffle = false, SkipMulligan = !mulligan, History = false, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1Deck = deck1, Player2Deck = deck2,
        };
        if (p["classes"] is JsonObject classes)
            foreach (int seat in new[] { 1, 2 })
            {
                if (classes[seat.ToString()] is not JsonValue v || v.GetValueKind() != JsonValueKind.String) continue;
                if (!Enum.TryParse((string)v, ignoreCase: true, out CardClass cls) || cls == CardClass.INVALID)
                    return $"classes.{seat}: '{(string)v}' is not a hero class";
                Card hero = Cards.HeroCard(cls);
                if (hero == null) return $"classes.{seat}: the engine has no {cls} hero";
                if (seat == 1) { config.Player1HeroCard = hero; config.Player1HeroClass = cls; }
                else { config.Player2HeroCard = hero; config.Player2HeroClass = cls; }
            }
        game = new Game(config);
        game.StartGame();
        if (mulligan) return CheckOpening(p, game);

        foreach (int seat in new[] { 1, 2 })
        {
            Controller player = BankState.Player(game, seat);
            if (p["power"] is JsonObject powers && powers.TryGetPropertyValue(seat.ToString(), out var power))
            {
                if (power is not JsonValue id || !id.TryGetValue<string>(out var key)
                    || Cards.FromId(key) is not { Type: CardType.HERO_POWER } skill)
                    return $"power.{seat}: expected a hero power card id";
                new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(skill).Process(game, player, player.Hero, null);
            }
            // 发到的开局牌还回牌库（SetHand 的写法），手牌摆成 params 说的样子。
            foreach (var card in player.HandZone.ToArray())
                player.DeckZone.Add(player.HandZone.Remove(card), 0);
            if (p["hand"] is JsonObject hands && hands[seat.ToString()] is JsonArray want)
                foreach (var node in want)
                {
                    if (node is not JsonValue v || v.GetValueKind() != JsonValueKind.String) return $"hand.{seat}: card ids only";
                    Card card = Cards.FromId((string)v);
                    if (card == null) return $"hand.{seat}: the engine does not have card {(string)v}";
                    Generic.AddHandPhase(player, Entity.FromCard(player, card));
                }
            int mana = SeatInt(p, "mana", seat, 1), used = SeatInt(p, "used", seat, 0);
            if (mana < 0 || used < 0) return "mana and used must be non-negative";
            player.BaseMana = mana; player.UsedMana = used; player.TemporaryMana = 0; player.OverloadLocked = 0;
            if (p["hero"] is JsonObject heroes && heroes[seat.ToString()] is JsonValue hv && hv.GetValueKind() == JsonValueKind.Number)
            {
                int health = hv.GetValue<int>();
                if (health < 1) return $"hero.{seat}: health must be positive";
                player.Hero.Health = health;
            }
            if (p["armor"] is JsonObject armors && armors[seat.ToString()] is JsonValue av && av.GetValueKind() == JsonValueKind.Number)
            {
                int armor = av.GetValue<int>();
                if (armor < 0) return $"armor.{seat}: armor must be non-negative";
                player.Hero.Armor = armor;
            }
        }
        foreach (int seat in new[] { 1, 2 })
        {
            if (p["board"] is not JsonObject boards || boards[seat.ToString()] is not JsonArray minions) continue;
            Controller owner = BankState.Player(game, seat);
            foreach (var node in minions)
            {
                if (node is not JsonObject entry || entry["card"] is not JsonValue cv || cv.GetValueKind() != JsonValueKind.String)
                    return $"board.{seat}: each entry is {{card, attack, health, taunt, ready}}";
                Card card = Cards.FromId((string)cv);
                if (card == null || card.Type != CardType.MINION) return $"board.{seat}: {(string)cv} is not a minion the engine has";
                if (!(Entity.FromCard(owner, card) is Minion minion)) return $"board.{seat}: {(string)cv} did not become a minion";
                Generic.SummonBlock(game, minion, -1, null);
                game.DeathProcessingAndAuraUpdate();
                if (entry["attack"] is JsonValue atk) minion.AttackDamage = atk.GetValue<int>();
                if (entry["health"] is JsonValue hp) minion.Health = hp.GetValue<int>();
                if (entry["taunt"] is JsonValue t && t.GetValueKind() == JsonValueKind.True) minion.HasTaunt = true;
                // 刚进场的随从此刻就能攻击：readiness 是实体上的 IsExhausted，副本照抄。
                if (entry["ready"] is JsonValue r && r.GetValueKind() == JsonValueKind.True) minion.IsExhausted = false;
            }
        }
        game.AuraUpdate();
        return null;
    }

    // 换牌局面只核对开局手牌：发牌次序和牌表次序的事交给这里报，不留给判定器猜。
    private static string CheckOpening(JsonObject p, Game game)
    {
        if (p["opening"] is not JsonObject opening) return null;
        foreach (int seat in new[] { 1, 2 })
        {
            if (opening[seat.ToString()] is not JsonArray want) continue;
            var expected = want.Where(n => n is JsonValue).Select(n => (string)n).OrderBy(id => id, StringComparer.Ordinal).ToList();
            var dealt = BankState.Player(game, seat).HandZone.Select(card => card.Card.Id).Where(id => !ReplayCapture.IsCoin(id))
                .OrderBy(id => id, StringComparer.Ordinal).ToList();
            if (!dealt.SequenceEqual(expected))
                return $"opening.{seat}: dealt [{string.Join(" ", dealt)}], params say [{string.Join(" ", expected)}]";
        }
        return null;
    }

    private static List<Card> Deck(JsonObject p, string seat, Card filler, ref string error)
    {
        var deck = new List<Card>();
        if (p["deck"] is JsonObject decks && decks[seat] is JsonArray list)
            foreach (var node in list)
            {
                if (node is not JsonValue v || v.GetValueKind() != JsonValueKind.String) { error = $"deck.{seat}: card ids only"; return deck; }
                Card card = Cards.FromId((string)v);
                if (card == null) { error = $"deck.{seat}: the engine does not have card {(string)v}"; return deck; }
                deck.Add(card);
            }
        while (deck.Count < 30) deck.Add(filler);
        return deck;
    }

    private static bool Bool(JsonObject p, string key, bool fallback) =>
        p[key] is JsonValue v && v.GetValueKind() is JsonValueKind k && (k == JsonValueKind.True || k == JsonValueKind.False) ? k == JsonValueKind.True : fallback;

    private static int Int(JsonObject p, string key, int fallback) =>
        p[key] is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? v.GetValue<int>() : fallback;

    private static int SeatInt(JsonObject p, string key, int seat, int fallback) =>
        p[key] is JsonObject o && o[seat.ToString()] is JsonValue v && v.GetValueKind() == JsonValueKind.Number
            ? v.GetValue<int>() : fallback;
}

/// <summary>判定器要的两条走法：结束某一座的回合，和在一座的回合内找一条让某件事成立的线。</summary>
internal static class BankLines
{
    /// <summary>把 actor 的这个回合结束掉：挂着的选择照第一项答掉（至多 8 次），再结束回合。做不到返回 false。</summary>
    internal static bool EndTurn(Game game, int actor)
    {
        for (int i = 0; i < 8 && game.State == State.RUNNING && game.CurrentPlayer.PlayerId == actor; i++)
        {
            var legal = Runner.Legal(game);
            var end = legal.OfType<EndTurnTask>().FirstOrDefault();
            if (end != null) return Runner.Act(game, end);
            var pick = legal.FirstOrDefault();
            if (pick == null || !Runner.Act(game, pick)) return false;
        }
        return game.State != State.RUNNING || game.CurrentPlayer.PlayerId != actor;
    }

    /// <summary>actor 本回合内按预算深搜一条让 test 成立的线（TacticalProbe 的走法，路线不是给定的而是找）；只在 actor 的回合内走，
    /// 换回合、终局、预算用尽即停。Exhausted 表示预算用完还没找完。</summary>
    internal static (bool Found, int Used, bool Exhausted) Exists(Game start, int actor, Func<Game, bool> test, int attempts, int depth)
    {
        int used = 0;
        bool exhausted = false;
        bool Explore(Game parent, int d)
        {
            if (test(parent)) return true;
            if (parent.State != State.RUNNING || d >= depth) return false;
            var moves = Runner.Legal(parent);
            for (int i = 0; i < moves.Count; i++)
            {
                if (used >= attempts) { exhausted = true; return false; }
                var move = moves[i];
                if (move is EndTurnTask || move.Controller.PlayerId != actor || move.PlayerTaskType == PlayerTaskType.CONCEDE) continue;
                string key = Runner.Key(move, parent);
                used++;
                // 任务持有父局面的实体，必须在副本重新获取并核对（TacticalProbe 同一条）。
                Game next = BankPositions.Copy(parent);
                var options = Runner.Legal(next);
                if (i >= options.Count || Runner.Key(options[i], next) != key || !Runner.Act(next, options[i])) continue;
                if (test(next)) return true;
                if (next.State != State.RUNNING || next.Turn != start.Turn) continue;
                if (Explore(next, d + 1)) return true;
            }
            return false;
        }
        return (Explore(start, 0), used, exhausted);
    }
}
