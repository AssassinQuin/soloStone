using System;
using System.Collections.Generic;
using System.Reflection;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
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

    // 引擎只把费用下限放在 internal 的 Playable.CostFloor 上（CostRules.AtLeast 同样是 internal，
    // InternalsVisibleTo 只给了 LeagueProof），模拟器这边按属性名读同一个值，不重新算一遍光环。
    private static readonly PropertyInfo CostFloorProperty =
        typeof(Playable).GetProperty("CostFloor", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingMemberException(nameof(Playable), "CostFloor");

    /// <summary>一张手牌此刻的费用下限（锋鳞这类「卡牌不能少于 (N)」光环挂上来的 FLOOR 运算符；没有是 0）。
    /// 不是 Playable 的手牌实体（附魔）没有费用管理器，下限就是 0。</summary>
    public static int HandCostFloor(IPlayable card)
        => card is Playable playable ? (int)CostFloorProperty.GetValue(playable) : 0;

    /// <summary>⑬：手牌的实际费用（调用方传 <c>card.Cost</c>，不是定义上的 <c>card.Card.Cost</c>）不能低于 0，
    /// 也不能低于费用下限；合格返回 null，违例返回英文问题描述（单独抽出来，proof 直接喂违例值）。</summary>
    public static string HandCostProblem(string who, IPlayable card, int cost, int floor)
    {
        if (cost < 0)
            return $"{who}'s hand {card.Card.Id}#{card.Id} costs {cost}, below zero";
        if (cost < floor)
            return $"{who}'s hand {card.Card.Id}#{card.Id} costs {cost}, below the floor {floor}";
        return null;
    }
}
