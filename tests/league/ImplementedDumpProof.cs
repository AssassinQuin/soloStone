using System;
using System.IO;
using System.Linq;
using System.Text;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// 实现集单一权威（审计项⑧）：「引擎已实现卡」的唯一口径是运行时的 Card.Implemented，本证明把
// Data.Cards 全表落 TSV（SOLOSTONE_DUMP_IMPLEMENTED 指向的路径，Python 侧 defshape/coverage 消费）。
// implemented 列严格二值（Implemented?1:0），不引入任何近似分级；不设环境变量时只跑断言。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ImplementedDumpProof
{
    [GroupProof("implemented-dump")]
    internal static void Run()
    {
        Card[] cards = Cards.All.OrderBy(card => card.Id, StringComparer.Ordinal).ToArray();
        Proof.Check(cards.Length > 0, "the engine card table is loaded");
        Console.WriteLine($"implemented-dump: {cards.Length} cards in the engine table, {cards.Count(card => card.Implemented)} implemented");

        // League 注册卡全 Implemented：登记发生在行为文件里（[LeagueCard].Apply），登记即已实现——
        // 从这个事实推导断言，不硬编张数。口径照 league-versions：校正卡读校正后的定义。
        Proof.Check(EffectModules.LeagueVersions.Count > 0,
            "the league card registry is built: " + EffectModules.LeagueVersions.Count + " card files registered");
        var notImplemented = EffectModules.LeagueVersions
            .Select(entry => LeagueFacts.TryGetCorrected(entry.Id, out Card corrected) ? corrected : Cards.FromId(entry.Id))
            .Where(card => !card.Implemented)
            .Select(card => card.Id).Distinct().ToList();
        Proof.Check(notImplemented.Count == 0,
            notImplemented.Count + " league-registered cards are not Implemented: " + string.Join(", ", notImplemented));

        // 引擎还实现了 League 注册面之外的卡（上游基础面，如 CS2_120/CS2_029 这批场景牌）：
        // dump 覆盖面必须装得下两边，只装注册表是错的。
        int implemented = cards.Count(card => card.Implemented);
        int league = EffectModules.LeagueVersions
            .Select(entry => entry.Id).Distinct()
            .Count(id => (LeagueFacts.TryGetCorrected(id, out Card corrected) ? corrected : Cards.FromId(id)).Implemented);
        Proof.Check(implemented > league,
            $"the dump holds {implemented} implemented cards, no more than the league registry's {league}");

        string path = Environment.GetEnvironmentVariable("SOLOSTONE_DUMP_IMPLEMENTED");
        if (!string.IsNullOrEmpty(path))
            Dump(cards, path);
    }

    // 全表 TSV：id\timplemented\tset\ttype\tcollectible。实现判定只有 1/0 两值（审计项⑧：不许近似中间态）。
    private static void Dump(Card[] cards, string path)
    {
        string full = Path.IsPathRooted(path) ? path : Path.Combine(Repo(), path);
        string? directory = Path.GetDirectoryName(Path.GetFullPath(full));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var lines = new StringBuilder();
        lines.AppendLine("id\timplemented\tset\ttype\tcollectible");
        foreach (Card card in cards)
            lines.AppendLine($"{card.Id}\t{(card.Implemented ? 1 : 0)}\t{card.Set}\t{card.Type}\t{(card.Collectible ? 1 : 0)}");
        File.WriteAllText(full, lines.ToString());
        Console.WriteLine($"implemented-dump written to {full} ({cards.Length} rows)");
    }

    private static string Repo()
    {
        // 照 EngineIdsProof 的口径：容器把 SOLOSTONE_REPO（树模式/常驻/LSP）或 SOLOSTONE_DIR（fast 卷树）指到
        // 树根，相对路径相对树根落盘；宿主场景退回程序集位置向上走。
        var fromEnv = Environment.GetEnvironmentVariable("SOLOSTONE_REPO") ?? Environment.GetEnvironmentVariable("SOLOSTONE_DIR");
        if (fromEnv != null && File.Exists(Path.Combine(fromEnv, "AGENTS.md")) && Directory.Exists(Path.Combine(fromEnv, "engine", "SabberStoneCore", "src")))
            return fromEnv;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "engine", "SabberStoneCore", "src")))
                return dir.FullName;
        throw new InvalidOperationException("the repository root was not found above " + AppContext.BaseDirectory);
    }
}
