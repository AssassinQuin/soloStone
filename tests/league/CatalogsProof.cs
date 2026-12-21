using System;
using System.Collections.Generic;

// facts/league/catalogs/ 的常备目录（策划表）闸：每个目录的每个 id 都必须在卡表里、行数符合预期。
// 策划表从引擎搬到 facts 之后的转录错误（错 id、漏行、重复）在这里爆，而不是在游戏里静默错。
internal static class CatalogsProof
{
    [GroupProof("catalogs")]
    internal static void Run()
    {
        if (!SabberStoneCore.Loader.Catalogs.TryGet("fabled-bundles", out var fabled))
            throw new InvalidOperationException("catalogs: fabled-bundles is missing from facts/league/catalogs/.");
        int rows = 0, companions = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in fabled.EnumerateObject())
        {
            rows++;
            if (!seen.Add(row.Name)) throw new InvalidOperationException("catalogs: duplicate fabled row " + row.Name);
            SabberStoneCore.Model.Cards.FromId(row.Name);
            foreach (var companion in row.Value.EnumerateArray())
            {
                companions++;
                string id = companion.GetString();
                if (!seen.Add(id)) throw new InvalidOperationException("catalogs: duplicate fabled id " + id);
                SabberStoneCore.Model.Cards.FromId(id);
            }
        }
        if (rows != 11 || companions != 29)
            throw new InvalidOperationException(
                $"catalogs: fabled-bundles has {rows} rows / {companions} companions, expected 11 / 29.");
    }
}
