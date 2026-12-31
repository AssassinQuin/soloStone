using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using System.Text.Json;

namespace LeagueSim;

/// <summary>
/// 军师模式（--advise-record）：负责人打完的一局（Power.log 转出来的回放记录，或引擎自己录的）在引擎里重演一遍，
/// 每个属于指定座位的决定上问一次模型，把「这手模型会怎么打」写成一个建议文件。原始形态是行式文本：卡牌 ID 和
/// 分数原样（中文名由 tools/league/advise.py 渲染）；每个决定一块：
/// <c>decision &lt;序号&gt; turn &lt;回合&gt; phase &lt;mulligan|action&gt; value &lt;胜率|na&gt; legal &lt;合法动作数&gt;</c>，
/// 块内缩进两格：换牌是手牌每行的「留」分（<c>keep &lt;行&gt; &lt;卡牌 ID&gt; score &lt;分&gt; call keep|swap</c>，
/// call 的口径和网络策略同一条：score &gt; 0 算「留」），普通决定是按置信度排好的前三个候选
/// （<c>option &lt;合法清单下标&gt; &lt;动作种类&gt; src … tgt … pick … score … prob …</c>，prob 是合法动作上的
/// softmax）加模型选中的下标（<c>advised &lt;下标&gt;</c>）。模型拒答（输入里有没见过的卡、只有价值头的 V 模型）
/// 一行写明，这手没有候选；决定编不了、评不了是独立的一行 skipped，重演照旧走。重演只走记录走过的那局：
/// 建议从不执行，建议和实况对不上的地方正是复盘要看的东西。重演走「接着比」模式（ReplaySamples 同一条），
/// 一步做不了，后面的决定照走。
/// </summary>
public static class Advise
{
    /// <summary>这一局的建议读数：本座位的决定块数（拒答的也算）、拒答数、跳过数、有价值的决定的价值合计，和重演报告。</summary>
    public sealed class Summary
    {
        public int Decisions;
        public int Refusals;
        public int Skipped;
        public double ValueSum;
        public int ValueCount;
        public ReplayReport Report;
    }

    /// <summary>Program.cs 的岔口：--advise-record 的旗子 CommandLine 不认识，军师模式自己解析（--seat/--model/--out）。</summary>
    public static bool Requested(string[] args) => args.Contains("--advise-record");

    /// <summary>军师模式的命令行：读一份记录、装载一个模型、重演并把建议写出去（--out 不给就打到标准输出）。</summary>
    public static int Run(string[] args)
    {
        string record = null, model = null, outPath = null;
        int seat = 1;
        for (int i = 0; i < args.Length; i++)
        {
            string Value() => ++i < args.Length ? args[i]
                : throw new ArgumentException("option " + args[i - 1] + " needs a value");
            switch (args[i])
            {
                case "--advise-record": record = Value(); break;
                case "--model": model = Value(); break;
                case "--out": outPath = Value(); break;
                case "--seat": seat = int.Parse(Value()); break;
            }
        }
        if (record == null) throw new ArgumentException("--advise-record needs a record file");
        if (model == null) throw new ArgumentException("advise needs --model (the ONNX model to ask)");
        if (seat is not (1 or 2)) throw new ArgumentException("--seat is 1 or 2, not " + seat);
        Archetypes.Load(DeckList.FindFile("data/league/wild-meta-2026-12.json"));
        ReplayRecord loaded;
        try
        {
            loaded = ReplayJson.Read(File.ReadAllText(record));
        }
        catch (Exception error) when (error is InvalidDataException or JsonException or IOException)
        {
            Console.WriteLine("advise: cannot read the record (" + error.Message + ")");
            return 2;
        }
        using var evaluator = new OnnxEvaluator(model);
        if (outPath != null) Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
        TextWriter writer = outPath == null ? Console.Out : new StreamWriter(outPath);
        Summary summary;
        try
        {
            summary = AdviseRecord(loaded, seat, evaluator, writer, Path.GetFileName(model));
        }
        finally
        {
            if (outPath != null) writer.Dispose();
        }
        Console.WriteLine($"advise: seat {seat}, {summary.Decisions} decision(s)"
            + $" ({summary.Refusals} refused, {summary.Skipped} skipped),"
            + $" value on average {(summary.ValueCount == 0 ? "-" : GameLog.Value((float)(summary.ValueSum / summary.ValueCount)))}"
            + (outPath == null ? "" : $" -> {outPath}"));
        Console.WriteLine("replay: " + summary.Report);
        return 0;
    }

    /// <summary>重演一份记录，在 seat 座位的每个决定上问一次评估器，把建议写进 writer。label 只进文件头的 model 一行。</summary>
    public static Summary AdviseRecord(ReplayRecord record, int seat, IEvaluator evaluator, TextWriter writer, string label = null)
    {
        if (seat is not (1 or 2)) throw new ArgumentException("the seat to advise is 1 or 2, not " + seat, nameof(seat));
        var summary = new Summary();
        writer.WriteLine("# solostone-advise/1");
        writer.WriteLine($"# model {label ?? "-"}");
        int winner = record.Result?.Winner ?? 0;
        writer.WriteLine($"# record {record.Source?.Session ?? "-"} game {record.Source?.Game.ToString() ?? "-"}"
            + $" first {record.FirstPlayer} local {record.LocalPlayer} winner {winner}");
        writer.WriteLine($"# seat {seat}");

        var seen = new HashSet<(int Actor, int Step)>();
        int number = 0;
        void OnDecision(ReplayDecision point)
        {
            if (point.Actor != seat) return;
            // 建议报告对每个记录步只作一次推理，重试的同一步沿用第一次的建议。
            if (!seen.Add((point.Actor, point.Mulligan ? -1 : point.StepIndex))) return;
            int n = ++number;
            int turn = point.Game.Turn;
            try
            {
                // 座位号就是 Controller.PlayerId（1、2）；别拿 Controller.Id（实体号）当座位。
                Controller actor = point.Game.Player1.PlayerId == seat ? point.Game.Player1 : point.Game.Player2;
                Observation observation = Observation.Build(point.Game, actor, point.Legal);
                EvaluatorResult result = evaluator.Evaluate(new[] { observation })[0];
                bool refused = NeuralPolicy.RefuseUnseenCards && result.Unseen != 0;
                bool mulligan = observation.Mulligan;
                // 拒答的决定连价值也不报（网络策略的口径：拒答的 LastValue 是 NaN）。
                string value = !refused && result.HasValue ? GameLog.Value(result.Value) : "na";
                if (!refused && result.HasValue)
                {
                    summary.ValueSum += result.Value;
                    summary.ValueCount++;
                }
                writer.WriteLine($"decision {n} turn {turn} phase {(mulligan ? "mulligan" : "action")} value {value}"
                    + $" legal {(mulligan ? point.Legal.Count : observation.ActionCount)}");
                summary.Decisions++;
                if (refused)
                {
                    summary.Refusals++;
                    writer.WriteLine($"  refused unseen {result.Unseen} (the model did not answer this one)");
                    return;
                }
                if (mulligan)
                {
                    if (result.HasKeep)
                        // 换牌头：手牌每行一个「留」分，按分从高到低；分 > 0 算「留」（NeuralPolicy.Keep 同一条口径）。
                        foreach (var (row, card, score) in KeepRows(point.Game, observation, result.Keep)
                            .OrderByDescending(entry => entry.Score))
                            writer.WriteLine($"  keep {row} {card} score {GameLog.Value(score)}"
                                + $" call {(score > 0 ? "keep" : "swap")}");
                    else
                        writer.WriteLine("  keep all (the model has no keep head)");
                    return;
                }
                if (!result.HasLogits)
                {
                    // V 模型（只有价值头）：没有候选可排；网络策略这时退回合法清单第一项。
                    summary.Refusals++;
                    writer.WriteLine("  refused no-policy-head (a value-only model; the policy falls back to the first legal action)");
                    return;
                }
                int count = Math.Min(observation.ActionCount, result.Logits.Length);
                if (count == 0)
                {
                    summary.Refusals++;
                    writer.WriteLine("  refused no-actions (nothing was scored)");
                    return;
                }
                if (NeuralPolicy.AllMasked(result.Logits, count))
                {
                    // 真行动作的分数全在掩码线上（③类填充）：网络策略照合法清单第一项出手，那不是网络的判断，不当建议报。
                    writer.WriteLine("  padding all-masked (every action score sits on the mask line; the first legal action is not the model's pick)");
                    return;
                }
                // 置信度是合法动作 logits 上的 softmax（按最大分平移，防止溢出）；前三个候选按它排。
                double max = double.NegativeInfinity;
                for (int i = 0; i < count; i++) max = Math.Max(max, result.Logits[i]);
                double total = 0;
                var weights = new double[count];
                for (int i = 0; i < count; i++) total += weights[i] = Math.Exp(result.Logits[i] - max);
                int best = 0;
                for (int i = 1; i < count; i++) if (result.Logits[i] > result.Logits[best]) best = i;
                foreach (int i in Enumerable.Range(0, count).OrderByDescending(i => weights[i] / total).Take(3))
                    writer.WriteLine($"  option {i} {point.Legal[i].PlayerTaskType} src {SourceOf(point.Legal[i])}"
                        + $" tgt {TargetOf(point.Legal[i])} pick {PickOf(point.Game, point.Legal[i])}"
                        + $" score {GameLog.Value(result.Logits[i])} prob {GameLog.Value((float)(weights[i] / total))}");
                writer.WriteLine($"  advised {best}");
            }
            catch (Exception error)
            {
                // 这一决定编不了、评不了：一行原因，重演照旧走（重演自己的错不在这里吃——replayer 自己的契约照旧）。
                summary.Skipped++;
                writer.WriteLine($"skipped decision {n} turn {turn}: {error.GetType().Name}: {error.Message}");
            }
        }
        summary.Report = ReplayPlayer.Replay(record, verbose: false, continueOnMismatch: true, onDecision: OnDecision);
        return summary;
    }

    /// <summary>换牌头的手牌各行：行号、那张卡的 ID（实体号折回卡牌 ID）和「留」分。</summary>
    private static IEnumerable<(int Row, string Card, float Score)> KeepRows(Game game, Observation observation, float[] keep)
    {
        for (int row = 0; row < observation.HandIds.Length && row < keep.Length; row++)
        {
            string card = game.IdEntityDic.TryGetValue(observation.HandIds[row], out var entity)
                ? entity.Card.Id : "entity " + observation.HandIds[row].ToString();
            yield return (row, card, keep[row]);
        }
    }

    private static string SourceOf(PlayerTask task) => task.Source?.Card?.Id ?? "-";

    private static string TargetOf(PlayerTask task) => task.Target?.Card?.Id ?? "-";

    /// <summary>一个选择（CHOOSE）选中了哪些卡（实体号折回卡牌 ID）；别的动作上是 "-"。</summary>
    private static string PickOf(Game game, PlayerTask task) => task is ChooseTask choice
        ? string.Join(",", choice.Choices.Select(id => game.IdEntityDic.TryGetValue(id, out var entity) ? entity.Card.Id : id.ToString()))
        : "-";
}
