using System.Text.Json;
using System.Text.Json.Serialization;

namespace LeagueSim;

/// <summary>
/// 回放记录（schema solostone-replay/1）的数据模型，写和读共用这一份，写出去的文件重读进来必须等价。
/// 字段名带下划线的地方用 JsonPropertyName 显式指定，其余同名。
/// </summary>
public sealed class ReplayRecord
{
    public const string Format = "solostone-replay/1";

    [JsonPropertyName("format")] public string FormatField { get; set; }
    [JsonPropertyName("source")] public SourceInfo Source { get; set; }
    [JsonPropertyName("first_player")] public int FirstPlayer { get; set; }
    [JsonPropertyName("local_player")] public int LocalPlayer { get; set; }
    [JsonPropertyName("players")] public Dictionary<string, PlayerInfo> Players { get; set; }
    [JsonPropertyName("mulligan")] public Dictionary<string, MulliganInfo> Mulligan { get; set; }
    [JsonPropertyName("steps")] public List<StepInfo> Steps { get; set; }
    [JsonPropertyName("final")] public StateInfo Final { get; set; }
    [JsonPropertyName("result")] public ResultInfo Result { get; set; }
    [JsonPropertyName("skipped_lines")] public int SkippedLines { get; set; }

    /// <summary>按玩家号（1、2）取 mulligan 记录；没有这一方就是 null（等于全留）。</summary>
    public MulliganInfo MulliganOf(int player) =>
        Mulligan != null && Mulligan.TryGetValue(player.ToString(), out var info) ? info : null;

    public PlayerInfo PlayerOf(int player) =>
        Players.TryGetValue(player.ToString(), out var info) ? info : null;
}

public sealed class SourceInfo
{
    [JsonPropertyName("session")] public string Session { get; set; }
    [JsonPropertyName("game")] public int Game { get; set; }
    [JsonPropertyName("start")] public int Start { get; set; }
}

public sealed class PlayerInfo
{
    [JsonPropertyName("hero")] public string Hero { get; set; }
    [JsonPropertyName("power")] public string Power { get; set; }
    [JsonPropertyName("local")] public bool Local { get; set; }
}

public sealed class MulliganInfo
{
    [JsonPropertyName("opening")] public List<string> Opening { get; set; }
    [JsonPropertyName("keep")] public List<string> Keep { get; set; }
    [JsonPropertyName("draws")] public List<DrawEntry> Draws { get; set; }
}

public sealed class StepInfo
{
    [JsonPropertyName("actor")] public int Actor { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; }        // option / block / end_turn / choice
    [JsonPropertyName("block")] public string Block { get; set; }      // PLAY / ATTACK / POWER，日志写的记录才有
    [JsonPropertyName("source")] public EntityRef Source { get; set; }
    [JsonPropertyName("target")] public EntityRef Target { get; set; }
    [JsonPropertyName("position")] public int? Position { get; set; }
    [JsonPropertyName("pick")] public List<string> Pick { get; set; }
    [JsonPropertyName("legal")] public string[][] Legal { get; set; }
    [JsonPropertyName("draws")] public List<DrawEntry> Draws { get; set; }
    [JsonPropertyName("deck_bottom")] public Dictionary<string, List<string>> DeckBottom { get; set; }
    [JsonPropertyName("turn")] public int Turn { get; set; }
    [JsonPropertyName("state")] public StateInfo State { get; set; }

    public List<string> DeckBottomOf(int player) =>
        DeckBottom != null && DeckBottom.TryGetValue(player.ToString(), out var ids) ? ids : null;

    public IEnumerable<DrawEntry> DrawsOf(int player) =>
        Draws?.Where(entry => entry.Player == player) ?? Enumerable.Empty<DrawEntry>();
}

public sealed class StateInfo
{
    [JsonPropertyName("turn")] public int Turn { get; set; }
    [JsonPropertyName("p1")] public PlayerState P1 { get; set; }
    [JsonPropertyName("p2")] public PlayerState P2 { get; set; }

    public PlayerState Player(int number) => number == 1 ? P1 : P2;
}

public sealed class PlayerState
{
    [JsonPropertyName("mana")] public int Mana { get; set; }
    [JsonPropertyName("mana_left")] public int ManaLeft { get; set; }
    [JsonPropertyName("hero")] public HeroState Hero { get; set; }
    [JsonPropertyName("board")] public List<MinionState> Board { get; set; }
    [JsonPropertyName("hand")] public List<string> Hand { get; set; }
    [JsonPropertyName("costs")] public List<int?> Costs { get; set; }
    [JsonPropertyName("power")] public PowerState Power { get; set; }
    [JsonPropertyName("weapon")] public WeaponState Weapon { get; set; }
    [JsonPropertyName("deck")] public int Deck { get; set; }
    [JsonPropertyName("secrets")] public int Secrets { get; set; }
}

public sealed class HeroState
{
    [JsonPropertyName("card")] public string Card { get; set; }
    [JsonPropertyName("atk")] public int Attack { get; set; }
    [JsonPropertyName("health")] public int Health { get; set; }
    [JsonPropertyName("armor")] public int Armor { get; set; }
    [JsonPropertyName("frozen")] public bool Frozen { get; set; }
    [JsonPropertyName("immune")] public bool Immune { get; set; }
}

public sealed class MinionState
{
    [JsonPropertyName("card")] public string Card { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; }        // MINION / LOCATION
    [JsonPropertyName("atk")] public int Attack { get; set; }
    [JsonPropertyName("health")] public int Health { get; set; }
    [JsonPropertyName("pos")] public int Pos { get; set; }
    [JsonPropertyName("taunt")] public bool Taunt { get; set; }
    [JsonPropertyName("shield")] public bool Shield { get; set; }
    [JsonPropertyName("stealth")] public bool Stealth { get; set; }
    [JsonPropertyName("frozen")] public bool Frozen { get; set; }
    [JsonPropertyName("silenced")] public bool Silenced { get; set; }
    [JsonPropertyName("immune")] public bool Immune { get; set; }
    [JsonPropertyName("exhausted")] public bool Exhausted { get; set; }
    [JsonPropertyName("reborn")] public bool Reborn { get; set; }
    [JsonPropertyName("windfury")] public bool Windfury { get; set; }
}

public sealed class PowerState
{
    [JsonPropertyName("card")] public string Card { get; set; }
    [JsonPropertyName("used")] public bool Used { get; set; }
}

public sealed class WeaponState
{
    [JsonPropertyName("card")] public string Card { get; set; }
    [JsonPropertyName("atk")] public int Attack { get; set; }
    [JsonPropertyName("durability")] public int Durability { get; set; }
}

/// <summary>谁动了什么：日志里能看到的全部信息，没有引擎实体号。</summary>
public sealed class EntityRef
{
    [JsonPropertyName("player")] public int Player { get; set; }
    [JsonPropertyName("zone")] public string Zone { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; }
    [JsonPropertyName("pos")] public int Pos { get; set; }
    [JsonPropertyName("card")] public string Card { get; set; }
}

public sealed class ResultInfo
{
    [JsonPropertyName("winner")] public int Winner { get; set; }        // 1、2；0 = 未知或平局
}

/// <summary>
/// draws 的一项 [player, card] 或 [player, card, tag]。tag："bottom"（这张牌在本步开始时已由
/// deck_bottom 摆在牌库底，不要再摆到顶）/ "deck"（从牌库中间挑走，不在顶也不在底）。JSON 数组
/// 长度有两种，自己写转换器。
/// </summary>
[JsonConverter(typeof(DrawEntryConverter))]
public sealed class DrawEntry
{
    public const string Bottom = "bottom";
    public const string Deck = "deck";

    public int Player { get; }
    public string Card { get; }          // null = 日志没揭晓
    public string Tag { get; }           // null / "bottom" / "deck"

    public DrawEntry(int player, string card, string tag = null)
    {
        Player = player;
        Card = card;
        Tag = tag;
    }
}

public sealed class DrawEntryConverter : JsonConverter<DrawEntry>
{
    public override DrawEntry Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
            throw new JsonException("a draws entry must be an array [player, card, tag?]");
        reader.Read();
        int player = reader.GetInt32();
        reader.Read();
        string card = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        string tag = null;
        reader.Read();   // 第三项（bottom / deck），两元数组时这里已经是数组收尾
        if (reader.TokenType == JsonTokenType.String)
        {
            tag = reader.GetString();
            reader.Read();
        }
        if (reader.TokenType != JsonTokenType.EndArray)
            throw new JsonException("a draws entry has at most three elements");
        return new DrawEntry(player, card, tag);
    }

    public override void Write(Utf8JsonWriter writer, DrawEntry value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.Player);
        if (value.Card == null) writer.WriteNullValue(); else writer.WriteStringValue(value.Card);
        if (value.Tag != null) writer.WriteStringValue(value.Tag);
        writer.WriteEndArray();
    }
}

public static class ReplayJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new DrawEntryConverter() }
    };

    public static string Write(ReplayRecord record) => JsonSerializer.Serialize(record, Options);

    public static ReplayRecord Read(string json)
    {
        var record = JsonSerializer.Deserialize<ReplayRecord>(json, Options);
        if (record == null || record.FormatField != ReplayRecord.Format)
            throw new InvalidDataException("not a " + ReplayRecord.Format + " record");
        return record;
    }
}
