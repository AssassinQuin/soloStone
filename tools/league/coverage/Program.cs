// 量具: 对手池(pool.json)里每张卡在 SoloStone 引擎注册表里的实现状态。
// 用法: cardcov <pool.json> [cards.tsv] [decks.tsv]
//   cards.tsv 一行一张卡; decks.tsv 一行一套牌表(全部卡都已实现 = playable)。
using System.Text;
using System.Text.Json;
using SabberStoneCore.Model;

Console.OutputEncoding = new UTF8Encoding(false);
if (args.Length < 1)
{
    Console.Error.WriteLine("usage: cardcov <pool.json> [cards.tsv] [decks.tsv]");
    return 2;
}

var byId = new Dictionary<string, Card>(StringComparer.Ordinal);
var byDbf = new Dictionary<int, Card>();
var dbfCollisions = 0;
foreach (var c in Cards.All)
{
    byId[c.Id] = c;
    if (!byDbf.TryAdd(c.AssetId, c)) dbfCollisions++;
}

var rows = new Dictionary<string, Row>(StringComparer.Ordinal);
var deckRows = new List<string[]>();

using var doc = JsonDocument.Parse(File.ReadAllText(args[0]));
var totalGames = doc.RootElement.GetProperty("source").GetProperty("total_games").GetInt64();
long coveredGames = 0, playableGames = 0, primaryGames = 0, primaryPlayableGames = 0;
int archCount = 0, primaryPlayableArch = 0;

foreach (var arch in doc.RootElement.GetProperty("archetypes").EnumerateArray())
{
    archCount++;
    var archName = arch.GetProperty("name").GetString() ?? "";
    var archGames = arch.GetProperty("games").GetInt64();
    var share = archGames / (double)totalGames;
    coveredGames += archGames;
    var versions = arch.GetProperty("versions").EnumerateArray().ToList();
    var archMissing = new SortedSet<string>();
    bool primaryOk = true;
    for (var idx = 0; idx < versions.Count; idx++)
    {
        var v = versions[idx];
        var vName = v.GetProperty("name").GetString() ?? "";
        var vGames = v.GetProperty("games").GetInt64();
        bool playable = true, heroesOk = true;
        var missing = new List<string>();
        foreach (var c in v.GetProperty("cards").EnumerateArray())
        {
            var id = c.GetProperty("id").GetString() ?? "";
            var dbf = c.GetProperty("dbf").GetInt32();
            if (!rows.TryGetValue(id, out var r))
            {
                r = new Row
                {
                    Id = id, Dbf = dbf,
                    ZhName = c.GetProperty("name").GetString() ?? "",
                    Set = c.GetProperty("set").GetString() ?? "",
                    Type = c.GetProperty("type").GetString() ?? ""
                };
                byId.TryGetValue(id, out var engine);
                if (engine != null)
                {
                    r.Status = engine.Implemented ? "impl" : "unimpl";
                    r.EnName = engine.Name ?? "";
                    r.EngineSet = engine.Set.ToString();
                    r.EngineType = engine.Type.ToString();
                    r.EngineDbf = engine.AssetId;
                    r.Collectible = engine.Collectible;
                    r.HasPower = engine.Power != null;
                    // ExcludeFromLegacyRandomPools 是 internal, 按引擎同一口径从 Tag 读。
                    r.Excluded = engine[(SabberStoneCore.Enums.GameTag)2936] != 0 || engine[(SabberStoneCore.Enums.GameTag)4445] != 0;
                }
                else if (byDbf.TryGetValue(dbf, out var byAsset))
                {
                    r.Status = "id-mismatch";
                    r.Note = $"引擎里同 dbfId 的卡是 {byAsset.Id}";
                }
                else r.Status = "absent";
                rows[id] = r;
            }
            r.Copies = Math.Max(r.Copies, c.GetProperty("count").GetInt32());
            r.Versions++;
            r.Games += vGames;
            if (!r.Archetypes.Contains(archName)) r.Archetypes.Add(archName);
            if (idx == 0) r.InPrimary = true;
            if (r.Status != "impl")
            {
                playable = false;
                missing.Add(r.ZhName);
                archMissing.Add(r.ZhName);
            }
        }
        foreach (var h in v.GetProperty("heroes").EnumerateArray())
            if (!byDbf.TryGetValue(h.GetInt32(), out var hero) || !hero.Implemented) heroesOk = false;
        var ok = playable && heroesOk;
        if (idx == 0)
        {
            primaryGames += vGames;
            primaryOk = ok;
            if (ok) primaryPlayableGames += vGames;
        }
        if (ok) playableGames += vGames;
        deckRows.Add(new[] { ok ? "playable" : "blocked", archName, vGames.ToString(), share.ToString("F4"),
                             vName, missing.Count.ToString(), string.Join("|", missing) });
    }
    if (versions.Count > 0 && primaryOk) primaryPlayableArch++;
    Console.WriteLine($"ARCH\t{archName}\t{archGames}\t{share:F4}\t{versions.Count}\t{archMissing.Count}\t{string.Join("|", archMissing)}");
}

if (args.Length > 1)
{
    var lines = new List<string> { "status\tid\tdbf\tzh\tname\tset\ttype\tcopies\tversions\tgames\tprimary\tarch_n\tpower\texcluded\tnote" };
    lines.AddRange(rows.Values.OrderByDescending(r => r.Games).Select(r =>
        $"{r.Status}\t{r.Id}\t{r.Dbf}\t{r.ZhName}\t{r.EnName}\t{r.Set}\t{r.Type}\t{r.Copies}\t{r.Versions}\t{r.Games}\t{(r.InPrimary ? 1 : 0)}\t{r.Archetypes.Count}\t{(r.HasPower ? 1 : 0)}\t{(r.Excluded ? 1 : 0)}\t{r.Note}"));
    await File.WriteAllLinesAsync(args[1], lines, new UTF8Encoding(false));
}
if (args.Length > 2)
    await File.WriteAllLinesAsync(args[2], deckRows.Select(d => string.Join("\t", d)), new UTF8Encoding(false));
if (args.Length > 3)
{
    // 引擎里每张卡的 Tag 原值 + 读出来的属性, 供与 hsdata 逐 Tag 比对(查旧卡数值是否过期)。
    var dump = new Dictionary<string, object>(StringComparer.Ordinal);
    foreach (var r in rows.Values)
    {
        if (!byId.TryGetValue(r.Id, out var c)) continue;
        var tags = new Dictionary<int, int>();
        foreach (var kv in c.Tags) tags[(int)kv.Key] = kv.Value;
        dump[r.Id] = new { tags, c.Name, c.Text, c.Cost, c.ATK, c.Health, type = (int)c.Type, set = (int)c.Set,
                           cls = (int)c.Class, implemented = c.Implemented, c.AssetId };
    }
    await File.WriteAllTextAsync(args[3], JsonSerializer.Serialize(dump), new UTF8Encoding(false));
}

var vals = rows.Values.ToList();
Console.WriteLine($"SUMMARY\tcards={vals.Count}\timpl={vals.Count(r => r.Status == "impl")}\tunimpl={vals.Count(r => r.Status == "unimpl")}\tabsent={vals.Count(r => r.Status == "absent")}\tidmismatch={vals.Count(r => r.Status == "id-mismatch")}\tdbf_collisions={dbfCollisions}");
Console.WriteLine($"DECKS\ttotal={deckRows.Count}\tplayable={deckRows.Count(d => d[0] == "playable")}");
Console.WriteLine($"GAMES\tmeta_total={totalGames}\tpool_archetypes={coveredGames}\tlisted_playable={playableGames}\tprimary_total={primaryGames}\tprimary_playable={primaryPlayableGames}\tprimary_playable_archetypes={primaryPlayableArch}/{archCount}");
return 0;

sealed class Row
{
    public string Id = "", ZhName = "", Set = "", Type = "", Status = "", EnName = "", EngineSet = "", EngineType = "", Note = "";
    public int Dbf, Copies, EngineDbf;
    public long Games;
    public int Versions;
    public bool InPrimary, Collectible, HasPower, Excluded;
    public List<string> Archetypes = new();
}
