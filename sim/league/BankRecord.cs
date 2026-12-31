using System.Text.Json;
using System.Text.Json.Nodes;

namespace LeagueSim;

/// <summary>题库文件（solostone-tactical-bank/1）读不合格：消息逐条列出，一次报全，和 Python 的校验器一个口径。</summary>
public sealed class BankFormatException : Exception
{
    public IReadOnlyList<string> Problems { get; }
    internal BankFormatException(IReadOnlyList<string> problems) : base(string.Join("; ", problems)) => Problems = problems;
}

/// <summary>一条反事实改动 <c>{field, from, to}</c>：field 的路径写法、取值类型和能改什么在 <see cref="BankChanges"/>。</summary>
public sealed class BankChange
{
    public string Field;
    public JsonNode From;
    public JsonNode To;
    public override string ToString() => $"{Field}: {From?.ToJsonString() ?? "null"} -> {To?.ToJsonString() ?? "null"}";
}

/// <summary>题库的一条记录：键名与 Python 校验器一致，缺键、错型带题号报错；运行时只读它定位局面和目标。</summary>
public sealed class BankRecord
{
    public const string Format = "solostone-tactical-bank/1";
    public const string ResultsFormat = "solostone-tactical-results/1";

    public JsonObject Node;                 // 这条记录的 JSON 节点（--fill-legal 回写 legal 用）
    public string Id;
    public string Archetype;
    public string Polarity;
    public string PositionKind;             // replay-record / engine-record / synthetic
    public string File;                     // 记录文件；synthetic 为 null
    public int Step;                        // record.steps 下标；换牌 -1
    public int Seat;
    public string Builder;
    public JsonObject Params = new JsonObject();
    public string RulesVersion;
    public JsonObject DeckVersion;
    public JsonObject DeckFamily;
    public int Seed;
    public JsonArray Legal;                 // 题库里的 legal 原样（null = 还没回填）
    public JsonObject Stochastic;           // {seeds, hits}；确定性题 null
    public int TimeBudgetMs;
    public string GoalKind;                 // lethal / survive / hold / defend / otk / mulligan
    public string Judge;
    public JsonObject GoalParams = new JsonObject();
    public string Pair;
    public List<BankChange> Changes = new();
    public List<string[]> Solutions = new();
    public string Split;
    public bool IsNegative => Polarity == "negative";
    public bool StochasticRun => Stochastic != null;

    /// <summary>goal.params 里的整数参数，没写取缺省。</summary>
    public int Param(string name, int fallback) =>
        GoalParams.TryGetPropertyValue(name, out var node) && node is JsonValue v && v.GetValueKind() == JsonValueKind.Number
            ? v.GetValue<int>() : fallback;

    /// <summary>goal.params 里的布尔参数，没写（或不是 true/false）取缺省。</summary>
    public bool Param(string name, bool fallback)
    {
        if (!GoalParams.TryGetPropertyValue(name, out var node) || node is not JsonValue v) return fallback;
        return v.GetValueKind() switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => fallback,
        };
    }

    /// <summary>goal.params 里的字符串清单参数（如留解牌的 answer），没写是空。</summary>
    public List<string> ParamList(string name) =>
        GoalParams.TryGetPropertyValue(name, out var node) && node is JsonArray array
            ? array.Where(n => n is JsonValue v && v.GetValueKind() == JsonValueKind.String).Select(n => (string)n).ToList()
            : new List<string>();

    /// <summary>goal.params 里的字符串参数，没写是 null。</summary>
    public string Param(string name) =>
        GoalParams.TryGetPropertyValue(name, out var node) && node is JsonValue v && v.GetValueKind() == JsonValueKind.String
            ? (string)v : null;
}

/// <summary>
/// 题库文件与结果文件的读写。读只认 Python 校验器认的那几个键（未知键照样报错，免得两边对格式的理解漂开）；
/// 写出的 JSON 键序固定、不转义非 ASCII，Python 的严格读法（拒 NaN、拒重复键）读得回来。
/// </summary>
public static class BankJson
{
    private static readonly string[] RecordKeys =
    {
        "id", "archetype", "polarity", "position", "rules_version", "deck_version", "deck_family", "seed", "legal",
        "time_budget_ms", "goal", "pair", "changes", "solutions", "stochastic", "isolation",
    };
    private static readonly string[] PositionKeys = { "kind", "file", "step", "seat", "builder", "params" };
    private static readonly string[] GoalKeys = { "kind", "judge", "params" };
    private static readonly string[] ChangeKeys = { "field", "from", "to" };
    private static readonly string[] IsolationKeys = { "split", "variant_of", "reviewed_failures" };
    private static readonly string[] StochasticKeys = { "seeds", "hits" };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true, IndentSize = 1, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>读一份题库文件：格式串、记录的键与类型全部核过，有一处不对就整体拒；root 是整份文件的节点，回写 legal 用。</summary>
    public static List<BankRecord> LoadBank(string path, out JsonObject root)
    {
        JsonNode parsed;
        try { parsed = JsonNode.Parse(File.ReadAllText(path)); }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            root = null;
            throw new BankFormatException(new[] { $"{Path.GetFileName(path)}: cannot read the bank ({error.Message})" });
        }
        var problems = new List<string>();
        var records = new List<BankRecord>();
        var bank = root = Object(parsed, "bank", problems);
        if (bank != null)
        {
            Keys(bank, new[] { "format", "records" }, "bank", problems);
            string format = String(bank, "format", "bank", problems);
            if (format != null && format != BankRecord.Format) problems.Add($"bank.format: expected '{BankRecord.Format}', got '{format}'");
            if (bank.TryGetPropertyValue("records", out var list) && list != null)
            {
                if (list is JsonArray array)
                    for (int i = 0; i < array.Count; i++)
                    {
                        var record = ReadRecord(array[i], $"records[{i}]", problems);
                        if (record != null) records.Add(record);
                    }
                else problems.Add("bank.records: not a list");
            }
        }
        if (problems.Count != 0) throw new BankFormatException(problems);
        return records;
    }

    /// <summary>把题库写回去（--fill-legal 改过 legal 之后）：只动 legal 的值，其余节点原样。</summary>
    public static void WriteBank(string path, JsonNode bank) =>
        File.WriteAllText(path, bank.ToJsonString(WriteOptions) + "\n");

    private static BankRecord ReadRecord(JsonNode node, string where, List<string> problems)
    {
        var o = Object(node, where, problems);
        if (o == null) return null;
        int before = problems.Count;
        Keys(o, RecordKeys, where, problems);
        var r = new BankRecord { Node = o };
        r.Id = String(o, "id", where, problems);
        r.Archetype = String(o, "archetype", where, problems);
        r.Polarity = String(o, "polarity", where, problems);
        r.RulesVersion = String(o, "rules_version", where, problems);
        r.Seed = Int(o, "seed", where, problems);
        r.TimeBudgetMs = Int(o, "time_budget_ms", where, problems);
        r.Pair = StringOrNull(o, "pair", where, problems);
        r.DeckVersion = Object(At(o, "deck_version", where, problems), where + ".deck_version", problems);
        r.DeckFamily = Object(At(o, "deck_family", where, problems), where + ".deck_family", problems);
        r.Legal = Array(At(o, "legal", where, problems, nullable: true), where + ".legal", problems);
        if (r.Legal != null)
            for (int i = 0; i < r.Legal.Count; i++)
                if (r.Legal[i] is not JsonValue v || v.GetValueKind() != JsonValueKind.String)
                    problems.Add($"{where}.legal[{i}]: not a string");
        r.Stochastic = Object(At(o, "stochastic", where, problems, nullable: true), where + ".stochastic", problems);
        if (r.Stochastic != null)
        {
            Keys(r.Stochastic, StochasticKeys, where + ".stochastic", problems);
            Int(r.Stochastic, "seeds", where + ".stochastic", problems);
            Int(r.Stochastic, "hits", where + ".stochastic", problems);
        }

        var position = Object(At(o, "position", where, problems), where + ".position", problems);
        if (position != null)
        {
            string pw = where + ".position";
            Keys(position, PositionKeys, pw, problems);
            r.PositionKind = String(position, "kind", pw, problems);
            r.File = StringOrNull(position, "file", pw, problems);
            int? step = IntOrNull(position, "step", pw, problems);
            r.Step = step ?? -1;
            r.Seat = Int(position, "seat", pw, problems);
            r.Builder = StringOrNull(position, "builder", pw, problems);
            r.Params = Object(At(position, "params", pw, problems), pw + ".params", problems) ?? new JsonObject();
            switch (r.PositionKind)
            {
                case "synthetic" when r.Builder == null: problems.Add($"{pw}.builder: a synthetic position names a builder"); break;
                case "replay-record" or "engine-record" when r.File == null || step == null:
                    problems.Add($"{pw}: a {r.PositionKind} position needs file and step"); break;
                case "replay-record" or "engine-record" when step < -1: problems.Add($"{pw}.step: below -1"); break;
            }
            if (r.Seat is not (1 or 2)) problems.Add($"{pw}.seat: '{r.Seat}' is not 1 or 2");
        }

        var goal = Object(At(o, "goal", where, problems), where + ".goal", problems);
        if (goal != null)
        {
            string gw = where + ".goal";
            Keys(goal, GoalKeys, gw, problems);
            r.GoalKind = String(goal, "kind", gw, problems);
            r.Judge = String(goal, "judge", gw, problems);
            r.GoalParams = Object(At(goal, "params", gw, problems), gw + ".params", problems) ?? new JsonObject();
        }

        if (o.TryGetPropertyValue("changes", out var changes) && changes != null)
        {
            if (changes is JsonArray array)
                for (int i = 0; i < array.Count; i++)
                {
                    string cw = $"{where}.changes[{i}]";
                    var c = Object(array[i], cw, problems);
                    if (c == null) continue;
                    Keys(c, ChangeKeys, cw, problems);
                    c.TryGetPropertyValue("from", out var from);
                    c.TryGetPropertyValue("to", out var to);
                    r.Changes.Add(new BankChange { Field = String(c, "field", cw, problems), From = from, To = to });
                }
            else problems.Add($"{where}.changes: not a list");
        }
        if (o.TryGetPropertyValue("solutions", out var solutions) && solutions != null)
        {
            if (solutions is JsonArray routes)
                for (int i = 0; i < routes.Count; i++)
                {
                    string sw = $"{where}.solutions[{i}]";
                    var route = Array(routes[i], sw, problems);
                    if (route == null) continue;
                    var keys = new List<string>();
                    for (int j = 0; j < route.Count; j++)
                    {
                        if (route[j] is JsonValue v && v.GetValueKind() == JsonValueKind.String) keys.Add((string)v);
                        else problems.Add($"{sw}[{j}]: not a string");
                    }
                    r.Solutions.Add(keys.ToArray());
                }
            else problems.Add($"{where}.solutions: not a list");
        }
        var isolation = Object(At(o, "isolation", where, problems), where + ".isolation", problems);
        if (isolation != null)
        {
            string iw = where + ".isolation";
            Keys(isolation, IsolationKeys, iw, problems);
            r.Split = String(isolation, "split", iw, problems);
            StringOrNull(isolation, "variant_of", iw, problems);
            Int(isolation, "reviewed_failures", iw, problems);
        }
        return problems.Count == before ? r : null;
    }

    // —— 节点取值：类型不对就记一条，返回 null/0 让后面接着读 ——

    // JSON 的 null 在节点里是 C# null 或一个值种类为 Null 的 JsonValue（看节点是解析来的还是程序拼的），两种都按「写了 null」读。
    internal static bool IsNull(JsonNode node) =>
        node == null || (node is JsonValue v && v.GetValueKind() == JsonValueKind.Null);

    private static JsonNode At(JsonObject o, string key, string where, List<string> problems, bool nullable = false)
    {
        if (!o.TryGetPropertyValue(key, out var node))
        {
            problems.Add($"{where}: missing key '{key}'");
            return null;
        }
        if (IsNull(node))
        {
            if (!nullable) problems.Add($"{where}.{key}: must not be null");
            return null;
        }
        return node;
    }

    private static JsonObject Object(JsonNode node, string where, List<string> problems)
    {
        if (node == null) return null;
        if (node is JsonObject o) return o;
        problems.Add($"{where}: not an object");
        return null;
    }

    private static JsonArray Array(JsonNode node, string where, List<string> problems)
    {
        if (node == null) return null;
        if (node is JsonArray a) return a;
        problems.Add($"{where}: not a list");
        return null;
    }

    private static string String(JsonObject o, string key, string where, List<string> problems)
    {
        var node = At(o, key, where, problems);
        if (node == null) return null;
        if (node is JsonValue v && v.GetValueKind() == JsonValueKind.String) return (string)v;
        problems.Add($"{where}.{key}: not a string");
        return null;
    }

    private static string StringOrNull(JsonObject o, string key, string where, List<string> problems)
    {
        if (!o.TryGetPropertyValue(key, out var node)) { problems.Add($"{where}: missing key '{key}'"); return null; }
        if (IsNull(node)) return null;
        if (node is JsonValue v && v.GetValueKind() == JsonValueKind.String) return (string)v;
        problems.Add($"{where}.{key}: not a string or null");
        return null;
    }

    private static int Int(JsonObject o, string key, string where, List<string> problems)
    {
        var node = At(o, key, where, problems);
        if (node == null) return 0;
        if (node is JsonValue v && v.GetValueKind() == JsonValueKind.Number && v.GetValue<decimal>() == Math.Truncate(v.GetValue<decimal>()))
            return v.GetValue<int>();
        problems.Add($"{where}.{key}: not an integer");
        return 0;
    }

    private static int? IntOrNull(JsonObject o, string key, string where, List<string> problems)
    {
        if (!o.TryGetPropertyValue(key, out var node)) { problems.Add($"{where}: missing key '{key}'"); return null; }
        if (IsNull(node)) return null;
        if (node is JsonValue v && v.GetValueKind() == JsonValueKind.Number && v.GetValue<decimal>() == Math.Truncate(v.GetValue<decimal>()))
            return v.GetValue<int>();
        problems.Add($"{where}.{key}: not an integer or null");
        return null;
    }

    private static void Keys(JsonObject o, string[] allowed, string where, List<string> problems)
    {
        foreach (string key in o.Select(p => p.Key))
            if (!allowed.Contains(key)) problems.Add($"{where}: unknown key '{key}'");
    }

    /// <summary>一个整数或布量的 JSON 值（反事实的 from/to）。</summary>
    internal static JsonNode Value(int number) => JsonValue.Create(number);

    /// <summary>写结果文件：键序照 K5-BANK 第 3 节，runs 的顺序就是跑的顺序。</summary>
    public static string ResultsJson(string bankPath, IEnumerable<JsonObject> runs)
    {
        var root = new JsonObject
        {
            ["format"] = BankRecord.ResultsFormat,
            ["bank"] = bankPath,
            ["runs"] = new JsonArray(runs.Select(run => (JsonNode)run).ToArray()),
        };
        return root.ToJsonString(WriteOptions) + "\n";
    }
}
