using System.Diagnostics;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 一次蒙特卡洛树搜索，是一个对象（value-network V2 第 3 步；树语义在设计表
/// docs/superpowers/specs/2026-12-17-value-network-v2-revision-design.md 的 §8）。构造时给一个真实的决定点
/// （对局、行动方、合法清单）和一个评估器；<see cref="Step"/> 做一次模拟：派生种子克隆 → 树内下行到叶子 →
/// 叶子交评估器（一次调用拿先验和值）→ 回传。没有 rollout：叶子由价值截断，终局用真实结果。
/// <para>树的语义：</para>
/// <para>- 根不预挂子。第一次模拟在根上问网络建子：先验是动作分数的 softmax（logits 已带 −1e9 掩码，这里只对
/// 前 count 个做）。根的子节点按传入的合法清单建（ActionIndex 就是 legal 的下标），每个都对进这个世界的合法清单
/// 里能匹配的动作；对不上的动作没有子、访问数恒 0（「树外动作」）。根建完子之后这一次模拟接着往下选：
/// 每个完成的模拟恰好访问一个根子节点，所以候选访问数的和恒等于根的访问数（对局日志和 proof 钉住这一条）。</para>
/// <para>- 树内下行走 <see cref="Runner.Legal"/>：已展开的节点在「这个世界」的合法清单里能对上的子中按 PUCT 选
/// （Q = 均值，子行动方不是根方取 1 − Q；U = Exploration × Prior × √ln(父访问) / (1 + 子访问)）；同一节点的动作在
/// 新世界里对不上（MatchTask 找不到）时这一次不选它；一个子都选不上就当叶子问网络（不建新子）。</para>
/// <para>- 未展开的节点是叶子：评估器给值（行动方视角；行动方不是根方取 1 − v），建子、标 Expanded、回传。
/// 评估器报了「没见过的卡」而 <see cref="NeuralPolicy.RefuseUnseenCards"/> 开着：值按 0.5 回传并计数
/// （<see cref="RefusedLeaves"/>）。评估器抛异常这一次模拟作废（<see cref="Voided"/>）。</para>
/// <para>- 终局用真实结果（根方视角 1 / 0.5 / 0）。执行动作被引擎拒绝、或克隆失败：这一次模拟作废并计数。
/// 一次模拟至多走 <see cref="MaxDescentSteps"/> 步（防引擎停不下来的截断线，不是深度上限），到了按平局回传。</para>
/// <para>派生种子按尝试次数编号（作废的也占号）：seed × 6364136223846793005 + attempt × 1442695040888963407，
/// 同一个种子和同一模拟数走出同一棵树、选同一个动作——所有数值路径不读墙钟（墙钟只进 <see cref="CloneMs"/>、
/// <see cref="TreeMs"/>、<see cref="EvalMs"/> 三个分相计数）。</para>
/// </summary>
public sealed class Search
{
    /// <summary>一次模拟里至多走这么多步（旧 rollout 的截断线沿用）：只防停不下来，不改变正常路径。</summary>
    public const int MaxDescentSteps = 400;

    private readonly Game _game;
    private readonly IReadOnlyList<PlayerTask> _legal;
    private readonly IEvaluator _evaluator;
    private readonly long _seedBase;
    private readonly int _simulations;
    private readonly int _rootPlayerId;
    private readonly Node _root = new() { ActionIndex = -1 };
    private int _attempts, _completed, _voided, _refusedLeaves;
    private long _cloneMs, _treeMs, _evalMs;

    /// <summary>一次搜索是一个对象。game/player/legal 是真实的决定点；evaluator 供叶子的先验和值。</summary>
    public Search(Game game, Controller player, IReadOnlyList<PlayerTask> legal, IEvaluator evaluator, int seed, int simulations)
    {
        _game = game ?? throw new ArgumentNullException(nameof(game));
        if (player == null) throw new ArgumentNullException(nameof(player));
        if (legal == null || legal.Count == 0)
            throw new InvalidOperationException("the search received an empty legal list");
        _legal = legal;
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
        _seedBase = seed;
        _simulations = Math.Max(1, simulations);
        _rootPlayerId = player.PlayerId;
        _root.ActorId = player.PlayerId;
    }

    /// <summary>PUCT 的探索常数（沿用 1.4；MctsPolicy 把自己的同名读数带进来）。</summary>
    public double Exploration { get; set; } = 1.4;

    /// <summary>完成的模拟数达到 simulations。</summary>
    public bool Done => _completed >= _simulations;

    /// <summary>实际完成的模拟数（作废的不算）。</summary>
    public int Completed => _completed;

    /// <summary>克隆失败或评估失败作废的模拟数。</summary>
    public int Voided => _voided;

    /// <summary>拒答的叶子数（评估器报了「没见过的卡」而拒答开关开着，值按 0.5 回传的那几个）。</summary>
    public int RefusedLeaves => _refusedLeaves;

    /// <summary>克隆的分相耗时（毫秒，墙钟累计）。</summary>
    public long CloneMs => _cloneMs;

    /// <summary>树内下行的分相耗时（毫秒，墙钟累计，不含叶子的评估）。</summary>
    public long TreeMs => _treeMs;

    /// <summary>叶子评估的分相耗时（毫秒，墙钟累计）。</summary>
    public long EvalMs => _evalMs;

    /// <summary>根子节点对传入合法清单的访问数（与 legal 同序；树外动作 0）。</summary>
    public int[] VisitCounts
    {
        get
        {
            var counts = new int[_legal.Count];
            foreach (Node child in _root.Children)
                if (child.ActionIndex >= 0 && child.ActionIndex < counts.Length)
                    counts[child.ActionIndex] = child.Visits;
            return counts;
        }
    }

    /// <summary>访问最多的第一个根子节点（同数取清单靠前的；全 0 或没有产出是 -1）。</summary>
    public int ChosenIndex
    {
        get
        {
            int best = -1, bestVisits = 0;
            foreach (Node child in _root.Children)
            {
                if (child.ActionIndex < 0 || child.ActionIndex >= _legal.Count) continue;
                if (child.Visits > bestVisits) { bestVisits = child.Visits; best = child.ActionIndex; }
            }
            return bestVisits > 0 ? best : -1;
        }
    }

    /// <summary>根的均值（根方视角）；没有产出是 NaN。</summary>
    public float RootValue => _root.Visits > 0 ? (float)(_root.ValueSum / _root.Visits) : float.NaN;

    /// <summary>各根候选的平均价值（与 legal 同序，0 次访问 NaN）。</summary>
    public float[] MeanValues
    {
        get
        {
            var means = new float[_legal.Count];
            Array.Fill(means, float.NaN);
            foreach (Node child in _root.Children)
                if (child.ActionIndex >= 0 && child.ActionIndex < means.Length && child.Visits > 0)
                    means[child.ActionIndex] = (float)(child.ValueSum / child.Visits);
            return means;
        }
    }

    /// <summary>做一次模拟：克隆 → 树内下行到叶子 → 叶子交评估器 → 回传。克隆失败作废并计数。</summary>
    public void Step()
    {
        if (Done) return;
        int simIndex = _attempts++;   // 派生种子按尝试次数编号：作废的也占号，保证可复现
        long cloneStart = Stopwatch.GetTimestamp();
        Game state;
        try
        {
            state = _game.CloneForSimulation(unchecked(_seedBase * 6364136223846793005L + simIndex * 1442695040888963407L));
        }
        catch (Exception)
        {
            _voided++;
            return;
        }
        _cloneMs += Ms(cloneStart);

        // 在副本里找到对应座位的 Controller：动作和观察都要副本自己的实体。
        Controller copyPlayer = state.Player1.PlayerId == _rootPlayerId ? state.Player1 : state.Player2;
        Node node = _root;
        int steps = 0;
        long treeStart = Stopwatch.GetTimestamp();
        long evalBefore = _evalMs;

        while (true)
        {
            if (state.State == State.COMPLETE)
            {
                Backup(node, Terminal(state));
                break;
            }
            List<PlayerTask> moves = Runner.Legal(state);
            if (moves.Count == 0)
            {
                Backup(node, 0.5);   // 死路当平局
                break;
            }
            if (!node.Expanded)
            {
                if (ReferenceEquals(node, _root))
                {
                    // 根不预挂子：第一次模拟在根上问网络建子，建完接着往下选——
                    // 这样每个完成的模拟恰好访问一个根子节点（候选访问和 = 根访问数）。
                    if (!ExpandRoot(state, copyPlayer, moves)) { _voided++; return; }
                    continue;
                }
                if (!Leaf(node, state, moves, expand: true)) { _voided++; return; }
                break;
            }
            Node child = Select(node, moves, out PlayerTask toPlay);
            if (child == null)
            {
                // 这一个世界对不上任何子：当叶子问网络（不建新子）。
                if (!Leaf(node, state, moves, expand: false)) { _voided++; return; }
                break;
            }
            bool acted;
            try { acted = Runner.Act(state, toPlay); }
            catch (Exception) { acted = false; }
            if (!acted) { _voided++; return; }   // 引擎拒绝：这一次模拟作废
            node = child;
            if (++steps >= MaxDescentSteps)
            {
                Backup(node, 0.5);   // 截断防线：按平局回传
                break;
            }
        }
        _treeMs += Math.Max(0, Ms(treeStart) - (_evalMs - evalBefore));
        _completed++;
    }

    /// <summary>根上建子：传入的合法清单（真实的决定点）对进这个世界的合法清单，对得上的按 legal 的下标建子、
    /// 先验对齐 legal（一次评估调用拿先验；根的值不用——这一次模拟接着往下走，值由走到的叶子回传）。
    /// 对不上的动作是「树外动作」，没有子、访问数恒 0。评估抛异常返回 false（这一次模拟作废）。</summary>
    private bool ExpandRoot(Game state, Controller copyPlayer, List<PlayerTask> moves)
    {
        var matched = new List<PlayerTask>(_legal.Count);
        var indexes = new List<int>(_legal.Count);
        for (int i = 0; i < _legal.Count; i++)
        {
            PlayerTask match = MatchTask(moves, _legal[i]);
            if (match == null) continue;
            matched.Add(match);
            indexes.Add(i);
        }
        if (matched.Count == 0)
        {
            // 边缘情况（注释钉住，不改行为）：只有真实决定的合法清单和这个世界的合法清单连一个「同身份」
            // 动作都不共享时才到得了这里（正常流程两份清单来自同一个局面）。这一次模拟照样完成——Step 里
            // Completed++，但没有任何根子被访问，钉住的「候选访问数的和 = 根的访问数」在这条边上开口子
            // （访问和会少 1，proof 若钉住它就会在这响）。之后每次模拟都在根上当叶子问网络（根已 Expanded、
            // 无子，值回传到根），ChosenIndex 读出来是 -1（没有有访问的子），MctsPolicy 于是按
            // "the search produced nothing" 退回合法清单第一项。
            _root.Expanded = true;
            return true;
        }
        long evalStart = Stopwatch.GetTimestamp();
        EvaluatorResult result;
        try
        {
            result = _evaluator.Evaluate(new Observation[] { Observation.Build(state, copyPlayer, matched) })[0];
        }
        catch (Exception)
        {
            return false;
        }
        _evalMs += Ms(evalStart);
        float[] priors = Priors(result.Logits, matched.Count);
        for (int k = 0; k < matched.Count; k++)
            _root.Children.Add(new Node { Parent = _root, Task = matched[k], ActionIndex = indexes[k], ActorId = matched[k].Controller.PlayerId, Prior = priors[k] });
        _root.Expanded = true;
        return true;
    }

    /// <summary>叶子：评估器一次调用拿先验和值；expand 时按这个世界的动作建子、标 Expanded。
    /// 值从行动方视角折成根方视角回传。评估抛异常返回 false（这一次模拟作废）。</summary>
    private bool Leaf(Node node, Game state, List<PlayerTask> moves, bool expand)
    {
        long evalStart = Stopwatch.GetTimestamp();
        EvaluatorResult result;
        try
        {
            Controller actor = moves[0].Controller;
            result = _evaluator.Evaluate(new Observation[] { Observation.Build(state, actor, moves) })[0];
        }
        catch (Exception)
        {
            return false;
        }
        _evalMs += Ms(evalStart);

        float value = result.Value;
        if (result.Unseen != 0 && NeuralPolicy.RefuseUnseenCards)
        {
            value = 0.5f;   // 拒答叶子：按 0.5 回传并计数
            _refusedLeaves++;
        }
        if (moves[0].Controller.PlayerId != _rootPlayerId)
            value = 1f - value;   // 行动方不是根方：零和取反

        if (expand)
        {
            float[] priors = Priors(result.Logits, moves.Count);
            for (int i = 0; i < moves.Count; i++)
                node.Children.Add(new Node { Parent = node, Task = moves[i], ActionIndex = -1, ActorId = moves[i].Controller.PlayerId, Prior = priors[i] });
            node.Expanded = true;
        }
        Backup(node, value);
        return true;
    }

    /// <summary>已展开的节点：在「这个世界」的合法清单里能对上的子中按 PUCT 选。
    /// Q = 均值（子行动方不是根方取 1 − Q），U = Exploration × Prior × √ln(父访问) / (1 + 子访问)；
    /// 同分取清单靠前的。一个都对不上返回 null。</summary>
    private Node Select(Node node, List<PlayerTask> moves, out PlayerTask toPlay)
    {
        double sqrtLog = Math.Sqrt(Math.Log(Math.Max(1, node.Visits)));
        Node best = null;
        PlayerTask bestTask = null;
        double bestScore = double.NegativeInfinity;
        foreach (Node child in node.Children)
        {
            PlayerTask match = MatchTask(moves, child.Task);
            if (match == null) continue;   // 新世界里对不上的动作这一次不选
            double q = child.Visits > 0 ? child.ValueSum / child.Visits : 0.0;
            if (child.ActorId != _rootPlayerId) q = 1.0 - q;
            double u = Exploration * child.Prior * sqrtLog / (1 + child.Visits);
            double score = q + u;
            if (score > bestScore)
            {
                bestScore = score;
                best = child;
                bestTask = match;
            }
        }
        toPlay = bestTask;
        return best;
    }

    /// <summary>终局的真实结果，根方视角（1 / 0.5 / 0）。</summary>
    private double Terminal(Game state)
    {
        bool rootIsP1 = state.Player1.PlayerId == _rootPlayerId;
        if (state.Player1.PlayState == PlayState.WON) return rootIsP1 ? 1.0 : 0.0;
        if (state.Player2.PlayState == PlayState.WON) return rootIsP1 ? 0.0 : 1.0;
        return 0.5;
    }

    /// <summary>回传：沿 Parent 链把根方视角的值累进 ValueSum、Visits++。</summary>
    private static void Backup(Node node, double value)
    {
        for (Node at = node; at != null; at = at.Parent)
        {
            at.Visits++;
            at.ValueSum += value;
        }
    }

    /// <summary>动作分数的 softmax（只对前 count 个；logits 已带 −1e9 掩码，溢出下溢为 0）。
    /// 没有分数或全被掩掉时均匀。分数短于 count（动作被 512 的上限截断）时尾部的先验是 0。</summary>
    private static float[] Priors(float[] logits, int count)
    {
        var priors = new float[count];
        int n = Math.Min(count, logits?.Length ?? 0);
        if (n == 0)
        {
            for (int i = 0; i < count; i++) priors[i] = 1f / count;
            return priors;
        }
        double max = double.NegativeInfinity;
        for (int i = 0; i < n; i++)
            if (logits[i] > max) max = logits[i];
        var weights = new double[n];
        double total = 0;
        for (int i = 0; i < n; i++)
        {
            weights[i] = Math.Exp(logits[i] - max);
            total += weights[i];
        }
        if (!(total > 0) || double.IsNaN(total))
        {
            for (int i = 0; i < count; i++) priors[i] = 1f / count;
            return priors;
        }
        for (int i = 0; i < n; i++)
            priors[i] = (float)(weights[i] / total);
        return priors;
    }

    /// <summary>在一份合法列表里找到与树节点记录的任务「同身份」的动作（同一个世界换个实体清单）。</summary>
    private static PlayerTask MatchTask(IReadOnlyList<PlayerTask> legal, PlayerTask prototype)
    {
        if (prototype == null) return null;
        string key = TaskKey(prototype);
        foreach (var t in legal)
            if (TaskKey(t) == key) return t;
        // 回退：同类型且同源同目标。
        foreach (var t in legal)
        {
            if (t.PlayerTaskType != prototype.PlayerTaskType) continue;
            if (t.Source?.Id != prototype.Source?.Id) continue;
            if (t.Target?.Id != prototype.Target?.Id) continue;
            return t;
        }
        return null;
    }

    private static string TaskKey(PlayerTask task)
    {
        if (task is ChooseTask choose)
            return $"C:{task.Controller.PlayerId}:{task.PlayerTaskType}:{string.Join(',', choose.Choices.OrderBy(x => x))}";
        return $"{task.Controller.PlayerId}:{task.PlayerTaskType}:{task.Source?.Id}:{task.Target?.Id}:{task.Source?.Card?.Id}";
    }

    private static long Ms(long started) => (Stopwatch.GetTimestamp() - started) * 1000L / Stopwatch.Frequency;

    /// <summary>搜索树节点。只存统计与动作描述，不存 Game 引用（Game 在模拟时临时克隆）。
    /// Task 是创建它那个世界的原型动作；ActorId 是做这个动作的玩家（这步做完轮到它再想下一步）；
    /// 根的子节点的 ActionIndex 是传入合法清单的下标（树外动作没有子），别的节点的子都是 -1。</summary>
    private sealed class Node
    {
        public Node Parent;
        public PlayerTask Task;
        public int ActionIndex;
        public int ActorId;
        public readonly List<Node> Children = new();
        public float Prior;
        public int Visits;
        public double ValueSum;
        public bool Expanded;
    }
}
