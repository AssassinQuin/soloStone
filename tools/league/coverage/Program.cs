// 量具: 对手池(pool.json, schema 2)里每张卡在 SoloStone 引擎注册表里的实现状态。
// 用法: cardcov <pool.json> [cards.tsv] [decks.tsv] [engine.json]
//   cards.tsv 一行一张卡; decks.tsv 一行一套牌表(全部卡都已实现 = playable); meta.tsv 记环境总局数。
//   版本读 cards / hero_ids / sideboard; 没有成型牌表的近似原型读原型的 card_ids
//   (对局数记整个原型的, 状态记 approx)。缺卡清单一律按卡牌 ID, 中文名只作显示。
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

// 首次见到的卡进表并查引擎注册表定状态。dbf 传 0 表示池里没带 dbfId(副牌组、近似卡池只有 ID)。
Row Lookup(string id, int dbf, string zh, string set, string type)
{
    if (rows.TryGetValue(id, out var known)) return known;
    var r = new Row { Id = id, Dbf = dbf, ZhName = zh, Set = set, Type = type };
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
    else if (dbf != 0 && byDbf.TryGetValue(dbf, out var byAsset))
    {
        r.Status = "id-mismatch";
        r.Note = $"引擎里同 dbfId 的卡是 {byAsset.Id}";
    }
    else r.Status = "absent";
    // 副牌组和近似卡池只带 ID: 名字、扩展包、类型从引擎注册表补, 引擎里没有就留空。
    if (engine != null && (zh == "" || set == "" || type == ""))
        (r.ZhName, r.Set, r.Type) = (engine.Name, engine.Set.ToString(), engine.Type.ToString());
    rows[id] = r;
    return r;
}

// 记账并回报该卡是否已实现(没实现 = 这套牌表被它挡住)。缺卡清单按卡牌 ID。
bool Tally(Row r, int count, long games, string archName, bool primary, bool decklist,
           List<string> missing, SortedSet<string> archMissing)
{
    r.Copies = Math.Max(r.Copies, count);
    r.Versions++;
    r.Games += games;
    if (!r.Archetypes.Contains(archName)) r.Archetypes.Add(archName);
    if (primary) r.InPrimary = true;
    if (decklist) r.InDecklist = true;
    if (r.Status != "impl")
    {
        missing.Add(r.Id);
        archMissing.Add(r.Id);
        return false;
    }
    return true;
}

using var doc = JsonDocument.Parse(File.ReadAllText(args[0]));
var totalGames = doc.RootElement.GetProperty("source").GetProperty("total_games").GetInt64();
long coveredGames = 0, playableGames = 0, primaryGames = 0, primaryPlayableGames = 0;
int archCount = 0, primaryPlayableArch = 0, approxCount = 0;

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
            var r = Lookup(c.GetProperty("id").GetString() ?? "", c.GetProperty("dbf").GetInt32(),
                           c.GetProperty("name").GetString() ?? "", c.GetProperty("set").GetString() ?? "",
                           c.GetProperty("type").GetString() ?? "");
            if (!Tally(r, c.GetProperty("count").GetInt32(), vGames, archName, idx == 0, true, missing, archMissing))
                playable = false;
        }
        // 副牌组(乐队经理、奇利亚斯的格子): 条目只有 id 和张数, 对局里也会打出, 所以同样挡牌表。
        // 奇利亚斯的外观件(TOY_330t5…t12)不算: 纯外观, 不进对局, 不需要行为(DeckbuildingRules.IsZilliaxArt)。2026-12-13 之前
        // 量具把它当成缺牌, 58 副带奇利亚斯的牌表被它挡成不能开。
        foreach (var slot in v.GetProperty("sideboard").EnumerateObject())
            foreach (var c in slot.Value.EnumerateArray())
            {
                string pick = c.GetProperty("id").GetString() ?? "";
                if (SabberStoneCore.Actions.DeckbuildingRules.IsZilliaxArt(pick)) continue;
                if (!Tally(Lookup(pick, 0, "", "", ""),
                           c.GetProperty("count").GetInt32(), vGames, archName, idx == 0, false, missing, archMissing))
                    playable = false;
            }
        foreach (var h in v.GetProperty("hero_ids").EnumerateArray())
            if (!byId.TryGetValue(h.GetString() ?? "", out var hero) || !hero.Implemented) heroesOk = false;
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
    if (versions.Count == 0)
    {
        // 没有成型牌表的原型: 只有原型详情页的卡牌清单(近似卡池, 只有 ID, 没有张数)。
        // 对局数记整个原型的, 不算进成型牌表的统计。缺的卡按原型对局数记权重。
        var missing = new SortedSet<string>();
        foreach (var id in arch.GetProperty("card_ids").EnumerateArray())
        {
            var r = Lookup(id.GetString() ?? "", 0, "", "", "");
            r.Games += archGames;
            if (!r.Archetypes.Contains(archName)) r.Archetypes.Add(archName);
            if (r.Status != "impl") missing.Add(r.Id);
        }
        approxCount++;
        deckRows.Add(new[] { "approx", archName, archGames.ToString(), share.ToString("F4"),
                             "(detail-page-tiles)", missing.Count.ToString(), string.Join("|", missing) });
        archMissing.UnionWith(missing);
    }
    if (versions.Count > 0 && primaryOk) primaryPlayableArch++;
    Console.WriteLine($"ARCH\t{archName}\t{archGames}\t{share:F4}\t{versions.Count}\t{archMissing.Count}\t{string.Join("|", archMissing)}");
}

if (args.Length > 1)
{
    var lines = new List<string> { "status\tid\tdbf\tzh\tname\tset\ttype\tcopies\tversions\tgames\tprimary\tarch_n\tpower\texcluded\tnote\tdecklist" };
    lines.AddRange(rows.Values.OrderByDescending(r => r.Games).Select(r =>
        $"{r.Status}\t{r.Id}\t{r.Dbf}\t{r.ZhName}\t{r.EnName}\t{r.Set}\t{r.Type}\t{r.Copies}\t{r.Versions}\t{r.Games}\t{(r.InPrimary ? 1 : 0)}\t{r.Archetypes.Count}\t{(r.HasPower ? 1 : 0)}\t{(r.Excluded ? 1 : 0)}\t{r.Note}\t{(r.InDecklist ? 1 : 0)}"));
    await File.WriteAllLinesAsync(args[1], lines, new UTF8Encoding(false));
    // 汇总脚本(batches.py)用的环境总局数, 不写死在脚本里: 对手池刷新后跟着变。
    var metaPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[1]))!, "meta.tsv");
    await File.WriteAllTextAsync(metaPath, $"total_games\t{totalGames}\n", new UTF8Encoding(false));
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
Console.WriteLine($"DECKS\ttotal={deckRows.Count}\tplayable={deckRows.Count(d => d[0] == "playable")}\tapprox={approxCount}");
Console.WriteLine($"GAMES\tmeta_total={totalGames}\tpool_archetypes={coveredGames}\tlisted_playable={playableGames}\tprimary_total={primaryGames}\tprimary_playable={primaryPlayableGames}\tprimary_playable_archetypes={primaryPlayableArch}/{archCount}");
return 0;

sealed class Row
{
    public string Id = "", ZhName = "", Set = "", Type = "", Status = "", EnName = "", EngineSet = "", EngineType = "", Note = "";
    public int Dbf, Copies, EngineDbf;
    public long Games;
    public int Versions;
    public bool InPrimary, InDecklist, Collectible, HasPower, Excluded;
    public List<string> Archetypes = new();
}
