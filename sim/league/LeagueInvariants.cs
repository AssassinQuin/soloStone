using System;
using System.Collections.Generic;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>模拟器的断言（设计文档第 3 节的不变值④⑤⑬⑭）。<see cref="Check"/> 由 --check 打开；开着时每一步都查，关着时只有一次字段读。</summary>
public static class LeagueInvariants
{
    public static bool Check { get; set; }

    /// <summary>样本的答案下标指回合法清单里策略交回来的那一个任务（同一批实例）。</summary>
    public static void AnswerPointsAtTask(IReadOnlyList<PlayerTask> legal, PlayerTask task, int index)
    {
        if (!Check) return;
        if (index < 0 || index >= legal.Count || !ReferenceEquals(legal[index], task))
            throw new InvalidOperationException($"sample answer {index} does not point at the chosen task (legal count {legal.Count})");
    }
}
