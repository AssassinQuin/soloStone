using System.Diagnostics;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// mcts 策略：蒙特卡洛树搜索的驱动器和读数壳（value-network V2 第 3 步）。搜索本体在 <see cref="Search"/>——
/// 策略头给叶子的先验、价值头在叶子上截断、终局用真实结果，没有 rollout，也不引用贪心或随机策略
/// （设计表 docs/superpowers/specs/2026-12-17-value-network-v2-revision-design.md 的 §8）。
/// <para>每个可搜索的决定建一个 <see cref="Search"/>：评估器从构造进来（<c>--model</c> 的 ONNX 模型），
/// 模拟数 <see cref="Simulations"/>、探索常数 <see cref="Exploration"/> 照旧可调。换牌走评估器的换牌头
/// （合不成「留下哪几张」就全留，照 NeuralPolicy 的换牌路子），不搜索、不退回；唯一合法动作直答；
/// 其余决定先过回合内的重复护栏（<see cref="RepeatGuard"/>，自己的计数表，换了局或回合先清——和 NeuralPolicy
/// 同一条规则），过滤后的清单进搜索。</para>
/// <para>兜底（§8）：全部模拟作废（克隆失败、评估失败）记 <c>"game clone failed"</c>；搜索没有产出记
/// <c>"the search produced nothing"</c>；都取合法清单第一项并计一次回退（<see cref="Fallbacks"/>）。
/// 读数（LastVisitCounts 等）全部保留，对局日志（SeatPolicies.LoggedPolicy）和汇总行照旧读；
/// 访问数和价值摆在传入的合法清单上——护栏拿走过的动作是 0（按任务对回原清单的下标）。</para>
/// </summary>
public sealed class MctsPolicy : IValuePolicy
{
    public string Name => "mcts";

    /// <summary>每次做决定时跑多少次模拟。</summary>
    public int Simulations { get; set; }

    /// <summary>PUCT 探索常数（进 Search）。</summary>
    public double Exploration { get; set; } = 1.4;

    /// <summary>上一次选择时，根节点对各合法动作的访问次数（与传入 legal 同序；树外/被护栏拿走的为 0）。</summary>
    public int[] LastVisitCounts { get; private set; } = Array.Empty<int>();

    /// <summary>上一次根节点总访问次数（= 完成的模拟数；作废的不回传）。</summary>
    public int LastRootVisits { get; private set; }

    /// <summary>上一次估计的己方胜率（根的均值，当前行动方视角）。</summary>
    public float LastValue { get; private set; } = float.NaN;

    /// <summary>上一次搜索里各根候选的平均价值（与传入 legal 同序；0 次访问的位置是 NaN）。对局日志的决定块用它。</summary>
    public float[] LastMeanValues { get; private set; } = Array.Empty<float>();

    /// <summary>上一次选择选中的动作在 legal 里的下标；退回时是 -1。换牌和唯一合法动作也记（它们没有搜索）。</summary>
    public int LastChosen { get; private set; } = -1;

    /// <summary>上一次选择退回的原因；没退回是 null。</summary>
    public string LastFallback { get; private set; }

    /// <summary>上一次选择的耗时（毫秒，退回的那次也算）。</summary>
    public double LastMs { get; private set; }

    // 聚合计数（SeatPolicies 收集实例、Program 汇总打印）：回答「搜索是否真的在跑」。
    /// <summary>真正跑过搜索的决定数（换牌和唯一合法动作不计）。</summary>
    public int Decisions { get; private set; }
    /// <summary>退回的决定数：全部模拟作废，或搜索没有产出。</summary>
    public int Fallbacks { get; private set; }
    /// <summary>树选出动作的决定数（有真实的访问分布，不是退化）。</summary>
    public int SearchBuilt { get; private set; }
    /// <summary>各决定的根访问数之和。</summary>
    public long SumRootVisits { get; private set; }
    /// <summary>搜索耗时总和（毫秒）。</summary>
    public long TotalMs { get; private set; }
    /// <summary>克隆的分相耗时累计（从各次 Search 累加）。</summary>
    public long CloneMs { get; private set; }
    /// <summary>树内下行的分相耗时累计。</summary>
    public long TreeMs { get; private set; }
    /// <summary>叶子评估的分相耗时累计。</summary>
    public long EvalMs { get; private set; }
    /// <summary>作废的模拟数累计（克隆失败、评估失败）。</summary>
    public int VoidSimulations { get; private set; }
    /// <summary>拒答的叶子数累计（评估器报了「没见过的卡」，值按 0.5 回传的叶子）。</summary>
    public int RefusedLeaves { get; private set; }

    private readonly IEvaluator _evaluator;
    private readonly int _seedBase;

    /// <summary>回合内的重复护栏计数（这一回合同一种动作做过几次；换了局或回合先清）。</summary>
    private readonly Dictionary<string, int> _repeats = new(StringComparer.Ordinal);
    private Game _game;
    private int _turn = -1;

    public MctsPolicy(IEvaluator evaluator, int seed, int simulations = 64)
    {
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator), "the mcts policy needs an evaluator (a model file, --model)");
        _seedBase = seed;
        Simulations = Math.Max(1, simulations);
    }

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        if (legal == null || legal.Count == 0)
            throw new InvalidOperationException("MCTS received an empty legal list");

        // 换牌：不搜索。评估器的换牌头说留哪几张，合成「留下哪几张」的合法决定；合不成全留。
        if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            return KeepForMulligan(game, player, legal);

        if (legal.Count == 1)
        {
            LastVisitCounts = new[] { 1 };
            LastMeanValues = new[] { float.NaN };
            LastRootVisits = 1;
            LastValue = float.NaN;
            LastChosen = 0;
            LastFallback = null;
            LastMs = 0;
            PlayerTask single = legal[0];
            if (game.Turn == _turn) RepeatGuard.Count(game, single, _repeats);
            return single;
        }

        Decisions++;
        LastFallback = null;
        long started = Stopwatch.GetTimestamp();
        double ElapsedMs() => (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;

        // 回合内护栏：这一回合做得太多的那几种动作先拿走，过滤后的清单进搜索（和 NeuralPolicy 同一条规则）。
        IReadOnlyList<PlayerTask> allowed = Allowed(game, legal);
        var search = new Search(game, player, allowed, _evaluator, _seedBase, Simulations) { Exploration = Exploration };
        for (int attempt = 0; attempt < Simulations && !search.Done; attempt++)
            search.Step();

        CloneMs += search.CloneMs;
        TreeMs += search.TreeMs;
        EvalMs += search.EvalMs;
        VoidSimulations += search.Voided;
        RefusedLeaves += search.RefusedLeaves;

        // 读数摆在传入的合法清单上：护栏拿走的动作是 0（按任务对回原清单的下标），树外动作也是 0。
        var visits = new int[legal.Count];
        var means = new float[legal.Count];
        Array.Fill(means, float.NaN);
        for (int j = 0; j < allowed.Count && j < search.VisitCounts.Length; j++)
        {
            int at = IndexOf(legal, allowed[j]);
            if (at < 0) continue;
            visits[at] = search.VisitCounts[j];
            means[at] = search.MeanValues[j];
        }
        LastVisitCounts = visits;
        LastMeanValues = means;
        LastRootVisits = search.Completed;
        SumRootVisits += search.Completed;
        LastValue = search.RootValue;

        int chosen = search.ChosenIndex >= 0 && search.ChosenIndex < allowed.Count ? IndexOf(legal, allowed[search.ChosenIndex]) : -1;

        TotalMs += (long)ElapsedMs();
        LastMs = ElapsedMs();

        PlayerTask task;
        if (search.Completed == 0)
            task = Fallback(legal, "game clone failed");   // 模拟一个都没做成（克隆或评估失败）
        else if (chosen < 0)
            task = Fallback(legal, "the search produced nothing");   // 树没有选出任何合法动作
        else
        {
            SearchBuilt++;
            LastChosen = chosen;
            task = legal[chosen];
        }
        if (game.Turn == _turn) RepeatGuard.Count(game, task, _repeats);
        return task;
    }

    // 回合内护栏：这一回合做得太多的那几种动作先拿走（RepeatGuard.Filter）；留下的一个不剩时 Filter 照原样给。
    // 计数表是自己的：换了局或回合先清。
    private IReadOnlyList<PlayerTask> Allowed(Game game, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn)
        {
            _game = game;
            _turn = game.Turn;
            _repeats.Clear();
        }
        return RepeatGuard.Filter(game, legal, _repeats, NeuralPolicy.RepeatLimit, out _);
    }

    private PlayerTask Fallback(IReadOnlyList<PlayerTask> legal, string reason)
    {
        Fallbacks++;
        LastFallback = reason;
        LastChosen = -1;
        return legal[0];
    }

    // 换牌：观察 + 评估器的 Keep（合成「留下的哪几张」，照 NeuralPolicy.Keep 的路子）；合不成、评估不答或
    // 拒答「没见过的卡」都全留（选项数最多的 ChooseTask）。换牌不搜索、不退回、不计数。
    private PlayerTask KeepForMulligan(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        LastVisitCounts = new int[legal.Count];
        LastMeanValues = new float[legal.Count];
        Array.Fill(LastMeanValues, float.NaN);
        LastRootVisits = 0;
        LastValue = float.NaN;
        LastChosen = -1;
        LastFallback = null;
        LastMs = 0;

        PlayerTask keep = legal.OfType<ChooseTask>().OrderByDescending(t => t.Choices.Count).First();
        try
        {
            Observation observation = Observation.Build(game, player, legal);
            EvaluatorResult result = _evaluator.Evaluate(new Observation[] { observation })[0];
            if (!(NeuralPolicy.RefuseUnseenCards && result.Unseen != 0) && result.Keep != null)
            {
                var held = new List<int>();
                for (int row = 0; row < observation.HandIds.Length && row < result.Keep.Length; row++)
                    if (result.Keep[row] > 0) held.Add(observation.HandIds[row]);
                held.Sort();
                foreach (PlayerTask option in legal)
                    if (option is ChooseTask pick && pick.Choices.OrderBy(id => id).SequenceEqual(held))
                    {
                        keep = option;
                        break;
                    }
            }
        }
        catch (Exception)
        {
            // 评估器不答：照旧全留。
        }
        LastChosen = IndexOf(legal, keep);
        return keep;
    }

    /// <summary>动作在合法清单里的下标（IReadOnlyList 没有 IndexOf；护栏拿走过动作时，读数按它对回原清单）。</summary>
    private static int IndexOf(IReadOnlyList<PlayerTask> legal, PlayerTask task)
    {
        for (int i = 0; i < legal.Count; i++)
            if (ReferenceEquals(legal[i], task)) return i;
        return -1;
    }
}
