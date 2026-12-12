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
    public string Archetype { get; }
    public string Name { get; }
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
        Archetype = archetype;
        Name = entry.GetProperty("name").GetString();
        Code = entry.GetProperty("code").GetString();
        var deck = DeckSerializer.Deserialize(Code);
        Hero = deck.GetHero() ?? throw new ArgumentException("the deck string names a hero the engine does not have", nameof(Code));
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

    /// <summary>从环境统计文件里按 deck_id 取一副牌表。</summary>
    public static DeckList FromMetaFile(string path, string deckId)
    {
        var found = ReadMeta(path).FirstOrDefault(pair => pair.Entry.GetProperty("deck_id").GetString() == deckId);
        return found.Entry.ValueKind == JsonValueKind.Undefined
            ? throw new ArgumentException("the meta file has no deck " + deckId, nameof(deckId))
            : new DeckList(found.Entry, found.Archetype);
    }

    /// <summary>环境统计文件里带牌表字符串的每一副牌表。</summary>
    public static IReadOnlyList<DeckList> AllFromMetaFile(string path) =>
        ReadMeta(path).Where(pair => pair.Entry.TryGetProperty("code", out _)).Select(pair => new DeckList(pair.Entry, pair.Archetype)).ToList();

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
