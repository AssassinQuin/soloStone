using System.Diagnostics;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 基于 Information-set 风格 determinization 的轻量 MCTS 策略（第一版骨架）。
/// <para>
/// 设计目标（与 SoloStone 2.0 路线一致）：
/// 1. 合法动作完全由引擎 <see cref="Runner.Legal"/> 提供，策略不猜规则。
/// 2. 搜索时用 <see cref="Game.CloneForSimulation"/> 得到独立 RNG 的副本，避免污染主对局。
/// 3. 隐藏信息：当前版本只做「浅 determinization」——克隆后不偷看对手手牌内容做决策；
///    模拟中双方都用同一套 roll-out 策略（默认贪心），后续再换成策略网络先验 + 价值网络截断。
/// 4. 输出可记录：访问次数分布可喂给策略网络蒸馏，终局胜负可喂价值网络。
/// </para>
/// <para>
/// 当前限制（刻意保留，避免一开始就假装已经可生产级）：
/// - 默认模拟次数很小（适合冒烟），真正训练前必须测每秒模拟量与内存。
/// - 没有策略先验、没有价值网络截断、没有完整 information-set 合并。
/// - 对手模型固定为贪心（或可注入的 IPolicy），不是历史模型池。
/// </para>
/// </summary>
public sealed class MctsPolicy : IValuePolicy
{
    public string Name => "mcts";

    /// <summary>每次做决定时跑多少次模拟（含扩展后的 rollout）。</summary>
    public int Simulations { get; set; }

    /// <summary>UCT 探索常数。</summary>
    public double Exploration { get; set; } = 1.4;

    /// <summary>单次搜索允许的最大树深度（从根算起的边数）。超过则用 rollout 估。0 表示不限制。</summary>
    public int MaxDepth { get; set; }

    /// <summary>上一次选择时，根节点对各合法动作的访问次数（与传入 legal 同序；非法/未展开为 0）。</summary>
    public int[] LastVisitCounts { get; private set; } = Array.Empty<int>();

    /// <summary>上一次根节点总访问次数。</summary>
    public int LastRootVisits { get; private set; }

    /// <summary>上一次估计的己方胜率（从当前行动方视角）。</summary>
    public float LastValue { get; private set; } = float.NaN;

    /// <summary>上一次搜索里各根候选的平均价值（与传入 legal 同序；0 次访问的位置是 NaN）。对局日志的决定块用它。</summary>
    public float[] LastMeanValues { get; private set; } = Array.Empty<float>();

    /// <summary>上一次选择选中的动作在 legal 里的下标；退回时是 -1。换牌和唯一合法动作也记（它们没有搜索）。</summary>
    public int LastChosen { get; private set; } = -1;

    /// <summary>上一次选择退回 rollout 的原因；没退回是 null。</summary>
    public string LastFallback { get; private set; }

    /// <summary>上一次选择的耗时（毫秒，退回的那次也算）。</summary>
    public double LastMs { get; private set; }

    // 0.6 探针的聚合计数（SeatPolicies 收集实例、Program 汇总打印）：回答「搜索是否真的在跑」。
    /// <summary>真正跑过搜索的决定数（换牌和唯一合法动作不计）。</summary>
    public int Decisions { get; private set; }
    /// <summary>退回 rollout 策略的决定数：克隆失败，或搜索没有产出。</summary>
    public int Fallbacks { get; private set; }
    /// <summary>树选出动作的决定数（有真实的访问分布，不是退化）。</summary>
    public int SearchBuilt { get; private set; }
    /// <summary>各决定的根访问数之和。</summary>
    public long SumRootVisits { get; private set; }
    /// <summary>搜索耗时总和（毫秒）。</summary>
    public long TotalMs { get; private set; }

    private readonly Random _random;
    private readonly IPolicy _rollout;
    private readonly long _seedBase;

    public MctsPolicy(int seed, int simulations = 64, IPolicy rollout = null)
    {
        _seedBase = seed;
        _random = new Random(seed);
        Simulations = Math.Max(1, simulations);
        _rollout = rollout ?? new GreedyPolicy(seed ^ 0x5f3759df);
    }

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        if (legal == null || legal.Count == 0)
            throw new InvalidOperationException("MCTS received an empty legal list");

        // 换牌：第一版不做搜索，全留（与贪心一致），避免在 mulligan 分支上浪费预算。
        if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN)
        {
            PlayerTask keep = legal.OfType<ChooseTask>().OrderByDescending(t => t.Choices.Count).First();
            LastVisitCounts = new int[legal.Count];
            LastMeanValues = new float[legal.Count];
            Array.Fill(LastMeanValues, float.NaN);
            LastRootVisits = 0;
            LastValue = float.NaN;
            LastChosen = IndexOf(legal, keep);
            LastFallback = null;
            LastMs = 0;
            return keep;
        }

        if (legal.Count == 1)
        {
            LastVisitCounts = new[] { 1 };
            LastMeanValues = new float[] { float.NaN };
            LastRootVisits = 1;
            LastValue = float.NaN;
            LastChosen = 0;
            LastFallback = null;
            LastMs = 0;
            return legal[0];
        }

        Decisions++;
        LastFallback = null;
        long started = Stopwatch.GetTimestamp();
        double ElapsedMs() => (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;

        int rootPlayerId = player.PlayerId;
        var root = new SearchNode(null, null, -1);
        // 预先把根动作挂上，保证 LastVisitCounts 与 legal 对齐。
        for (int i = 0; i < legal.Count; i++)
            root.Children.Add(new SearchNode(root, legal[i], i));

        for (int sim = 0; sim < Simulations; sim++)
        {
            // 每次模拟用独立 derived seed，保证 determinization 可复现且不共享 RNG 状态。
            long derived = unchecked(_seedBase * 6364136223846793005L + sim * 1442695040888963407L);
            Game copy;
            try
            {
                copy = game.CloneForSimulation(derived);
            }
            catch (Exception)
            {
                // 克隆失败时退回贪心，并记一次（不让整局崩）。
                TotalMs += (long)ElapsedMs();
                LastMs = ElapsedMs();
                return Fallback(game, player, legal, "game clone failed");
            }

            // 在副本里找到对应座位的 Controller。
            Controller copyPlayer = copy.Player1.PlayerId == rootPlayerId ? copy.Player1 : copy.Player2;

            // 选择 + 扩展 + 模拟
            var path = new List<SearchNode> { root };
            SearchNode node = root;
            Game state = copy;
            int depth = 0;
            bool expanded = false;

            while (state.State != State.COMPLETE)
            {
                var moves = Runner.Legal(state);
                if (moves.Count == 0) break;

                // 若当前节点还没挂子，或尚未完全展开，则扩展一步。
                if (node.Children.Count == 0)
                {
                    for (int i = 0; i < moves.Count; i++)
                        node.Children.Add(new SearchNode(node, moves[i], i));
                }

                SearchNode child = SelectChild(node, rootPlayerId, state);
                if (child == null) break;

                // 在副本上执行该动作（用动作在 legal 列表中的身份描述去匹配，避免引用不相等）。
                PlayerTask toPlay = MatchTask(moves, child.Task);
                if (toPlay == null || !Runner.Act(state, toPlay))
                    break;

                path.Add(child);
                node = child;
                depth++;
                expanded = true;

                if (MaxDepth > 0 && depth >= MaxDepth)
                    break;

                // 第一次扩展后，对剩余用 rollout，不再继续树搜索（经典 MCTS 的「expand one + rollout」）。
                if (expanded && node.Visits == 0)
                    break;
            }

            double reward = Rollout(state, rootPlayerId);
            for (int i = path.Count - 1; i >= 0; i--)
                path[i].Backup(reward);
        }

        // 选访问最多的根子节点（也可改成平均价值最高）。
        SearchNode best = null;
        int bestVisits = -1;
        LastVisitCounts = new int[legal.Count];
        foreach (var child in root.Children)
        {
            if (child.ActionIndex >= 0 && child.ActionIndex < LastVisitCounts.Length)
                LastVisitCounts[child.ActionIndex] = child.Visits;
            if (child.Visits > bestVisits)
            {
                bestVisits = child.Visits;
                best = child;
            }
        }

        LastRootVisits = root.Visits;
        LastValue = root.Visits > 0 ? (float)(root.TotalValue / root.Visits) : float.NaN;
        SumRootVisits += root.Visits;
        var means = new float[legal.Count];
        Array.Fill(means, float.NaN);
        foreach (var child in root.Children)
            if (child.ActionIndex >= 0 && child.ActionIndex < legal.Count && child.Visits > 0)
                means[child.ActionIndex] = (float)(child.TotalValue / child.Visits);
        LastMeanValues = means;

        if (best == null || bestVisits <= 0)
        {
            // 搜索没有产出（没有任何根子被访问——多半是克隆里根动作一个都没匹配上）：
            // 显性退回并计数，不让「合法动作表第一个」冒充搜索结果。
            TotalMs += (long)ElapsedMs();
            LastMs = ElapsedMs();
            return Fallback(game, player, legal, "the tree visited no root action");
        }
        SearchBuilt++;

        // 返回主对局 legal 列表里的同一下标动作（副本里的 Task 引用不能直接用）。
        int idx = best.ActionIndex;
        if (idx < 0 || idx >= legal.Count)
        {
            TotalMs += (long)ElapsedMs();
            LastMs = ElapsedMs();
            return Fallback(game, player, legal, "the tree's pick is outside the legal list");
        }
        LastChosen = idx;
        TotalMs += (long)ElapsedMs();
        LastMs = ElapsedMs();
        return legal[idx];
    }

    private PlayerTask Fallback(Game game, Controller player, IReadOnlyList<PlayerTask> legal, string reason)
    {
        Fallbacks++;
        LastFallback = reason;
        LastChosen = -1;
        return _rollout.Choose(game, player, legal);
    }

    /// <summary>动作在合法清单里的下标（IReadOnlyList 没有 IndexOf；树返回动作时靠它对回 legal）。</summary>
    private static int IndexOf(IReadOnlyList<PlayerTask> legal, PlayerTask task)
    {
        for (int i = 0; i < legal.Count; i++)
            if (ReferenceEquals(legal[i], task)) return i;
        return -1;
    }

    private SearchNode SelectChild(SearchNode node, int rootPlayerId, Game state)
    {
        // 未访问的子节点优先（扩展）。
        SearchNode unvisited = null;
        foreach (var c in node.Children)
        {
            if (c.Visits == 0)
            {
                unvisited = c;
                break;
            }
        }
        if (unvisited != null) return unvisited;

        // 标准 UCT。视角始终是根行动方。
        double logParent = Math.Log(Math.Max(1, node.Visits));
        SearchNode best = null;
        double bestScore = double.NegativeInfinity;
        foreach (var c in node.Children)
        {
            double exploit = c.TotalValue / c.Visits;
            // 若当前轮到的不是根方，价值要从根方视角取反（零和近似）。
            Controller actor = Runner.Legal(state).FirstOrDefault()?.Controller;
            if (actor != null && actor.PlayerId != rootPlayerId)
                exploit = 1.0 - exploit;

            double explore = Exploration * Math.Sqrt(logParent / c.Visits);
            double score = exploit + explore;
            if (score > bestScore)
            {
                bestScore = score;
                best = c;
            }
        }
        return best;
    }

    /// <summary>从当前副本状态用 rollout 策略打到终局，返回根方胜率（1/0.5/0）。</summary>
    private double Rollout(Game state, int rootPlayerId)
    {
        int steps = 0;
        const int maxRolloutSteps = 400;
        while (state.State != State.COMPLETE && steps < maxRolloutSteps)
        {
            var legal = Runner.Legal(state);
            if (legal.Count == 0) break;
            Controller actor = legal[0].Controller;
            PlayerTask task = _rollout.Choose(state, actor, legal);
            if (task == null || !legal.Contains(task))
                task = legal[_random.Next(legal.Count)];
            if (!Runner.Act(state, task)) break;
            steps++;
        }

        if (state.State != State.COMPLETE)
            return 0.5; // 截断当平局

        if (state.Player1.PlayState == PlayState.TIED || state.Player2.PlayState == PlayState.TIED)
            return 0.5;

        bool p1Won = state.Player1.PlayState == PlayState.WON;
        bool rootIsP1 = state.Player1.PlayerId == rootPlayerId;
        if (p1Won) return rootIsP1 ? 1.0 : 0.0;
        if (state.Player2.PlayState == PlayState.WON) return rootIsP1 ? 0.0 : 1.0;
        return 0.5;
    }

    /// <summary>在副本合法列表里找到与树节点记录的任务「同身份」的动作。</summary>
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

    /// <summary>搜索树节点。只存统计与动作描述，不存 Game 引用（Game 在模拟时临时克隆）。</summary>
    private sealed class SearchNode
    {
        public SearchNode Parent { get; }
        public PlayerTask Task { get; }
        public int ActionIndex { get; }
        public int Visits;
        public double TotalValue;
        public List<SearchNode> Children { get; } = new();

        public SearchNode(SearchNode parent, PlayerTask task, int actionIndex)
        {
            Parent = parent;
            Task = task;
            ActionIndex = actionIndex;
        }

        public void Backup(double value)
        {
            Visits++;
            TotalValue += value;
        }
    }
}
