using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 不变值 ①（设计 docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md 第 3.2 节）：评估器的输出
// 与批的组成无关。同一批观察，单件各评一次、并成一整批评一次、按随机分组评若干次，逐个观察比输出：每个输出向量的最大差
// 不超过 Tolerance；单件结果里最大项比第二大项高出 Tolerance 以上时，批评结果的最大项必须是同一个下标（打平的不比下标）。
// 证明末行打出量到的最大差。契约红了就是反例，按第 3.3 节报，不放宽 Tolerance。
// 观察取自真实对局：贪心打三局（暗影牧对野猪术的主版本牌表），每个决定留一份观察。默认用 tiny-evaluator.onnx；
// 环境变量 SOLOSTONE_PROOF_MODEL 指到别的模型就用它（真模型的数字要带 GPU、在常驻容器里跑）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class EvalBatchProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Taken = 256;
    private const float Tolerance = 1e-3f;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Root() => Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));

    private static string Model()
    {
        string chosen = Environment.GetEnvironmentVariable("SOLOSTONE_PROOF_MODEL");
        return string.IsNullOrEmpty(chosen) ? Path.Combine(Root(), "tests", "league-tools", "data", "tiny-evaluator.onnx") : chosen;
    }

    // 包着贪心的策略：每个决定先留一份观察再让贪心选。换牌不留（不是搜索的决定）。
    private sealed class Capture : IPolicy
    {
        private readonly GreedyPolicy _inner;
        public readonly List<Observation> Seen = new();
        public string Name => "capture";
        public Capture(int seed) => _inner = new GreedyPolicy(seed);
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            if (player.Choice?.ChoiceType != ChoiceType.MULLIGAN) Seen.Add(Observation.Build(game, player, legal));
            return _inner.Choose(game, player, legal);
        }
    }

    [GroupProof("league-eval-batch")]
    internal static void Run()
    {
        string meta = DeckList.FindFile(MetaFile);
        Archetypes.Load(meta);
        var decks = DeckList.AllFromMetaFile(meta);
        DeckList mine = decks.First(deck => deck.Id == "953d43b55ac7"), theirs = decks.First(deck => deck.Id == "067cbecd0b99");
        var seen = new List<Observation>();
        for (int game = 0; game < 6; game++)
        {
            var first = new Capture(80001 + game * 2);
            var second = new Capture(80002 + game * 2);
            Runner.Play(new GameSpec(mine, theirs, 80001 + game, game % 2 + 1), first, second);
            seen.AddRange(first.Seen);
            seen.AddRange(second.Seen);
        }
        Check(seen.Count >= Taken, $"six greedy games leave at least {Taken} observations ({seen.Count})");
        List<Observation> sample = seen.Where((_, index) => index % (seen.Count / Taken) == 0).Take(Taken).ToList();
        using var evaluator = new OnnxEvaluator(Model());

        var alone = new EvaluatorResult[sample.Count];
        for (int i = 0; i < sample.Count; i++) alone[i] = evaluator.Evaluate(new[] { sample[i] })[0];
        Compare(alone, evaluator.Evaluate(sample), "the whole set in one batch");
        var random = new Random(7);
        int batches = 0;
        for (int at = 0; at < sample.Count;)
        {
            int size = Math.Min(sample.Count - at, random.Next(1, 33));
            EvaluatorResult[] part = evaluator.Evaluate(sample.GetRange(at, size));
            Compare(alone.Skip(at).Take(size).ToArray(), part, "random batch " + batches + " of " + size);
            at += size;
            batches++;
        }
        Console.WriteLine($"PASS league eval batch: {sample.Count} observations from six greedy games, each evaluated alone, then in one batch of"
            + $" {sample.Count} and in {batches} random batches, give the same outputs within {Tolerance}; largest differences logits {_maxLogits:e2},"
            + $" value {_maxValue:e2}, win_now {_maxWin:e2}, lose_now {_maxLose:e2}, keep {_maxKeep:e2}, belief {_maxBelief:e2}, route {_maxRoute:e2};"
            + $" model {Path.GetFileName(Model())}");
    }

    private static float _maxLogits, _maxValue, _maxWin, _maxLose, _maxKeep, _maxBelief, _maxRoute;

    // 逐个观察比对两份结果（下标一一对应）：向量差不过 Tolerance；单件结果的最大项独占时批评结果的最大项是同一个下标。
    private static void Compare(EvaluatorResult[] expected, EvaluatorResult[] got, string what)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            EvaluatorResult a = expected[i], b = got[i];
            string where = $"observation {i}: {what}";
            _maxLogits = Math.Max(_maxLogits, MaxDiff(a.Logits, b.Logits));
            _maxKeep = Math.Max(_maxKeep, MaxDiff(a.Keep, b.Keep));
            _maxBelief = Math.Max(_maxBelief, MaxDiff(a.Belief, b.Belief));
            _maxRoute = Math.Max(_maxRoute, MaxDiff(a.Route, b.Route));
            _maxValue = Math.Max(_maxValue, Math.Abs(a.Value - b.Value));
            _maxWin = Math.Max(_maxWin, Math.Abs(a.WinNow - b.WinNow));
            _maxLose = Math.Max(_maxLose, Math.Abs(a.LoseSoon - b.LoseSoon));
            Check(_maxLogits <= Tolerance && _maxKeep <= Tolerance && _maxBelief <= Tolerance && _maxRoute <= Tolerance,
                where + " moves a vector (largest difference so far logits " + _maxLogits + ")");
            Check(Math.Abs(a.Value - b.Value) <= Tolerance && Math.Abs(a.WinNow - b.WinNow) <= Tolerance && Math.Abs(a.LoseSoon - b.LoseSoon) <= Tolerance,
                where + " moves a state output (value " + a.Value + " vs " + b.Value + ")");
            Check(a.Unseen == b.Unseen, where + " changes the unseen count");
            foreach (float[] vector in new[] { a.Logits, a.Keep, a.Belief, a.Route })
            {
                if (vector == null) continue;
                float[] copy = (float[])vector.Clone();
                Array.Sort(copy);
                float top = copy[copy.Length - 1], second = copy.Length > 1 ? copy[copy.Length - 2] : float.NegativeInfinity;
                if (top - second > Tolerance)
                {
                    float[] other = vector == a.Logits ? b.Logits : vector == a.Keep ? b.Keep : vector == a.Belief ? b.Belief : b.Route;
                    Check(Array.IndexOf(vector, top) == Array.IndexOf(other, other.Max()), where + " moves the top entry");
                }
            }
        }
    }

    // 两个向量逐项差的最大值；长度不同或出现 NaN 记正无穷。
    private static float MaxDiff(float[] a, float[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return a == b ? 0f : float.PositiveInfinity;
        float worst = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            float diff = Math.Abs(a[i] - b[i]);
            if (float.IsNaN(diff)) return float.PositiveInfinity;
            worst = Math.Max(worst, diff);
        }
        return worst;
    }
}
