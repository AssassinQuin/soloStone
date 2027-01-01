// 战术题的裸模型与搜索入口，回退原因随每题结果写到运行日志。
using System.Diagnostics;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

using SabberStoneCore.Model.Entities;

namespace LeagueSim;

/// <summary>两种方式共用的旗子：模型文件、搜索的模拟数、要不要按墙钟停、世界采样走哪条。</summary>
public sealed class BankOptions
{
    public string Model;
    /// <summary>等时搜索的模拟数（缺省 64，和模拟器一致）：按数停是确定性的，同一题同一种子同一结果。</summary>
    public int SearchSimulations = 64;
    /// <summary>开了就按墙钟停：把题的 time_budget_ms 当预算驱动 Search，模拟数只作上限。结果随机器快慢变，不进可复跑的口径。</summary>
    public bool SearchByTime;
    public int SearchMaxSimulations = 100000;
    /// <summary>搜索抽世界只用公开牌池（模拟器的缺省）；关掉就在重演重建的暗牌上直接搜。</summary>
    public bool StrictPool = true;
    public int WaveSize = 32;
    internal bool TieByValue;
    internal bool Audit;
}

/// <summary>一次决定：选中的动作、是不是回了退、耗时。</summary>
public sealed class BankChoice
{
    public PlayerTask Task;
    public bool Fallback;
    public double ElapsedMs;
    public string FallbackReason;
    /// <summary>搜索遇到的拒答叶数，即使其余模拟足以选出动作也保留。</summary>
    public int RefusedLeaves;
    internal BankRoot Root;
}

// 同一候选键含目标座位、区域和位置，能区分同名随从。未访问的边没有价值估计。
internal sealed record BankEdge(string Key, int Visits, double? Mean, float Prior, bool Refused);
internal sealed record BankRoot(int Attempts, int Completed, int Refused, int Voided, int DeadEnds, int Truncated,
    bool RootUnseen, bool RootPruned, int AlreadyRefusedAtRoot, BankEdge[] Edges)
{
    internal static BankRoot Capture(Search tree, IReadOnlyList<PlayerTask> legal, Game game) =>
        new(tree.Attempts, tree.Completed, tree.RefusedSlots, tree.Voided, tree.DeadEnds, tree.Truncated,
            tree.RootUnseen, tree.RootPruned, tree.AlreadyRefusedAtRoot,
            tree.RootChildren.Select(edge => new BankEdge(Runner.Key(legal[edge.ActionIndex], game), edge.Visits,
                edge.Visits > 0 ? edge.ValueSum / edge.Visits : null, edge.Prior, edge.Refused)).ToArray());

    public bool Tied
    {
        get
        {
            int top = MaxVisits;
            return top > 0 && Edges.Count(e => e.Visits == top) > 1;
        }
    }
    public int MaxVisits => Edges.Select(e => e.Visits).DefaultIfEmpty().Max();
}

/// <summary>两种方式的决定：裸模型是 NeuralPolicy 原样（一次推理取最高分），等时搜索是 MctsPolicy 原样；换牌题两种方式都走换牌头（搜索不搜换牌）。</summary>
public static class BankMethods
{
    /// <summary>方式名。</summary>
    public static readonly string[] All = { "model", "search" };

    // 合法清单要在做决定的那一局上列（任务持有那一局的实体）；换牌只要行动方自己的留牌选项。
    private static List<PlayerTask> LegalOn(BankPosition position, Game game) =>
        position.Mulligan ? BankLegal.Mulligan(BankState.Player(game, position.Actor)) : Runner.Legal(game);

    /// <summary>裸模型：四种拒答（未见卡、只有价值头、换牌合不成、没有可答的动作）照 NeuralPolicy 的口径记回退。</summary>
    public static BankChoice Model(NeuralPolicy policy, BankPosition position, Game game)
    {
        var watch = Stopwatch.StartNew();
        Controller actor = BankState.Player(game, position.Actor);
        var legal = LegalOn(position, game);
        PlayerTask task = policy.Choose(game, actor, legal);
        return new BankChoice
        {
            Task = task, Fallback = policy.LastWasFallback, ElapsedMs = watch.Elapsed.TotalMilliseconds,
            FallbackReason = policy.LastWasFallback ? policy.LastFallbackKind.ToString() : null,
        };
    }

    /// <summary>等时搜索：按数停走 MctsPolicy（回退口径也是它的）；--search-by-time 直接驱动 Search，墙钟到预算就停。</summary>
    public static BankChoice Search(IEvaluator evaluator, BankPosition position, Game game, int seed, BankOptions options)
    {
        Controller actor = BankState.Player(game, position.Actor);
        var legal = LegalOn(position, game);
        if (position.Mulligan || !options.SearchByTime)
        {
            BankRoot root = null;
            var mcts = new MctsPolicy(evaluator, seed, position.Mulligan ? 1 : options.SearchSimulations)
            {
                StrictPool = options.StrictPool, WaveSize = options.WaveSize, TieByValue = options.TieByValue,
                InspectRoot = options.Audit ? (tree, actions) => root = BankRoot.Capture(tree, actions, game) : null,
            };
            PlayerTask task = mcts.Choose(game, actor, legal);
            return new BankChoice { Task = task, Fallback = mcts.LastFallback != null, ElapsedMs = mcts.LastMs,
                FallbackReason = mcts.LastFallback, RefusedLeaves = mcts.RefusedLeaves, Root = root };
        }
        var watch = Stopwatch.StartNew();
        int budget = position.Item.TimeBudgetMs;
        var search = new Search(game, actor, legal, evaluator, seed, options.SearchMaxSimulations, null, options.StrictPool)
        {
            WaveSize = options.WaveSize, PickTempMoveIndex = 0, TieByValue = options.TieByValue,
        };
        RunTimed(search, () => watch.Elapsed.TotalMilliseconds < budget);
        int chosen = search.ChosenIndex;
        double elapsed = watch.Elapsed.TotalMilliseconds;
        var snapshot = options.Audit ? BankRoot.Capture(search, legal, game) : null;
        if (search.Completed == 0 || chosen < 0 || chosen >= legal.Count)
            return new BankChoice
            {
                Task = legal[0], Fallback = true, ElapsedMs = elapsed, RefusedLeaves = search.RefusedLeaves, Root = snapshot,
                FallbackReason = search.Completed == 0 ? $"no completed simulation ({search.RefusedLeaves} refused, {search.VoidBreakdown})" : "the search produced nothing",
            };
        return new BankChoice { Task = legal[chosen], ElapsedMs = elapsed, RefusedLeaves = search.RefusedLeaves, Root = snapshot };
    }

    /// <summary>每波模拟前检查剩余时间，已开始的一波结算后再停。</summary>
    internal static void RunTimed(Search search, Func<bool> hasTime)
    {
        while (!search.Done && hasTime()) search.Step();
    }

    /// <summary>按键选动作（proof 和 --fill-legal 的路线核实用）：键不在合法清单里返回 null。</summary>
    public static BankChoice ByKey(BankPosition position, Game game, string key)
    {
        var legal = LegalOn(position, game);
        var task = legal.FirstOrDefault(option => Runner.Key(option, game) == key);
        return task == null ? null : new BankChoice { Task = task, ElapsedMs = 0 };
    }
}
