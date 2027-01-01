// 重演器在输出报告前核对文件、步号和整行差异。同一步多出一个字段时保留整行，避免漏报。
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace LeagueSim;

internal static class ReplayExemptions
{
    private sealed record Entry(string File, int Step, string Line, string Reason);

    private static readonly List<Entry> Entries = new();

    /// <summary>装载清单。缺文件按空清单走；显式给了路径而文件不在就报错（点名豁免的配置坏了要响）。</summary>
    public static void Load(string explicitPath)
    {
        Entries.Clear();
        var path = explicitPath;
        if (path == null)
        {
            const string defaultPath = "data/replay-exemptions.json";
            if (!File.Exists(defaultPath)) return;
            path = defaultPath;
        }
        else if (!File.Exists(path))
        {
            throw new FileNotFoundException("replay exemptions file not found: " + path);
        }
        var doc = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(path));
        foreach (var item in doc.EnumerateArray())
        {
            string file = item.GetProperty("file").GetString();
            string reason = item.GetProperty("reason").GetString();
            // 旧清单的 contains 仍可读，但片段不会匹配整行。
            string line = (item.TryGetProperty("line", out var full) ? full : item.GetProperty("contains")).GetString();
            if (!item.TryGetProperty("step", out var step) || step.ValueKind != JsonValueKind.Number
                || !step.TryGetInt32(out int number) || number < 1 || string.IsNullOrWhiteSpace(file)
                || string.IsNullOrWhiteSpace(reason) || string.IsNullOrWhiteSpace(line))
                throw new InvalidDataException($"Invalid replay exemption for {file} in {path}");
            Entries.Add(new Entry(file, number, line, reason));
        }
    }

    /// <summary>单列记录侧豁免，再按未豁免的第一处差异计算匹配前缀。</summary>
    public static void Apply(ReplayReport report, string file, ReplayRecord record)
    {
        if (Entries.Count == 0 || report.Mismatches.Count == 0) return;
        var hit = Entries.Where(e => e.File == file).ToList();
        if (hit.Count == 0) return;
        for (int i = report.Mismatches.Count - 1; i >= 0; i--)
        {
            string line = report.Mismatches[i];
            var step = ParseLeadingStep(line);
            var entry = hit.FirstOrDefault(e => e.Step == step && line == e.Line);
            if (entry == null) continue;
            report.Mismatches.RemoveAt(i);
            report.Exempted.Add($"{line} [{entry.Reason}]");
        }
        if (report.Exempted.Count == 0 || report.OpeningFailure != null) return;
        if (report.Mismatches.Count == 0)
        {
            report.FirstMismatchStep = -1;
            report.FirstMismatchTurn = 0;
            report.StepsMatched = report.StepsCompared;
            return;
        }
        // ReplayDriver 把终态和胜者差异排在全部步骤之后，索引均为记录步数。
        int? first = ParseLeadingStep(report.Mismatches[0]);
        report.Stage = first.HasValue ? "step" : "final";
        report.FirstMismatchStep = report.StepsMatched = first - 1 ?? report.RecordedSteps;
        report.FirstMismatchTurn = first.HasValue ? record.Steps[first.Value - 1].Turn : record.Final.Turn;
    }

    private static int? ParseLeadingStep(string line)
    {
        if (!line.StartsWith("step ", System.StringComparison.Ordinal)) return null;
        int end = line.IndexOf(' ', 5);
        return int.TryParse(end < 0 ? line[5..] : line[5..end], out var n) ? n : null;
    }
}
