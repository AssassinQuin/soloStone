using System;
using System.Collections.Generic;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>模拟器的断言（设计文档第 3 节的不变值④⑤⑬⑭）。<see cref="Check"/> 由 --check 打开；开着时每一步都查，关着时只有一次字段读。</summary>
public static class LeagueInvariants
{
    public static bool Check { get; set; }

    /// <summary>引擎的两个座位号固定是 1 和 2（Controller.PlayerId）；变了的话所有用 Other 换座的算术都不成立。</summary>
    public static void Seats(Game game)
    {
        if (!Check) return;
        if (game.Player1.PlayerId != 1 || game.Player2.PlayerId != 2)
            throw new InvalidOperationException(
                $"seat numbers changed: Player1.PlayerId={game.Player1.PlayerId}, Player2.PlayerId={game.Player2.PlayerId} (expected 1 and 2)");
    }

    /// <summary>另一边的座位号：座位号是 1 或 2（Controller.PlayerId 和回放记录里的 number）。</summary>
    public static int Other(int seat)
    {
        if (seat != 1 && seat != 2) throw new ArgumentOutOfRangeException(nameof(seat), seat, "seat must be 1 or 2");
        return 3 - seat;
    }

    /// <summary>样本的答案下标指回合法清单里策略交回来的那一个任务（同一批实例）。</summary>
    public static void AnswerPointsAtTask(IReadOnlyList<PlayerTask> legal, PlayerTask task, int index)
    {
        if (!Check) return;
        if (index < 0 || index >= legal.Count || !ReferenceEquals(legal[index], task))
            throw new InvalidOperationException($"sample answer {index} does not point at the chosen task (legal count {legal.Count})");
    }
}
