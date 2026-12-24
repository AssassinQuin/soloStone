using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 根 Dirichlet 噪声（sim/league/Search.cs 的 SOLOSTONE_ROOT_NOISE 门控探索开关，缺省关；search-root-noise）：
// 根展开时先验掺成 p = (1−ε)·prior + ε·Dir(α)（α 0.3、ε 0.25 缺省），混合后的概率取 log 当根 logit。
// 这里钉住：① 开着（ε=0.25，α=0.3）时混合后的根先验和为 1、每个动作 > 0，且从「ε=0 的同一棵树的先验」
// 能把噪声分量按 (mixed − (1−ε)·base)/ε 复出来（和为 1、非负）；② ε=0 逐位等于噪声关（RootPriors、
// VisitCounts、ChosenIndex、ImprovedPolicy 全同）；③ 同种子同参数两次的噪声逐位一致；④ α→极小（1e-6）
// 单次抽样退化到随机顶点（一个动作拿走 ≥ 0.9 的噪声质量）、多种子下顶点铺开（没有动作的平均噪声超过
// ε 的一半——均匀期望是 ε/n，E[Dir(α)]=1/n 与 α 无关；顶点至少铺到三个动作）；⑤ α 很大（1000）时单次抽样接近均匀；
// ⑥ 噪声开着时样本答案的合同不动（改进策略量化计数每动作 ≥ 1、和 ≥ 合法数，ImprovedPolicy 和为 1）；
// ⑦ 抽世界路径上噪声同样进根 logit，同种子两次逐位一致、世界照装。旗标只换先验和终选，不改样本写法。
// 场景用评估器桩（logits 随动作行变化，先验非均匀；不起 ONNX）。检查信息用英文：有些 Windows 终端会把
// 中文输出显示成乱码。
internal static class SearchRootNoiseProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Simulations = 16;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("search-root-noise")]
    internal static void Run()
    {
        string meta = DeckList.FindFile(MetaFile);
        Archetypes.Load(meta);
        DeckList boarlock = DeckList.AllFromMetaFile(meta).First(deck => deck.Id == CommandLine.Boarlock);
        MixtureSumAndRecovery(boarlock);
        EpsZeroIsBitwiseTheNoiseOffPath(boarlock);
        SameSeedRebuildsTheSameNoise(boarlock);
        TinyAlphaCollapsesToOneActionOnAverage(boarlock);
        HugeAlphaIsNearlyUniform(boarlock);
        SampleContractUnchangedUnderNoise(boarlock);
        NoiseWithWorldsStaysDeterministic(boarlock);
        Console.WriteLine("PASS search-root-noise: with the root noise on (eps 0.25, alpha 0.3) the mixed root priors"
            + " sum to one with mass on every action and the dirichlet component is recoverable from the eps=0 tree;"
            + " eps=0 is bitwise the noise-off path; the same seed and parameters rebuild the same noise;"
            + " alpha->0 collapses each draw to one random action whose peak spreads across actions over seeds"
            + " (mean noise per action stays under half of eps, the uniform expectation), a huge alpha draws nearly uniform;"
            + " the sample-answer contract (quantized improved counts >= 1 per action, improved policy summing to one) is unchanged;"
            + " with sampled worlds the noise still lands in the root logits and stays seed-deterministic");
    }

    // ① 混合后的根先验：和为 1、每动作 > 0、与底先验不同（开关真的动了先验），噪声分量可复出（和为 1、非负）。
    private static void MixtureSumAndRecovery(DeckList deck)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(deck, 11);
        const double eps = 0.25;
        float[] basePriors = null, mixed = null;
        WithNoise(1e-3, 0, () => basePriors = RunSearch(game, actor, legal, 101).RootPriors);   // ε=0：底先验
        WithNoise(0.3, eps, () => mixed = RunSearch(game, actor, legal, 101).RootPriors);
        Check(basePriors.Length == legal.Count && mixed.Length == legal.Count,
            "the root priors are laid out in the legal order");
        double mixedSum = mixed.Sum(p => p);
        Check(Math.Abs(mixedSum - 1.0) <= 1e-4,
            $"the mixed root priors sum to one ({mixedSum:G10})");
        Check(mixed.All(p => p > 0f),
            $"the mixed root priors keep mass on every action (min {mixed.Min():G6})");
        Check(!mixed.SequenceEqual(basePriors),
            "the noise on actually moved the priors away from the eps=0 baseline");
        var noise = new double[legal.Count];
        for (int i = 0; i < legal.Count; i++)
            noise[i] = (mixed[i] - (1 - eps) * basePriors[i]) / eps;
        double noiseSum = noise.Sum();
        Check(Math.Abs(noiseSum - 1.0) <= 1e-3,
            $"the recovered dirichlet component sums to one ({noiseSum:G8})");
        Check(noise.All(n => n >= -1e-6 && n <= 1.0 + 1e-6),
            $"the recovered dirichlet component stays in 0..1 (min {noise.Min():G6}, max {noise.Max():G6})");
    }

    // ② ε=0 逐位等于噪声关：同一棵树、同一份读数。
    private static void EpsZeroIsBitwiseTheNoiseOffPath(DeckList deck)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(deck, 11);
        Search plain = RunSearch(game, actor, legal, 202);
        float[] epsZeroPriors = default, epsZeroPolicy = default;
        int[] epsZeroCounts = default;
        int epsZeroChosen = default;
        WithNoise(0.3, 0, () =>
        {
            Search epsZero = RunSearch(game, actor, legal, 202);
            epsZeroPriors = epsZero.RootPriors;
            epsZeroCounts = epsZero.VisitCounts;
            epsZeroPolicy = epsZero.ImprovedPolicy;
            epsZeroChosen = epsZero.ChosenIndex;
        });
        Check(plain.RootPriors.SequenceEqual(epsZeroPriors)
            && plain.VisitCounts.SequenceEqual(epsZeroCounts)
            && plain.ImprovedPolicy.SequenceEqual(epsZeroPolicy)
            && plain.ChosenIndex == epsZeroChosen,
            "eps=0 under the noise flag is bitwise the noise-off path (priors, counts, improved policy and pick all equal)");
    }

    // ③ 同种子同参数两次：噪声序列逐位一致（RootPriors、访问、终选全同）。
    private static void SameSeedRebuildsTheSameNoise(DeckList deck)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(deck, 11);
        Search one = default, two = default;
        WithNoise(0.3, 0.25, () =>
        {
            one = RunSearch(game, actor, legal, 303);
            two = RunSearch(game, actor, legal, 303);
        });
        Check(one.RootPriors.SequenceEqual(two.RootPriors) && one.RawVisitCounts.SequenceEqual(two.RawVisitCounts)
            && one.ChosenIndex == two.ChosenIndex,
            "the same seed and parameters rebuild the same noise (identical priors, visits and pick)");
    }

    // ④ α→极小：单次抽样退化到随机顶点（一个动作拿走 ≥ 0.9 的 ε 份量）；24 个种子里顶点铺开——
    // 每个动作的平均噪声 > 0 且 < ε/2（均匀期望是 ε/n，远低于 ε/2），至少三个不同的顶点出现过。
    private static void TinyAlphaCollapsesToOneActionOnAverage(DeckList deck)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(deck, 11);
        const double eps = 0.25, alpha = 1e-6;
        const int seeds = 24;
        var total = new double[legal.Count];
        var peaks = new HashSet<int>();
        WithNoise(alpha, eps, () =>
        {
            float[] basePriors = null;
            WithNoise(alpha, 0, () => basePriors = RunSearch(game, actor, legal, 404).RootPriors);   // 底先验（ε=0 与种子无关）
            for (int s = 0; s < seeds; s++)
            {
                float[] mixed = RunSearch(game, actor, legal, 1000 + s).RootPriors;
                int peak = -1;
                double peakNoise = -1;
                for (int i = 0; i < legal.Count; i++)
                {
                    double mass = mixed[i] - (1 - eps) * basePriors[i];
                    total[i] += mass;   // 均值上限按未归一质量对（ε/2、期望 ε/n 同单位）；
                    double n = mass / eps;
                    if (n > peakNoise) { peakNoise = n; peak = i; }
                }
                Check(peakNoise >= 0.9,
                    $"seed {s}: alpha 1e-6 collapses the dirichlet draw onto one action ({peak} carries {peakNoise:G4} of the noise mass)");
                peaks.Add(peak);
            }
        });
        for (int i = 0; i < legal.Count; i++)
            Check(total[i] < seeds * eps / 2,
                $"action {i}: the mean noise over {seeds} seeds spreads without dominating ({total[i] / seeds:G6} per seed, expected about {eps / legal.Count:G6})");
        Check(peaks.Count >= 3,
            $"the alpha->0 vertex lands on at least three different actions over {seeds} seeds ({peaks.Count}: {string.Join(",", peaks.OrderBy(x => x))})");
    }

    // ⑤ α 很大（1000）：单次抽样接近均匀——最大分量 ≤ 2.5/n、最小分量 > 0。
    private static void HugeAlphaIsNearlyUniform(DeckList deck)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(deck, 11);
        const double eps = 0.25, alpha = 1000.0;
        float[] basePriors = default, mixed = default;
        WithNoise(alpha, eps, () => mixed = RunSearch(game, actor, legal, 505).RootPriors);
        WithNoise(alpha, 0, () => basePriors = RunSearch(game, actor, legal, 505).RootPriors);
        double expected = 1.0 / legal.Count;
        for (int i = 0; i < legal.Count; i++)
        {
            double n = (mixed[i] - (1 - eps) * basePriors[i]) / eps;
            Check(n > 0 && n <= 2.5 * expected,
                $"action {i}: a huge alpha draws near-uniform noise ({n:G6} against the uniform {expected:G6})");
        }
    }

    // ⑥ 样本答案的合同不动：噪声开着时改进策略量化计数每动作 ≥ 1、和 ≥ 合法数、单值 ≤ 256，ImprovedPolicy 和为 1。
    private static void SampleContractUnchangedUnderNoise(DeckList deck)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(deck, 11);
        Search search = default;
        WithNoise(0.3, 0.25, () => search = RunSearch(game, actor, legal, 606));
        int[] counts = search.VisitCounts;
        Check(counts.All(visit => visit >= 1) && counts.Sum() >= legal.Count && counts.Max() <= 256,
            $"the quantized improved-policy counts keep their shape under the noise (min {counts.Min()}, sum {counts.Sum()}, max {counts.Max()})");
        float[] policy = search.ImprovedPolicy;
        Check(policy.Sum() is > 0.99f and < 1.01f,
            $"the improved policy still sums to one under the noise ({policy.Sum():G6})");
        Check(search.RawVisitCounts.Sum() == search.Completed,
            $"the raw candidate visits still add up to the root's ({search.RawVisitCounts.Sum()} against {search.Completed})");
    }

    // ⑦ 抽世界路径：噪声同样进根 logit，同种子两次逐位一致，世界照装。
    private static void NoiseWithWorldsStaysDeterministic(DeckList deck)
    {
        (Game game, Controller actor, List<PlayerTask> legal) = Decision(deck, 11);
        List<string> list = deck.Cards.Select(card => card.Id).ToList();
        Search one = default, two = default;
        WithNoise(0.3, 0.25, () =>
        {
            one = new Search(game, actor, legal, new KindEvaluator(UniformBelief(actor)), 707, Simulations, list) { WaveSize = Simulations };
            two = new Search(game, actor, legal, new KindEvaluator(UniformBelief(actor)), 707, Simulations, list) { WaveSize = Simulations };
            one.RunBatch(Simulations);
            two.RunBatch(Simulations);
        });
        Check(one.Completed == Simulations && one.Voided == 0 && one.InstallFailures == 0,
            $"every world installed cleanly with the noise on ({one.VoidBreakdown}; faults: {string.Join(" | ", one.FaultLog)})");
        Check(one.RootPriors.SequenceEqual(two.RootPriors) && one.ChosenIndex == two.ChosenIndex,
            "with sampled worlds the noise stays seed-deterministic (identical priors and pick)");
        Check(one.WorldLog.Count == two.WorldLog.Count
            && one.WorldLog.Zip(two.WorldLog, (a, b) => a.SimIndex == b.SimIndex && a.ArchetypeIndex == b.ArchetypeIndex
                && a.VersionIndex == b.VersionIndex && a.ResidualEntityIds.SequenceEqual(b.ResidualEntityIds)).All(same => same),
            "with sampled worlds the noise does not move the sampled worlds (identical world logs)");
    }

    // —— 场景帮手 ——

    /// <summary>旗标卫生：临时开噪声、改参数，跑完（抛了也一样）还原——进程里后面的场景和别的 proof 不吃残留。</summary>
    private static void WithNoise(double alpha, double eps, Action scenario)
    {
        bool saveNoise = Search.RootNoise;
        double saveAlpha = Search.NoiseAlpha, saveEps = Search.NoiseEps;
        Search.RootNoise = true;
        Search.NoiseAlpha = alpha;
        Search.NoiseEps = eps;
        try { scenario(); }
        finally
        {
            Search.RootNoise = saveNoise;
            Search.NoiseAlpha = saveAlpha;
            Search.NoiseEps = saveEps;
        }
    }

    /// <summary>在真对局的决定点上建一次搜索（评估器桩、顺序波、16 模拟），推进到完成。</summary>
    private static Search RunSearch(Game game, Controller actor, List<PlayerTask> legal, int seed)
    {
        var search = new Search(game, actor, legal, new KindEvaluator(null), seed, Simulations) { WaveSize = Simulations };
        while (!search.Done) search.Step();
        Check(search.Completed == Simulations && search.Voided == 0,
            $"the noise scenario completed every simulation ({search.Completed} of {Simulations}, {search.Voided} voided"
            + $"; faults: {string.Join(" | ", search.FaultLog)})");
        return search;
    }

    /// <summary>一局真对局走到第一回合的可搜索决定（换牌两边全留、法力顶满），供 Search 直接构造。</summary>
    private static (Game Game, Controller Actor, List<PlayerTask> Legal) Decision(DeckList deck, int seed)
    {
        Game game = Runner.NewGame(new GameSpec(deck, deck, Seed: seed, FirstPlayer: 1));
        for (int i = 0; i < 3; i++)
        {
            if (game.Player1.Choice?.ChoiceType != ChoiceType.MULLIGAN && game.Player2.Choice?.ChoiceType != ChoiceType.MULLIGAN) break;
            List<PlayerTask> options = Runner.Legal(game);
            Check(Runner.Act(game, options.OfType<ChooseTask>().OrderByDescending(task => task.Choices.Count).First()),
                "the keep-all mulligan is accepted by the engine");
        }
        List<PlayerTask> legal = Runner.Legal(game);
        Controller actor = legal[0].Controller;
        Check(actor.Choice == null, "the decision point carries no open choice");
        MechanicProof.Mana(actor, 10);   // 法力顶满：决定清单足够长
        legal = Runner.Legal(game);
        Check(legal.Count > 1, $"the decision point has more than one legal action ({legal.Count})");
        return (game, actor, legal);
    }

    /// <summary>候选行上的均匀分布（抽世界场景的占位 belief；采样器按这个抽原型）。</summary>
    private static float[] UniformBelief(Controller them)
    {
        int count = Archetypes.ForClass(them.HeroClass).Count;
        var belief = new float[Observation.MaxCandidates];
        for (int i = 0; i < count && i < belief.Length; i++) belief[i] = 1f / count;
        return belief;
    }

    /// <summary>logits 随动作行下标变化的评估器桩（0.4·(行%5)−0.8，先验非均匀，噪声的混合对得上一个真的底），
    /// 值恒 0.5、不拒答、不起 ONNX；belief 给构造器（抽世界场景）。</summary>
    private sealed class KindEvaluator : IEvaluator
    {
        private readonly float[] _belief;
        public KindEvaluator(float[] belief) => _belief = belief;

        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
            {
                int count = Math.Max(1, batch[i].ActionCount);
                var logits = new float[count];
                for (int a = 0; a < count; a++) logits[a] = 0.4f * (a % 5) - 0.8f;
                results[i] = new EvaluatorResult
                {
                    Logits = logits, Value = 0.5f, WinNow = 0f, LoseSoon = 0f,
                    Keep = new float[10], Belief = _belief ?? new float[Observation.MaxCandidates], Unseen = 0,
                };
            }
            return results;
        }

        void IDisposable.Dispose() { }
    }
}
