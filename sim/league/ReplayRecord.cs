using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LeagueSim;

/// <summary>
/// 回放记录（schema solostone-replay/1）的数据模型，写和读共用这一份，写出去的文件重读进来必须等价。
/// 字段名带下划线的地方用 JsonPropertyName 显式指定，其余同名。各字段的含义以
/// <c>tools/league/replay_from_log.py</c> 开头的 RECORD FORMAT 为准。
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
    /// <summary>这一局每种动作块各出现过多少次（嵌套的也算）；只有日志写的记录带。</summary>
    [JsonPropertyName("block_types")] public Dictionary<string, int> BlockTypes { get; set; }
    /// <summary>两副牌的牌表（按发牌顺序的卡牌 ID 和构筑类卡的边栏选件）；只有引擎自己写的记录带。
    /// 重演方照单建牌：同种子同顺序，重演是确定性的，不需要占位卡和补种。日志写的记录结构上没有牌表，没有这一项。</summary>
    [JsonPropertyName("decks")] public Dictionary<string, DeckInfo> Decks { get; set; }
    /// <summary>两副牌的已知组成（卡牌 ID，可重复，硬币不在内；转换器按「从牌库离开过的实体」回填，同一张
    /// 实体洗回再离开只记一份）。只有日志写的记录带；加载方这一版不读它（开局照旧开局手牌加占位卡），
    /// 字段留着是惰性增量，未知字段对加载方本就无害。</summary>
    [JsonPropertyName("deck_lists")] public Dictionary<string, List<string>> DeckLists { get; set; }

    /// <summary>这一方的牌表；记录没带就是 null（重演方按开局手牌加占位卡重建）。</summary>
    public DeckInfo DeckOf(int player) =>
        Decks != null && Decks.TryGetValue(player.ToString(), out var info) ? info : null;

    /// <summary>这一方的已知牌库组成；记录没带就是 null（重演方从记录自身内容回填）。</summary>
    public List<string> DeckListOf(int player) =>
        DeckLists != null && DeckLists.TryGetValue(player.ToString(), out var ids) ? ids : null;

    /// <summary>按玩家号（1、2）取 mulligan 记录；没有这一方就是 null（等于全留）。</summary>
    public MulliganInfo MulliganOf(int player) =>
        Mulligan != null && Mulligan.TryGetValue(player.ToString(), out var info) ? info : null;

    public PlayerInfo PlayerOf(int player) =>
        Players != null && Players.TryGetValue(player.ToString(), out var info) ? info : null;

    /// <summary>换牌、开局和先手第一回合的抽牌都完了之后的状态：第一步之前的状态；一步都没有时是 final。</summary>
    public StateInfo StartState => Steps != null && Steps.Count != 0 ? Steps[0].State : Final;
}

public sealed class SourceInfo
{
    [JsonPropertyName("session")] public string Session { get; set; }
    [JsonPropertyName("game")] public int Game { get; set; }
    // 开始时刻：日志写的记录里是时刻（"19:54:28.971"），引擎写的记录里是个数字，读的时候都收成字符串。
    [JsonPropertyName("start")]
    [JsonConverter(typeof(NumberOrStringConverter))]
    public string Start { get; set; }
    /// <summary>日志里有模式和赛制时带上（GT_RANKED、FT_WILD）；没有就是 null。</summary>
    [JsonPropertyName("gametype")] public string Gametype { get; set; }
    [JsonPropertyName("format")] public string Format { get; set; }
}

public sealed class PlayerInfo
{
    [JsonPropertyName("hero")] public string Hero { get; set; }
    [JsonPropertyName("power")] public string Power { get; set; }
    [JsonPropertyName("local")] public bool Local { get; set; }
}

/// <summary>引擎记录带的一方牌表：按发牌顺序的卡牌 ID，和构筑类卡的边栏选件（meta 里记了才有）。</summary>
public sealed class DeckInfo
{
    [JsonPropertyName("cards")] public List<string> Cards { get; set; }
    [JsonPropertyName("sideboards")] public Dictionary<string, string[]> Sideboards { get; set; }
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
    // 本地玩家自己那一下的动作块是哪一类（PLAY、ATTACK、POWER），别的步上没有。
    [JsonPropertyName("block")] public string Block { get; set; }
    // 一般选择的类型（GENERAL……），只有 choice 步上有。
    [JsonPropertyName("choice")] public string Choice { get; set; }
    [JsonPropertyName("source")] public EntityRef Source { get; set; }
    [JsonPropertyName("target")] public EntityRef Target { get; set; }
    // 摆的位置：日志 SendOption 里 selectedPosition 的原样，战场从左数第几个（1 起），0 记成 null。
    [JsonPropertyName("position")] public int? Position { get; set; }
    [JsonPropertyName("pick")] public List<string> Pick { get; set; }
    // 分支技能牌（古神激活的 POWER 选项选中的子选项实体卡牌 ID，如 BE_017t5）：旧记录没有这一项（null），
    // 重演方那时才需要换答搜索。
    [JsonPropertyName("branch")] public string Branch { get; set; }
    // 那一刻合法的动作，每项 [来源的类型, 来源的卡牌 ID]；本地玩家的 option 步和 end_turn 步上才有。
    [JsonPropertyName("legal")] public string[][] Legal { get; set; }
    [JsonPropertyName("draws")] public List<DrawEntry> Draws { get; set; }
    [JsonPropertyName("deck_bottom")] public Dictionary<string, List<string>> DeckBottom { get; set; }
    // 这一步里自己从牌库离开的牌（被施放的、被销毁的），按玩家给卡牌 ID；引擎自己写的记录没有这一项。
    [JsonPropertyName("deck_out")] public Dictionary<string, List<string>> DeckOut { get; set; }
    [JsonPropertyName("turn")] public int Turn { get; set; }
    [JsonPropertyName("state")] public StateInfo State { get; set; }

    public List<string> DeckBottomOf(int player) =>
        DeckBottom != null && DeckBottom.TryGetValue(player.ToString(), out var ids) ? ids : null;

    public IEnumerable<DrawEntry> DrawsOf(int player) =>
        Draws?.Where(entry => entry.Player == player) ?? Enumerable.Empty<DrawEntry>();

    public List<string> DeckOutOf(int player) =>
        DeckOut != null && DeckOut.TryGetValue(player.ToString(), out var ids) ? ids : null;

    /// <summary>选中的牌的卡牌 ID（对手没揭晓的选择是 null）；不是带选择的一步是 null。</summary>
    public string PickedCard => Pick != null && Pick.Count != 0 ? Pick[0] : null;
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
    // 血量是 HEALTH 减 DAMAGE（受伤只改 DAMAGE）。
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
    // 耐久是 DURABILITY 减 DAMAGE。
    [JsonPropertyName("durability")] public int Durability { get; set; }
}

/// <summary>谁动了什么：日志里能看到的全部信息，没有引擎实体号。</summary>
public sealed class EntityRef
{
    // 哪个玩家的；日志里认不出控制者时是 null。
    [JsonPropertyName("player")] public int? Player { get; set; }
    [JsonPropertyName("zone")] public string Zone { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; }
    // 手牌和战场从 1 数，英雄和英雄技能是 0。
    [JsonPropertyName("pos")] public int Pos { get; set; }
    // 对手的牌到日志结束都没揭晓是 null。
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

/// <summary>同一个字段日志写的是字符串、引擎写的是数字时，读成字符串，写出去也写成一个字符串。</summary>
public sealed class NumberOrStringConverter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return reader.GetString();
            case JsonTokenType.Number:
                return reader.TryGetInt64(out long whole) ? whole.ToString(CultureInfo.InvariantCulture)
                    : reader.GetDouble().ToString(CultureInfo.InvariantCulture);
            default:
                throw new JsonException("expected a string or a number");
        }
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        if (value == null) writer.WriteNullValue(); else writer.WriteStringValue(value);
    }
}

public static class ReplayJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new DrawEntryConverter(), new NumberOrStringConverter() }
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
