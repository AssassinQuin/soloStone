using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Model;
// 这个类里有个属性也叫 Cards，所以引擎的卡表用别名。
using CardTable = SabberStoneCore.Model.Cards;

namespace LeagueSim;

/// <summary>
/// 一副牌表。牌表字符串和游戏里复制出来的相同，英雄和牌由引擎自带的 DeckSerializer 解出。
/// 联赛的牌表在 data/league/ 的环境统计文件里（每副一个 deck_id 和一份 code）。
/// </summary>
public sealed class DeckList
{
    public string Id { get; }
    /// <summary>牌表代码的指纹（SHA-1 的前 12 位）。环境统计文件里有 36 副牌表没有 deck_id，名字还会
    /// 重复（同一个名字在「全部」「传说」「传说前 20 天」下各是一副不同的牌表），所以命令行点名一副牌表，用 deck_id 或这个键都行。</summary>
    public string Key { get; }
    public string Archetype { get; }
    public string Name { get; }
    /// <summary>统计文件里这副牌表的局数（versions 行的 games）；没记是 0。「@原型名」按它给各版本牌表配权重。</summary>
    public int Games { get; }
    public string Code { get; }
    public Card Hero { get; }
    public IReadOnlyList<Card> Cards { get; }
    /// <summary>构筑类卡的备牌（卡的卡牌 ID → 选中的卡牌 ID），环境统计文件里记了才有。只带引擎认得的构筑卡
    /// （DeckbuildingRules.HasSideboard）：乐队经理 ETC_080 的乐队、齐利亚斯 TOY_330 的两个模块和外观
    /// （外观不影响对局，引擎收下不用），以及上游的两张 JAIL_397、JAIL_831。count 展开成重复的卡牌 ID，和引擎收的格式一样。</summary>
    public IReadOnlyDictionary<string, string[]> Sideboards { get; }

    private DeckList(JsonElement entry, string archetype)
    {
        Id = entry.GetProperty("deck_id").GetString();
        Games = entry.TryGetProperty("games", out var row) && row.ValueKind == JsonValueKind.Number ? Math.Max(0, row.GetInt32()) : 0;
        Archetype = archetype;
        Name = entry.GetProperty("name").GetString();
        Code = entry.GetProperty("code").GetString();
        Key = KeyOf(Code);
        var deck = DeckSerializer.Deserialize(Code);
        Hero = deck.GetHero() ?? throw new ArgumentException("the deck string names a hero the engine does not have", nameof(Code));
        // 缺定义先点名再炸：FromAssetId 对未知 dbf 返 null，裸 NRE 只会给「哪里炸」不给「哪张卡」。
        var unknown = deck.CardDbfIds.Keys.Where(id => CardTable.FromAssetId(id) == null).ToList();
        if (unknown.Count > 0)
            throw new ArgumentException(
                $"the deck carries cards the engine facts do not have (dbf: {string.Join(", ", unknown)}; deck {Id} {Name})", nameof(Code));
        Cards = deck.CardDbfIds.OrderBy(pair => pair.Key)
            .SelectMany(pair => Enumerable.Repeat(CardTable.FromAssetId(pair.Key), pair.Value)).ToList();
        Sideboards = ReadSideboards(entry, Cards.Select(card => card.Id).ToHashSet());
    }

    // sideboard 是 { 卡牌 ID: [ { id, count }, … ] }。count 展开成重复的卡牌 ID，和引擎收的格式一样。
    private static Dictionary<string, string[]> ReadSideboards(JsonElement entry, IReadOnlySet<string> main)
    {
        var boards = new Dictionary<string, string[]>();
        if (!entry.TryGetProperty("sideboard", out var sideboard) || sideboard.ValueKind != JsonValueKind.Object) return boards;
        foreach (var row in sideboard.EnumerateObject())
        {
            if (!main.Contains(row.Name) || !DeckbuildingRules.HasSideboard(row.Name) || row.Value.ValueKind != JsonValueKind.Array)
                continue;
            boards[row.Name] = row.Value.EnumerateArray()
                .SelectMany(pick => Enumerable.Repeat(pick.GetProperty("id").GetString(),
                    pick.TryGetProperty("count", out var count) ? count.GetInt32() : 1))
                .ToArray();
        }
        return boards;
    }

    public static DeckList FromCode(string code, string id = "", string name = "")
    {
        string json = JsonSerializer.Serialize(new { deck_id = id, name, code });
        return new DeckList(JsonDocument.Parse(json).RootElement.Clone(), "");
    }

    public static string KeyOf(string code) => Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(code)))[..12].ToLowerInvariant();

    /// <summary>从环境统计文件里取一副牌表：按 deck_id，或者按牌表代码的键（没有 deck_id 的牌表只有这一个名字）。</summary>
    public static DeckList FromMetaFile(string path, string deckId)
    {
        var found = ReadMeta(path).FirstOrDefault(pair => pair.Entry.GetProperty("deck_id").GetString() == deckId
            || KeyOf(pair.Entry.GetProperty("code").GetString() ?? "") == deckId);
        return found.Entry.ValueKind == JsonValueKind.Undefined
            ? throw new ArgumentException("the meta file has no deck " + deckId, nameof(deckId))
            : new DeckList(found.Entry, found.Archetype);
    }

    /// <summary>环境统计文件里带牌表字符串的每一副牌表。</summary>
    public static IReadOnlyList<DeckList> AllFromMetaFile(string path) =>
        ReadMeta(path).Where(pair => pair.Entry.TryGetProperty("code", out _)).Select(pair => new DeckList(pair.Entry, pair.Archetype)).ToList();

    /// <summary>环境统计文件里一个原型的全部版本牌表（带牌表字符串的，原型在文件里的次序）。</summary>
    public static IReadOnlyList<DeckList> OfArchetype(string path, string archetype) =>
        ReadMeta(path).Where(pair => pair.Archetype == archetype && pair.Entry.TryGetProperty("code", out _))
            .Select(pair => new DeckList(pair.Entry, pair.Archetype)).ToList();

    /// <summary>命令行点名的牌表：不以 @ 开头就是 deck_id 或牌表代码的键；「@原型名」是这个原型的版本牌表按局数占比抽一副（种子定，每个座位各抽各的）。</summary>
    public static DeckList Resolve(string path, string name, int seed, int seat)
    {
        if (name == null || !name.StartsWith('@')) return FromMetaFile(path, name);
        string archetype = name[1..];
        var versions = OfArchetype(path, archetype);
        if (versions.Count == 0)
            throw new ArgumentException($"the meta file has no deck of archetype {archetype} (@{archetype}); its archetypes: "
                + string.Join(", ", ReadMeta(path).Select(pair => pair.Archetype).Distinct()), nameof(name));
        return DrawVersion(versions, seed, seat);
    }

    // 「@原型名」抽哪一副：权重是版本牌表统计里的局数（games），局数多的更常被抽到；全是 0（统计没记局数）就均匀抽。
    // 权重 0 的加 0，落点进不去，自然跳过。随机数流由种子和座位一起定：同一局（同一种子）同一个座位抽到同一副，两个座位各抽各的。
    private static DeckList DrawVersion(IReadOnlyList<DeckList> versions, int seed, int seat)
    {
        int[] weights = versions.Select(version => version.Games).ToArray();
        if (weights.All(weight => weight == 0)) weights = weights.Select(_ => 1).ToArray();
        var random = new System.Random(unchecked(seed * 7919 + seat));
        int roll = random.Next(weights.Sum());
        for (int i = 0; i < versions.Count; i++)
        {
            roll -= weights[i];
            if (roll < 0) return versions[i];
        }
        return versions[^1];
    }

    // 文件是 原型 → 版本 → 牌表 三层。Clone：文档释放之后，原来的 JsonElement 就不能用了。
    private static List<(JsonElement Entry, string Archetype)> ReadMeta(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("archetypes").EnumerateArray()
            .SelectMany(archetype => archetype.GetProperty("versions").EnumerateArray()
                .Select(entry => (Entry: entry.Clone(), Archetype: archetype.GetProperty("name").GetString())))
            .ToList();
    }

    /// <summary>从当前目录往上找仓库里的一个文件（容器里从 /work 跑，本机从仓库根跑）。</summary>
    public static string FindFile(string relative)
    {
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException("cannot find " + relative + " in or above the working directory");
    }
}
