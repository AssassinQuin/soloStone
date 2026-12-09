using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using System.Reflection;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>一局记录的回放结果：比了哪些步、第一处对不上的地方（含全部差异）、合法动作清单的出入。</summary>
public sealed class ReplayReport
{
    public string Stage { get; internal set; } = "step";        // setup / mulligan / step / final
    public int StepsCompared { get; internal set; }
    public int StepsMatched { get; internal set; }
    public int FirstMismatchStep { get; internal set; } = -1;   // 0 基步骤号；Steps.Count = final/winner
    public int FirstMismatchTurn { get; internal set; }
    public List<string> Details { get; } = new();               // 第一个对不上的步骤的全部差异
    public List<string> LegalFindings { get; } = new();         // E5 的出入：是发现，不算对不上
    public List<string> Retries { get; } = new();               // 每次重试成功的行
    public bool FullyMatched => FirstMismatchStep < 0;
    public string WinnerLine { get; internal set; }

    public override string ToString() => FullyMatched
        ? $"{StepsCompared} steps compared, {StepsMatched} matched{WinnerLine}"
        : Stage is "setup" or "mulligan"
            ? $"{Stage} mismatch: {Details.FirstOrDefault()}"
            : $"first mismatch at {(Stage == "final" ? "final" : $"step {FirstMismatchStep + 1} (turn {FirstMismatchTurn})")}";
}

/// <summary>
/// 读一份回放记录，在引擎里把这一局重演一遍，每一步之前比可见状态（E4），按记录执行动作（E3）。
/// 只经 Runner.Legal / Runner.Act 行动；牌库按记录摆（DeckScripting）。重演的是引擎自己写的记录时，
/// 随机数与写记录的一局同流（两边都不洗牌、同一 RandomSeed），连换牌洗回、随机发现都分毫不差。
/// </summary>
public static class ReplayPlayer
{
    public static ReplayReport Replay(ReplayRecord record, bool verbose)
    {
        var report = new ReplayReport();
        string setupError = Setup(record, report, out Game game);
        if (setupError != null)
        {
            report.Stage = "setup";
            report.FirstMismatchStep = 0;
            report.Details.Add(setupError);
            return report;
        }
        string mulliganError = ReplayMulligan(game, record, report);
        if (mulliganError != null)
        {
            report.Stage = "mulligan";
            report.FirstMismatchStep = 0;
            report.Details.Add(mulliganError);
            return report;
        }
        ReplaySteps(game, record, report, verbose);
        return report;
    }

    // —— 开局 ——

    private static string Setup(ReplayRecord record, ReplayReport report, out Game game)
    {
        game = null;
        if (record.FirstPlayer is not (1 or 2)) return $"first_player must be 1 or 2, record says {record.FirstPlayer}";
        if (record.MulliganOf(1)?.Opening == null || record.MulliganOf(2)?.Opening == null)
            return "the record has no opening hands";
        Card filler = DeckScripting.FillerCard();
        string hero1 = HeroCard(record.PlayerOf(1)?.Hero);
        string hero2 = HeroCard(record.PlayerOf(2)?.Hero);
        if (hero1 == null || hero2 == null) return "the record names a hero the engine does not have";
        long seed = record.Source is { Session: "solostone" } ? record.Source.Game : 1;
        var config = new GameConfig {
            Player1Name = "Player 1", Player2Name = "Player 2",
            Player1HeroCard = Cards.FromId(hero1), Player1HeroClass = Cards.FromId(hero1).Class,
            Player1Deck = DeckScripting.OpeningDeck(record.MulliganOf(1).Opening, filler),
            Player2HeroCard = Cards.FromId(hero2), Player2HeroClass = Cards.FromId(hero2).Class,
            Player2Deck = DeckScripting.OpeningDeck(record.MulliganOf(2).Opening, filler),
            FormatType = FormatType.FT_WILD, WildLeague = true,
            StartPlayer = record.FirstPlayer, Shuffle = false, RandomSeed = seed,
            SkipMulligan = false, History = false, Logging = false
        };
        game = new Game(config);
        game.StartGame();
        foreach (int player in new[] { 1, 2 })
        {
            var engine = (player == 1 ? game.Player1 : game.Player2).HandZone.Select(card => card.Card.Id).ToList();
            var expected = record.MulliganOf(player).Opening;
            for (int i = 0; i < Math.Max(engine.Count, expected.Count); i++)
            {
                string have = i < engine.Count ? engine[i] : null;
                string want = i < expected.Count ? expected[i] : null;
                if (want == null) continue;   // 日志没揭晓的那张，什么牌都行
                if (have == null || !ReplayCapture.SameCard(have, want))
                {
                    game = null;
                    return $"opening hand mismatch for p{player} at position {i + 1}: engine {have ?? "-"} vs record {want}";
                }
            }
        }
        return null;
    }

    // 皮肤英雄（HERO_07a）落回基名（HERO_07）。
    private static string HeroCard(string id) => id == null ? null : Cards.FromId(ReplayCapture.BaseHeroId(id)) == null ? null : ReplayCapture.BaseHeroId(id);

    // —— 换牌 ——

    private static string ReplayMulligan(Game game, ReplayRecord record, ReplayReport report)
    {
        while (true)
        {
            var legal = Runner.Legal(game);
            var keepTask = legal.OfType<ChooseTask>()
                .FirstOrDefault(t => t.Controller.Choice?.ChoiceType == ChoiceType.MULLIGAN);
            if (keepTask == null) return null;
            int player = NumberOf(game, keepTask.Controller);
            var info = record.MulliganOf(player);
            var offers = legal.OfType<ChooseTask>()
                .Where(t => t.Controller == keepTask.Controller).ToList();

            ChooseTask chosen;
            if (info == null)
            {
                chosen = offers.OrderByDescending(t => t.Choices.Count).First();   // 没有记录 = 全留
            }
            else
            {
                var draws = info.Draws ?? new List<DrawEntry>();
                bool isFirst = player == record.FirstPlayer;
                int replacements = isFirst ? draws.Count - 1 : draws.Count;
                int returned = info.Opening.Count(id => id != null && !ReplayCapture.SameCard(id, ReplayCapture.EngineCoinId))
                    - CountCopies(info.Keep, info.Opening);
                if (replacements != returned)
                    return $"mulligan of p{player} does not add up: {replacements} replacement draws but {returned} returned cards";

                // 替换牌摆到牌库顶；先手把回合 1 抽的那张摆在替换之后（最后一个深度）。换牌的洗回是
                // 随机的，但重演一局与写记录的一局随机数同流，落在同一处，抽出来的顺序一样。
                var script = draws.Take(replacements).Select(d => d.Card).ToList();
                if (isFirst) script.Add(draws[^1].Card);
                string error = DeckScripting.ScriptTop(game, Player(game, player), script, new HashSet<int>());
                if (error != null) return $"cannot replay mulligan of p{player}: {error}";

                chosen = MatchKeepTask(game, offers, info.Keep);
                if (chosen == null)
                    return $"cannot replay mulligan of p{player}: keep [{string.Join(", ", info.Keep)}] is not among the engine's keep choices";
            }
            if (!Runner.Act(game, chosen))
                return "the engine rejected the mulligan answer";
        }
    }

    private static int CountCopies(List<string> ids, List<string> pool) =>
        ids == null ? 0 : ids.Count(id => pool.Any(other => ReplayCapture.SameCard(id, other)));

    private static ChooseTask MatchKeepTask(Game game, List<ChooseTask> offers, List<string> keep)
    {
        string Sort(List<string> ids) => ids == null ? "" : string.Join("|", ids
            .Where(id => !ReplayCapture.SameCard(id, ReplayCapture.EngineCoinId))
            .Select(id => id).OrderBy(id => id, StringComparer.Ordinal));
        string wanted = Sort(keep);
        return offers.FirstOrDefault(task => Sort(task.Choices
            .Select(id => game.IdEntityDic[id].Card.Id).ToList()) == wanted);
    }

    // —— 步骤 ——

    private sealed class Snapshot
    {
        internal int StepIndex;    // 快照属于“这一步开始之前”
        internal Game Game;
    }

    private static void ReplaySteps(Game game, ReplayRecord record, ReplayReport report, bool verbose)
    {
        var snapshots = new List<Snapshot>();
        for (int s = 0; s < record.Steps.Count; s++)
        {
            var step = record.Steps[s];
            int number = s + 1;

            var diffs = CompareState(game, step.State, record.LocalPlayer);
            if (diffs.Count != 0)
            {
                // 这一步之前的状态是上一步执行出来的：上一步里有没被记录罩住的随机。挂起的选择
                // 也是上一步开的（挂起期间没有别的步骤能插进来），重试都回到上一步之前。
                if (TryRetry(record, report, snapshots, s - 1, s, null, null, out game))
                    continue;
                report.FirstMismatchStep = s;
                report.FirstMismatchTurn = step.Turn;
                report.Details.AddRange(diffs);
                return;
            }
            report.StepsCompared++;
            report.StepsMatched++;
            if (verbose)
                Console.WriteLine($"{number} turn {step.Turn} p{step.Actor} {step.Kind} {step.Source?.Card ?? "-"}"
                    + $" -> {step.Target?.Card ?? "-"} : ok");

            snapshots.Add(new Snapshot { StepIndex = s, Game = game.CloneExact() });
            snapshots.RemoveAll(snap => snap.StepIndex < s - 1);

            CompareLegal(game, step, number, report);

            string scriptError = ScriptDecks(game, step);
            if (scriptError != null)
            {
                report.FirstMismatchStep = s;
                report.FirstMismatchTurn = step.Turn;
                report.Details.Add(scriptError);
                return;
            }

            var legal = Runner.Legal(game);
            string error = FindTask(game, legal, step, number, out var task);
            bool accepted = error == null && Runner.Act(game, task);
            if (error == null && !accepted)
                error = $"cannot replay step {number} (turn {step.Turn}): the engine rejected the action"
                    + $" ({ReplayCapture.DescribeTask(task, game)}); legal were: {DescribeLegal(game, legal)}";
            if (error != null)
            {
                // 决定清单在挂起的选择之外是确定的：重掷随机数救不了它，只有选择本身是随机的
                //（抽样本、发现），那时挂起的选择还在，回到上一步之前重掷。
                int baseStep = HasPendingChoice(game) ? s - 1 : -1;
                // 从牌库里发现的选择：pick 点名的卡本来就在那副牌库里，补种回去再重做这一段
                //（选项取自牌库内容，记录里没有牌表，只能这样还原）。
                string plantCard = PickableFromDeckChoice(game, step) ? step.Pick?[0] : null;
                string plantPlayer = plantCard != null ? step.Actor.ToString() : null;
                if (baseStep >= 0 && TryRetry(record, report, snapshots, baseStep, s, plantPlayer, plantCard, out game))
                    continue;
                report.FirstMismatchStep = s;
                report.FirstMismatchTurn = step.Turn;
                report.Details.Add(error);
                return;
            }
        }

        var finalDiffs = CompareState(game, record.Final, record.LocalPlayer);
        if (finalDiffs.Count != 0)
        {
            report.Stage = "final";
            report.FirstMismatchStep = record.Steps.Count;
            report.FirstMismatchTurn = record.Final.Turn;
            report.Details.AddRange(finalDiffs.Select(d => $"final: {d}"));
            return;
        }
        int engineWinner = game.Player1.PlayState == PlayState.WON ? 1 : game.Player2.PlayState == PlayState.WON ? 2 : 0;
        report.WinnerLine = $"winner {engineWinner} = record {record.Result.Winner}";
        if (record.Result.Winner != 0 && engineWinner != record.Result.Winner)
        {
            report.Stage = "final";
            report.FirstMismatchStep = record.Steps.Count;
            report.FirstMismatchTurn = record.Final.Turn;
            report.Details.Add($"winner engine {engineWinner} vs record {record.Result.Winner}");
        }
    }

    // 一步执行不了或状态对不上时：回到上一步（挂着的选择就是上一步开的）之前的快照，把这一段
    // 重做一遍，第一条比过去的流算赢。两类：
    //  - 依赖随机的效果（抽样本、发现）：CloneForSimulation 换一条独立种子的流，作用等于先从
    //    game.Random 取走 k 个随机数；
    //  - 从牌库里发现（诅咒阁楼 TLC_451）：选项取自牌库内容，而牌表记录里没有。把 pick 点名的
    //    卡补种回牌库（它本来就在写记录那方的牌库里，这一步的选择事实证明），再用 CloneExact 保留
    //    同一条流、如数取走写记录一方抽样用掉的随机数（k = 0..64，第一条对上的就是当时的真实
    //    消耗）——此后两条流完全重新对齐，之后各步不用再重试。
    private static bool TryRetry(ReplayRecord record, ReplayReport report, List<Snapshot> snapshots,
        int baseStep, int failedStep, string plantPlayer, string plantCard, out Game adopted)
    {
        adopted = null;
        if (baseStep < 0) return false;
        var snapshot = snapshots.FirstOrDefault(snap => snap.StepIndex == baseStep);
        if (snapshot == null) return false;
        int rounds = plantCard == null ? 128 : 65;
        for (int k = 0; k < rounds; k++)
        {
            Game clone;
            string how;
            if (plantCard != null)
            {
                clone = snapshot.Game.CloneExact();
                DeckScripting.Plant(clone, int.Parse(plantPlayer), plantCard);
                BurnRandom(clone, k);
                how = $"{k} random draws burned, replanted {plantCard}";
            }
            else if (k < 64)
            {
                // 先试“如数取走 k 个”：写记录一方多用掉的随机数通常是个固定小差额（比如从牌库里
                // 发现时的抽样），取走正好那么多，两条流从此完全重新对齐，之后各步都不用再重试。
                clone = snapshot.Game.CloneExact();
                BurnRandom(clone, k + 1);
                how = $"{k + 1} random draws burned";
            }
            else
            {
                // 再试换一条独立种子的流（作用等于先取走一大把随机数）；取不走对上的话，才认作
                // 重新对齐不了的真实分歧。
                clone = snapshot.Game.CloneForSimulation(k - 63);
                how = $"reseeded ({k - 63})";
            }
            bool ok = true;
            for (int i = baseStep; ok && i <= failedStep; i++)
                ok = ReplayOneOnClone(clone, record.Steps[i], record.LocalPlayer);
            if (!ok) continue;
            adopted = clone;
            snapshots.RemoveAll(snap => snap.StepIndex > baseStep);   // 换了流，后面的快照都是旧局的了
            report.Retries.Add($"step {failedStep + 1}: matched on retry ({how})");
            return true;
        }
        return false;
    }

    // 取走 k 个随机数（补充说明 6 的做法）。Game.Random 是引擎内部属性，补充说明点名要动它，
    // 这里用一处受控的反射拿到；引擎更新时这里会显式抛错，不会悄悄算错。
    private static void BurnRandom(Game game, int draws)
    {
        if (draws <= 0) return;
        var property = typeof(Game).GetProperty("Random", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("the engine no longer exposes its random source (Game.Random)");
        if (property.GetValue(game) is not Util.DeepCloneableRandom random)
            throw new InvalidOperationException("the engine's random source is not Util.DeepCloneableRandom");
        for (int i = 0; i < draws; i++) random.Next();
    }

    // 在克隆上把一步完整走一遍（比状态、摆牌库、执行）。克隆上不写报告，行不行只看结果。
    private static bool ReplayOneOnClone(Game clone, StepInfo step, int localPlayer)
    {
        if (CompareState(clone, step.State, localPlayer).Count != 0) return false;
        if (ScriptDecks(clone, step) != null) return false;
        string error = FindTask(clone, Runner.Legal(clone), step, 0, out var task);
        return error == null && Runner.Act(clone, task);
    }

    private static bool HasPendingChoice(Game game) =>
        game.Resolution.HasSuspendedEffect
        || game.Player1.Choice != null && game.Player1.Choice.ChoiceType != ChoiceType.MULLIGAN
        || game.Player2.Choice != null && game.Player2.Choice.ChoiceType != ChoiceType.MULLIGAN;

    // 挂着的选择是不是“从牌库里发现”这类（诅咒阁楼）：选项是牌库的实体，记录里没有牌表，
    // pick 点名的卡要补种回牌库这一段才重演得动。
    private static bool PickableFromDeckChoice(Game game, StepInfo step)
    {
        if (step.Kind != "choice" || step.Pick == null || step.Pick.Count == 0) return false;
        foreach (var player in new[] { game.Player1, game.Player2 })
            if (player.Choice != null)
            {
                var source = game.IdEntityDic[player.Choice.SourceId];
                if (source.Card.Id == RecordedGame.CatalogCardId) return true;
            }
        return false;
    }

    // —— E4：可见状态 ——

    private static List<string> CompareState(Game game, StateInfo expected, int localPlayer)
    {
        var diffs = new List<string>();
        var actual = ReplayCapture.CaptureState(game);
        if (actual.Turn != expected.Turn)
            diffs.Add($"turn engine {actual.Turn} vs record {expected.Turn}");
        foreach (int p in new[] { 1, 2 })
        {
            string x = $"p{p}";
            var a = actual.Player(p);
            var e = expected.Player(p);
            if (e == null) continue;
            if (a.Mana != e.Mana) diffs.Add($"{x}.mana engine {a.Mana} vs record {e.Mana}");
            if (a.ManaLeft != e.ManaLeft) diffs.Add($"{x}.mana_left engine {a.ManaLeft} vs record {e.ManaLeft}");
            CompareHero(x, a.Hero, e.Hero, diffs);
            CompareBoard(x, a, e, diffs);
            CompareHand(x, a, e, p == localPlayer, diffs);
            if (a.Deck != e.Deck) diffs.Add($"{x}.deck engine {a.Deck} vs record {e.Deck}");
            if (a.Secrets != e.Secrets) diffs.Add($"{x}.secrets engine {a.Secrets} vs record {e.Secrets}");
            if (a.Power != null && e.Power != null && a.Power.Used != e.Power.Used)
                diffs.Add($"{x}.power.used engine {a.Power.Used} vs record {e.Power.Used}");
            CompareWeapon(x, a.Weapon, e.Weapon, diffs);
        }
        return diffs;
    }

    private static void CompareHero(string x, HeroState a, HeroState e, List<string> diffs)
    {
        // 英雄牌 ID 不比（皮肤）：记录 HERO_07a、引擎 HERO_07 说的是同一个英雄。
        if (a.Health != e.Health) diffs.Add($"{x}.hero.health engine {a.Health} vs record {e.Health}");
        if (a.Armor != e.Armor) diffs.Add($"{x}.hero.armor engine {a.Armor} vs record {e.Armor}");
        if (a.Attack != e.Attack) diffs.Add($"{x}.hero.atk engine {a.Attack} vs record {e.Attack}");
        if (a.Frozen != e.Frozen) diffs.Add($"{x}.hero.frozen engine {a.Frozen} vs record {e.Frozen}");
        if (a.Immune != e.Immune) diffs.Add($"{x}.hero.immune engine {a.Immune} vs record {e.Immune}");
    }

    private static void CompareBoard(string x, PlayerState a, PlayerState e, List<string> diffs)
    {
        if (a.Board.Count != e.Board.Count)
            diffs.Add($"{x}.board engine {a.Board.Count} minions vs record {e.Board.Count}");
        int last = Math.Min(a.Board.Count, e.Board.Count);
        for (int i = 0; i < last; i++)
        {
            var m = a.Board[i];
            var r = e.Board[i];
            string f = $"{x}.board[{i + 1}]";
            if (!ReplayCapture.SameCard(m.Card, r.Card)) diffs.Add($"{f}.card engine {m.Card} vs record {r.Card}");
            if (m.Kind != r.Kind) diffs.Add($"{f}.kind engine {m.Kind} vs record {r.Kind}");
            if (m.Attack != r.Attack) diffs.Add($"{f}.atk engine {m.Attack} vs record {r.Attack}");
            if (m.Health != r.Health) diffs.Add($"{f}.health engine {m.Health} vs record {r.Health}");
            if (m.Pos != r.Pos) diffs.Add($"{f}.pos engine {m.Pos} vs record {r.Pos}");
            Flag(f, "taunt", m.Taunt, r.Taunt, diffs);
            Flag(f, "shield", m.Shield, r.Shield, diffs);
            Flag(f, "stealth", m.Stealth, r.Stealth, diffs);
            Flag(f, "frozen", m.Frozen, r.Frozen, diffs);
            Flag(f, "silenced", m.Silenced, r.Silenced, diffs);
            Flag(f, "immune", m.Immune, r.Immune, diffs);
            Flag(f, "exhausted", m.Exhausted, r.Exhausted, diffs);
            Flag(f, "reborn", m.Reborn, r.Reborn, diffs);
            Flag(f, "windfury", m.Windfury, r.Windfury, diffs);
        }
    }

    private static void CompareHand(string x, PlayerState a, PlayerState e, bool indexWise, List<string> diffs)
    {
        if (a.Hand.Count != e.Hand.Count)
            diffs.Add($"{x}.hand engine {a.Hand.Count} cards vs record {e.Hand.Count}");
        if (indexWise)
        {
            // 本地方：手牌顺序日志里是确切的，按下标比；null 项（没揭晓）跳过。
            int last = Math.Min(a.Hand.Count, e.Hand.Count);
            for (int i = 0; i < last; i++)
            {
                if (e.Hand[i] == null) continue;
                if (!ReplayCapture.SameCard(a.Hand[i], e.Hand[i]))
                    diffs.Add($"{x}.hand[{i + 1}] engine {a.Hand[i]} vs record {e.Hand[i]}");
            }
            for (int i = 0; i < last; i++)
            {
                if (e.Costs != null && i < e.Costs.Count && e.Costs[i] is int want && want != a.Costs[i])
                    diffs.Add($"{x}.costs[{i + 1}] engine {a.Costs[i]} vs record {want}");
            }
        }
        else
        {
            // 对手的手牌：日志不记换位，顺序是推测的，按集合比——张数要相等，记录里已知的 ID
            // 都要有，引擎手里多出来的已知 ID 也要报。
            var engine = Multiset(a.Hand);
            var record = Multiset(e.Hand.Where(id => id != null));
            foreach (var pair in record)
                if (engine.TryGetValue(pair.Key, out int have) && have >= pair.Value) engine[pair.Key] -= pair.Value;
                else diffs.Add($"{x}.hand engine is missing {pair.Value} x {pair.Key} the record knows");
            foreach (var pair in engine)
                if (pair.Value > 0 && pair.Key != null)
                    diffs.Add($"{x}.hand engine has {pair.Value} extra x {pair.Key} the record does not know");
            if (e.Costs != null)
            {
                var engineCosts = Multiset(a.Costs.Select(cost => (int?)cost));
                foreach (int? want in e.Costs.Where(cost => cost != null))
                    if (engineCosts.TryGetValue(want, out int have) && have > 0) engineCosts[want] = have - 1;
                    else diffs.Add($"{x}.costs engine has no card costing {want} the record knows");
            }
        }
    }

    private static Dictionary<string, int> Multiset(IEnumerable<string> ids)
    {
        var counts = new Dictionary<string, int>();
        foreach (string id in ids) counts[id] = counts.GetValueOrDefault(id) + 1;
        return counts;
    }

    private static Dictionary<int?, int> Multiset(IEnumerable<int?> values)
    {
        var counts = new Dictionary<int?, int>();
        foreach (int? value in values) counts[value] = counts.GetValueOrDefault(value) + 1;
        return counts;
    }

    private static void CompareWeapon(string x, WeaponState a, WeaponState e, List<string> diffs)
    {
        if (a == null && e == null) return;
        if (a == null || e == null)
        {
            diffs.Add($"{x}.weapon engine {(a == null ? "none" : a.Card)} vs record {(e == null ? "none" : e.Card)}");
            return;
        }
        if (!ReplayCapture.SameCard(a.Card, e.Card)) diffs.Add($"{x}.weapon.card engine {a.Card} vs record {e.Card}");
        if (a.Attack != e.Attack) diffs.Add($"{x}.weapon.atk engine {a.Attack} vs record {e.Attack}");
        if (a.Durability != e.Durability) diffs.Add($"{x}.weapon.durability engine {a.Durability} vs record {e.Durability}");
    }

    private static void Flag(string field, string name, bool engine, bool record, List<string> diffs)
    {
        if (engine != record) diffs.Add($"{field}.{name} engine {engine} vs record {record}");
    }

    // —— E5：合法动作清单（发现，不算对不上） ——

    private static void CompareLegal(Game game, StepInfo step, int number, ReplayReport report)
    {
        if (step.Legal == null || step.Kind is not ("option" or "end_turn")) return;
        string[][] engine = ReplayCapture.LegalSignature(Runner.Legal(game));
        string Normalize(string[] entry) =>
            entry[0] is "HERO" or "HERO_POWER" ? entry[0] : $"{entry[0]} {entry[1]}";
        var want = step.Legal.Select(Normalize).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var have = engine.Select(Normalize).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var engineOnly = have.Except(want).ToList();
        var recordOnly = want.Except(have).ToList();
        if (engineOnly.Count == 0 && recordOnly.Count == 0) return;
        report.LegalFindings.Add($"step {number}: legal actions differ: engine has [{string.Join(", ", engineOnly)}]"
            + $" not in the record; record has [{string.Join(", ", recordOnly)}] the engine does not offer");
    }

    // —— 牌库摆位（补充说明：先底段后顶部） ——

    private static string ScriptDecks(Game game, StepInfo step)
    {
        var reserved = new HashSet<int>();
        foreach (int player in new[] { 1, 2 })
        {
            var segment = step.DeckBottomOf(player);
            if (segment == null) continue;
            string error = DeckScripting.ScriptBottom(game, Player(game, player), segment, reserved);
            if (error != null) return $"cannot script step {step.Turn}: {error}";
        }
        foreach (int player in new[] { 1, 2 })
        {
            var tops = step.DrawsOf(player).Where(entry => entry.Tag == null).Select(entry => entry.Card).ToList();
            if (tops.Count == 0) continue;
            string error = DeckScripting.ScriptTop(game, Player(game, player), tops, reserved);
            if (error != null) return $"cannot script step (turn {step.Turn}): {error}";
        }
        return null;
    }

    // —— E3：把记录里的一步对到引擎的合法决定 ——

    private static string FindTask(Game game, IReadOnlyList<PlayerTask> legal, StepInfo step, int number, out PlayerTask found)
    {
        found = null;
        int turn = step.Turn;
        switch (step.Kind)
        {
            case "end_turn":
            {
                int current = NumberOf(game, game.CurrentPlayer);
                if (current != step.Actor)
                    return $"cannot replay step {number}: it is p{current}'s turn in the engine";
                found = legal.OfType<EndTurnTask>().FirstOrDefault(t => NumberOf(game, t.Controller) == step.Actor);
                if (found == null) return NoMatch(game, legal, step, number);
                return null;
            }
            case "choice":
            {
                // 挂着的选择有两种：GENERAL（发现、样本）和 TARGET（效果接着问目标），都按同一份记录答。
            var offers = legal.OfType<ChooseTask>()
                .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET).ToList();
                if (step.Pick == null || step.Pick.Count == 0)
                    return $"cannot replay step {number} (turn {turn}): a choice step without a pick";
                if (offers.Count == 0)
                    return $"cannot replay step {number} (turn {turn}): no choice is pending in the engine";
                var offerIds = offers.Select(t => game.IdEntityDic[t.Choices[0]].Card.Id).ToList();
                found = offers.FirstOrDefault(t => ReplayCapture.SameCard(game.IdEntityDic[t.Choices[0]].Card.Id, step.Pick[0]));
                if (found == null)
                    return $"cannot replay step {number} (turn {turn}): pick {step.Pick[0]} is not among the engine's offers"
                        + $" [{string.Join(", ", offerIds)}] (random sample from the deck)";
                return null;
            }
            default:
                return MatchOption(game, legal, step, number, out found);
        }
    }

    private static string MatchOption(Game game, IReadOnlyList<PlayerTask> legal, StepInfo step, int number, out PlayerTask found)
    {
        found = null;
        var src = step.Source;
        if (src == null) return $"cannot replay step {number}: the step has no source";
        var actor = Player(game, step.Actor);

        if (src.Kind == "HERO")
        {
            // 英雄攻击：HeroAttackTask 没有来源实体，攻的就是行动方的英雄。
            string targetError = ResolveTarget(game, actor, step.Target, out var target);
            if (targetError != null) return $"cannot replay step {number} (turn {step.Turn}): {targetError}";
            found = legal.OfType<HeroAttackTask>()
                .Where(t => t.Controller == actor)
                .OrderByDescending(t => t.ActionTarget == target)
                .FirstOrDefault();
            if (found == null || (step.Target != null && ((HeroAttackTask)found).ActionTarget != target))
                return NoMatch(game, legal, step, number);
            return null;
        }
        if (src.Kind == "HERO_POWER")
        {
            // 英雄技能只按玩家认（皮肤记录里的技能 ID 和引擎的不同）；目标用来挑。
            string targetError = ResolveTarget(game, actor, step.Target, out var target);
            if (targetError != null) return $"cannot replay step {number} (turn {step.Turn}): {targetError}";
            found = legal.OfType<HeroPowerTask>()
                .Where(t => t.Controller == actor)
                .OrderByDescending(t => t.ActionTarget == target)
                .FirstOrDefault();
            if (found == null || (step.Target != null && ((HeroPowerTask)found).ActionTarget != target))
                return NoMatch(game, legal, step, number);
            return null;
        }
        if (src.Zone == "HAND")
        {
            // 出手牌。出牌优先于交易/备战（引擎把少数手牌当“激活”给，比如 BE_017 这类：来源对上就行）。
            string targetError = ResolveTarget(game, actor, step.Target, out var target);
            if (targetError != null) return $"cannot replay step {number} (turn {step.Turn}): {targetError}";
            var candidates = legal.Where(t => t.Source != null && t.Source.Zone.Type == Zone.HAND
                && t.Controller == actor && ReplayCapture.SameCard(t.Source.Card.Id, src.Card)).ToList();
            found = candidates
                .OrderByDescending(t => t is PlayCardTask)
                .ThenByDescending(t => t.ActionTarget == target)
                .ThenByDescending(t => t is PlayCardTask play && play.Source is (Minion or BoardObject)
                    && (step.Position == null || play.ZonePosition == step.Position))
                .FirstOrDefault();
            if (found == null) return NoMatch(game, legal, step, number);
            if (step.Target != null && found.ActionTarget != target)
                return NoMatch(game, legal, step, number);
            return null;
        }
        if (src.Zone == "PLAY" && src.Kind is "MINION" or "LOCATION")
        {
            var source = BoardAt(actor, src.Pos);
            if (source == null)
                return $"cannot replay step {number} (turn {step.Turn}): p{step.Actor} has no {src.Kind} at board position {src.Pos}";
            string targetError = ResolveTarget(game, actor, step.Target, out var target);
            if (targetError != null) return $"cannot replay step {number} (turn {step.Turn}): {targetError}";
            var candidates = legal.Where(t => t.Source == source).ToList();
            found = candidates
                // 有目标就是攻击，没有目标才是它自己的激活（古神那类）。
                .OrderByDescending(t => step.Target != null ? t.ActionTarget == target : t is not MinionAttackTask)
                .FirstOrDefault();
            if (found == null || (step.Target != null && found.ActionTarget != target))
                return NoMatch(game, legal, step, number);
            return null;
        }
        return $"cannot replay step {number}: a step with source p{src.Player} {src.Zone}/{src.Kind} cannot be matched";
    }

    private static string NoMatch(Game game, IReadOnlyList<PlayerTask> legal, StepInfo step, int number)
    {
        string verb = step.Source?.Zone == "HAND" ? "plays"
            : step.Source?.Kind is "MINION" or "HERO" ? "attacks"
            : step.Source?.Kind == "HERO_POWER" ? "uses"
            : step.Source?.Kind == "LOCATION" ? "activates" : "acts with";
        string target = step.Target == null ? "-" : $"p{step.Target.Player} {step.Target.Card ?? step.Target.Kind}";
        return $"cannot replay step {number} (turn {step.Turn}): p{step.Actor} {verb} {step.Source?.Card ?? "-"} -> {target};"
            + $" legal were: {DescribeLegal(game, legal)}";
    }

    private static string DescribeLegal(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var items = legal.Select(t => ReplayCapture.DescribeTask(t, game)).ToList();
        return "[" + string.Join("; ", items.Take(20)) + (items.Count > 20 ? "; ..." : "") + "]";
    }

    // 目标参照落到引擎实体：kind HERO 就是那方的英雄（卡牌 ID 忽略，皮肤）；PLAY 上的 MINION/LOCATION
    // 是那方战场第 pos 个；HAND 是那方手牌第 pos 张。记录给出非 null 的卡牌 ID 时必须对上。
    private static string ResolveTarget(Game game, Controller actor, EntityRef t, out IPlayable target)
    {
        target = null;
        if (t == null) return null;
        var player = Player(game, t.Player);
        IPlayable entity;
        if (t.Kind == "HERO") entity = player.Hero;
        else if (t.Zone == "HAND") entity = t.Pos >= 1 && t.Pos <= player.HandZone.Count ? player.HandZone[t.Pos - 1] : null;
        else if (t.Zone == "PLAY") entity = BoardAt(player, t.Pos);
        else if (t.Zone == "SECRET") entity = player.SecretZone.FirstOrDefault(s => s.ZonePosition + 1 == t.Pos);
        else if (t.Zone == "DECK") entity = null;
        else entity = null;
        if (entity == null)
            return $"the record points at a target the engine does not have (p{t.Player} {t.Zone}/{t.Kind}@{t.Pos})";
        if (t.Card != null && !ReplayCapture.SameCard(entity.Card.Id, t.Card))
            return $"the record's target does not match the engine (engine {entity.Card.Id} vs record {t.Card})";
        target = entity;
        return null;
    }

    private static IPlayable BoardAt(Controller player, int pos)
    {
        var slots = player.BoardZone.Slots;
        return pos >= 1 && pos <= slots.Count ? slots[pos - 1] : null;
    }

    private static Controller Player(Game game, int number) => number == 1 ? game.Player1 : game.Player2;

    private static int NumberOf(Game game, Controller player) => player == game.Player1 ? 1 : 2;
}
