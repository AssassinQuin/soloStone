using System;
using System.IO;
using System.Linq;
using System.Text.Json;

// 旧式登记（LeagueCards.cs 的 register 行，2026-12-12 之前的标准）的指纹基线闸：这些卡没有
// [LeagueCard] 的 Version 钉，卡表一变没人知道——2026-12-20 的 TID_714 那类「行漂了、proof 还
// 钉着旧值」就是它。基线 facts/league/legacy-fingerprints.json 由
// tools/league/cardgen/legacy_fp.py 生成（全部转标准单卡文件是 C2 生成器的活，另批做）；
// 这条 proof 只比对：行了但基线没有（新登记忘了重算）、基线有但行变了（卡表漂移，行为要复核）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LegacyFingerprintsProof
{
    [GroupProof("legacy-fingerprints")]
    internal static void Run()
    {
        var root = FindRepoRoot();
        var baseline = JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(root, "facts", "league", "legacy-fingerprints.json")));
        var wild = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "facts", "league", "wild.json")));
        var rows = new System.Collections.Generic.Dictionary<string, string>();
        foreach (var card in wild.RootElement.GetProperty("overlay").GetProperty("cards").EnumerateArray())
        {
            var id = card.GetProperty("id").GetString();
            if (card.TryGetProperty("fp", out var fp) && baseline.ContainsKey(id))
                rows[id] = fp.GetString();
        }

        var drifted = baseline.Where(kv => rows.TryGetValue(kv.Key, out var fp) && fp != kv.Value).ToList();
        var missing = baseline.Keys.Where(id => !rows.ContainsKey(id)).ToList();
        var unregistered = rows.Keys.Where(id => !baseline.ContainsKey(id)).ToList();
        Check(drifted.Count == 0,
            "no legacy registration's fingerprint drifted: " + string.Join("; ",
                drifted.Select(kv => $"{kv.Key}: {kv.Value} -> {rows[kv.Key]} (the card table changed, review the behaviour)")));
        Check(missing.Count == 0, "every baselined id still has a row: " + string.Join(", ", missing));
        Check(unregistered.Count == 0,
            "no new register id is missing from the baseline (rerun cardgen/legacy_fp.py): " + string.Join(", ", unregistered));
        Console.WriteLine($"PASS legacy fingerprints: {baseline.Count} old-style registrations pinned to their card-table rows");
    }

    private static string FindRepoRoot()
    {
        var dir = Directory.GetCurrentDirectory();
        while (dir != null && !File.Exists(Path.Combine(dir, "facts", "league", "wild.json")))
            dir = Directory.GetParent(dir)?.FullName;
        return dir ?? Directory.GetCurrentDirectory();
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
}
