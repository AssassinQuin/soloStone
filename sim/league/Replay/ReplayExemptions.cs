// 重演差异的记录侧豁免清单：log 生成的记录里有些状态客户端根本没写全（对照盲区、未揭晓的来源卡、
// 标签串扰），引擎怎么修都对不上。这类差异按 data/replay-exemptions.json 点名豁免——清单条目要
// （记录文件名，步号，行内片段）三项全中才算，片段锁死字段：引擎真差异改了行文本就豁免失效、重新大声报。
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace LeagueSim;

internal static class ReplayExemptions
{
    public sealed record Entry(string File, int? Step, string Contains, string Reason);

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
            Entries.Add(new Entry(
                item.GetProperty("file").GetString()!,
                item.TryGetProperty("step", out var step) && step.ValueKind == JsonValueKind.Number ? step.GetInt32() : null,
                item.GetProperty("contains").GetString()!,
                item.GetProperty("reason").GetString()!));
        }
    }

    /// <summary>把命中的差异行从 Mismatches 挪进 Exempted；一行不剩时按全对齐算（FirstMismatchStep 归位）。</summary>
    public static void Apply(ReplayReport report, string file)
    {
        if (Entries.Count == 0 || report.Mismatches.Count == 0) return;
        var hit = Entries.Where(e => e.File == file).ToList();
        if (hit.Count == 0) return;
        for (int i = report.Mismatches.Count - 1; i >= 0; i--)
        {
            string line = report.Mismatches[i];
            var step = ParseLeadingStep(line);
            var entry = hit.FirstOrDefault(e =>
                (e.Step == null || e.Step == step) && line.Contains(e.Contains));
            if (entry == null) continue;
            report.Mismatches.RemoveAt(i);
            report.Exempted.Add($"{line} [{entry.Reason}]");
        }
        if (report.Mismatches.Count == 0 && report.Exempted.Count > 0)
            report.FirstMismatchStep = -1;
    }

    private static int? ParseLeadingStep(string line)
    {
        if (!line.StartsWith("step ")) return null;
        int end = line.IndexOf(' ', 5);
        return int.TryParse(end < 0 ? line[5..] : line[5..end], out var n) ? n : null;
    }
}
