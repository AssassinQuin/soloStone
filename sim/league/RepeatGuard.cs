using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// NeuralPolicy 和 MctsPolicy/Search 共用的防空转护栏（2026-12-17 价值网络 V2 设计 §8：mcts 走和 NeuralPolicy 同一条规则）。
/// <para>学来的策略没有「该停了」这一步：第一代网络自己打的时候（2026-12-14）4,106 局里 401 局一个回合超过 300 个动作，
/// 最后一步都是激活恩佐斯或者在它的选择里挑。于是一条回合内的上限：同一种动作（<see cref="Runner.Key"/> 认——
/// 同一种类、同一张牌、同一个目标，是一个选择的话再加上选的是哪几张）一个回合里至多挑 limit 次，过了就不进给它的清单；
/// 剩下的一个不剩时（挂着的选择只剩这几个选项）照原样给，不然决定答不出来。和贪心策略的
/// 「打出去又回到手里的牌最多打几次」是同一条规则：策略要有防空转的护栏。</para>
/// <para>计数表归调用方所有（NeuralPolicy、MctsPolicy 各一份）：game 或回合变了调用方先清表，再用 <see cref="Filter"/>
/// 过滤合法清单，做完一个决定用 <see cref="Count"/> 记一笔。上限的数字也由调用方定
/// （NeuralPolicy 的 <see cref="NeuralPolicy.RepeatLimit"/>，mcts 用同一个值——这里只收数字，不定义它）。</para>
/// </summary>
public static class RepeatGuard
{
    /// <summary>这一回合同一种动作（<see cref="Runner.Key"/> 认）挑满 <paramref name="limit"/> 次的先拿走；一个不剩时照原样给。
    /// <para><paramref name="counts"/> 是调用方按回合保存的计数表；game/turn 变了调用方先清。
    /// <paramref name="dropped"/> 带回这次有没有真拿走动作——只有返回的清单比 legal 短才是 true：
    /// 没有超限的动作、或者超限的把清单拿空了（这两种都照原样给），都是 false。调用方拿它计「护栏起作用」的
    /// 决定数（NeuralPolicy 的 Guarded/AllGuarded）。</para></summary>
    public static IReadOnlyList<PlayerTask> Filter(Game game, IReadOnlyList<PlayerTask> legal,
        Dictionary<string, int> counts, int limit, out bool dropped)
    {
        var kept = new List<PlayerTask>(legal.Count);
        bool over = false;
        foreach (PlayerTask task in legal)
        {
            if (counts.TryGetValue(Runner.Key(task, game), out int count) && count >= limit) over = true;
            else kept.Add(task);
        }
        if (!over || kept.Count == 0) { dropped = false; return legal; }
        dropped = true;
        return kept;
    }

    /// <summary>做完一个决定记一笔（同一回合内）：调用方只在计数表所属的那个回合里调它——表是按回合保存、
    /// 回合变了调用方先清的，所以这里不查回合（老 NeuralPolicy.Count 的回合门成了调用方的责任）。</summary>
    public static void Count(Game game, PlayerTask task, Dictionary<string, int> counts)
    {
        string key = Runner.Key(task, game);
        counts.TryGetValue(key, out int count);
        counts[key] = count + 1;
    }
}
