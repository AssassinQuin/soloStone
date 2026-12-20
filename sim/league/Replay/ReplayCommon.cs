using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using System.Reflection;
using System.Text.RegularExpressions;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

internal static class ReplayCommon
{
    // 引擎自己写的记录（RecordedGame）：开局重演得出来，第一步之前的状态差了就是对不上，不照记录补隐藏信息。
    internal static bool IsEngineRecord(ReplayRecord record) => record.Source is { Session: "solostone" };

    internal static bool HasPendingChoice(Game game) =>
        game.Resolution.HasSuspendedEffect
        || game.Player1.Choice != null && game.Player1.Choice.ChoiceType != ChoiceType.MULLIGAN
        || game.Player2.Choice != null && game.Player2.Choice.ChoiceType != ChoiceType.MULLIGAN;

    // 一份记录里只记一次的发现（克隆上试重做时 report 为 null，不记）。
    internal static void NoteOnce(ReplayReport report, string key, string text)
    {
        if (report == null || !report.Noted.Add(key)) return;
        report.Notes.Add(text);
    }

    internal static Dictionary<string, int> Multiset(IEnumerable<string> ids)
    {
        var counts = new Dictionary<string, int>();
        foreach (string id in ids) counts[id] = counts.GetValueOrDefault(id) + 1;
        return counts;
    }

    internal static Dictionary<int?, int> Multiset(IEnumerable<int?> values)
    {
        var counts = new Dictionary<int?, int>();
        foreach (int? value in values) counts[value] = counts.GetValueOrDefault(value) + 1;
        return counts;
    }

    // 这一步的目标是行动方自己手里的一张牌：真实对局在打出时就指它（「选一张手牌弃掉」这类战吼）。
    internal static bool TargetsOwnHand(StepInfo step) => step.Target?.Zone == "HAND" && step.Target.Player == step.Actor;

    internal static Controller Player(Game game, int number) => number == 1 ? game.Player1 : game.Player2;

    internal static int NumberOf(Game game, Controller player) => player == game.Player1 ? 1 : 2;
}

internal sealed class Snapshot
{
    internal int StepIndex;    // 快照属于“这一步开始之前”
    internal Game Game;
}
