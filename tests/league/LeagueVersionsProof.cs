// 独立枚举程序集中的卡牌特性，核对定义、上游来源与最终登记阶段。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Model;
using SabberStoneCore.src.Loader;

internal static class LeagueVersionsProof
{
    [GroupProof("league-versions")]
    internal static void Run()
    {
        Proof.Check(Cards.All.Any() && EffectModules.LeagueVersions.Count > 0,
            "the league card registry is built");
        var rows = typeof(LeagueCardAttribute).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Instance
                | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .SelectMany(method => method.GetCustomAttributes<LeagueCardAttribute>())
            .OrderBy(spec => spec.Id, StringComparer.Ordinal).ToArray();
        var late = rows.Where(s => !s.StandardModule).Select(s => (s.Id, s.Version));
        Proof.Check(late.SequenceEqual(EffectModules.LeagueVersions), "late registration ids and versions match reflection");
        var standard = StandardSets.CollectibleIds.ToHashSet(StringComparer.Ordinal);
        var problems = new List<string>();
        foreach (var spec in rows)
        {
            Card card = Cards.FromId(spec.Id);
            if (card == null || card.AssetId != spec.DbfId
                || !EffectModules.ByDbfId.TryGetValue(spec.DbfId, out string registered) || registered != spec.Id)
            {
                problems.Add($"{spec.Id}: missing or mismatched dbf {spec.DbfId}");
                continue;
            }
            if (card.FactsVersion != spec.Version)
                problems.Add($"{spec.Id}: file {spec.Version ?? "none"}, definition {card.FactsVersion ?? "none"}");
            if (CardDefs.Instance.Get.ContainsKey(spec.Id) != spec.UsesLegacy)
                problems.Add($"{spec.Id}: wrong CardDef declaration");
            if (EffectModules.HasLeagueModule(spec.DbfId) == spec.StandardModule
                || (card.Collectible && standard.Contains(spec.Id) != spec.StandardModule))
                problems.Add($"{spec.Id}: wrong registration phase");
        }
        Proof.Check(problems.Count == 0, "registration mismatch: " + string.Join(", ", problems));
        CheckLegacyGuard(false, true);
        CheckLegacyGuard(true, false);

        string legacy = Environment.GetEnvironmentVariable("SOLOSTONE_DUMP_CARDDEFS");
        if (!string.IsNullOrEmpty(legacy))
            File.WriteAllLines(legacy, LegacyRows());

        string dump = Environment.GetEnvironmentVariable("SOLOSTONE_DUMP_REGISTRATIONS");
        if (!string.IsNullOrEmpty(dump))
            File.WriteAllLines(dump, rows.Select(s =>
                $"{s.Id}\t{s.DbfId}\t{(s.StandardModule ? 1 : 0)}\t{(s.UsesLegacy ? 1 : 0)}\t{s.Version}")
                .Prepend("id\tdbf\tstandard\tlegacy\tfp"));

        Console.WriteLine($"PASS league versions: {rows.Length} registrations, "
            + $"{rows.Count(s => s.StandardModule)} standard modules, {rows.Count(s => s.UsesLegacy)} with CardDef, "
            + $"{rows.Count(s => s.Version != null)} versioned");
    }

    // 迁移时对比完整装载顺序及共享关系。任务类型只用于定位，具体效果由单卡和对局证明检验。
    private static IEnumerable<string> LegacyRows()
    {
        var owners = new Dictionary<CardDef, string>();
        yield return "id\towner\trequirements\tentourage\tconfigure\tpower";
        foreach (var (id, def) in CardDefs.Instance.Get)
        {
            owners.TryAdd(def, id);
            string reqs = def.PlayReqs == null ? "-" :
                string.Join(",", def.PlayReqs.OrderBy(r => r.Key).Select(r => $"{r.Key}={r.Value}"));
            var power = def.Power;
            string effects = power == null ? "-" : string.Join(",",
                power.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .OrderBy(p => p.Name, StringComparer.Ordinal)
                    .Where(p => p.GetValue(power) != null)
                    .Select(p => $"{p.Name}={p.GetValue(power).GetType().Name}"));
            yield return $"{id}\t{owners[def]}\t{reqs}\t{(def.Entourage == null ? "-" : string.Join(",", def.Entourage))}\t{def.Configure != null}\t{effects}";
        }
    }

    private static void CheckLegacyGuard(bool declared, bool actual)
    {
        var spec = new LeagueCardAttribute("synthetic", 1) { UsesLegacy = declared };
        try { CardRegistration.ValidateLegacy(spec, actual); }
        catch (InvalidOperationException e) when (e.Message.Contains(spec.Id)) { return; }
        Proof.Check(false, $"CardDef guard accepted declared={declared}, actual={actual}");
    }
}
