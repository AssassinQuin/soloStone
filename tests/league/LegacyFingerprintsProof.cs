using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// 旧式登记（LeagueCards.cs 的 register / registerId 行，2026-12-12 之前的标准）的指纹基线闸：这些卡没有
// [LeagueCard] 的 Version 钉，卡表一变没人知道——2026-12-20 的 TID_714 那类「行漂了、proof 还
// 钉着旧值」就是它。基线 facts/league/legacy-fingerprints.json 由
// tools/league/cardgen/legacy_fp.py 生成（全部转标准单卡文件是 C2 生成器的活，另批做）；
// 2026-12-20 LegacyConvert 把 459 条旧式登记转成 [LeagueCard] 后旧的 333 行基线已经过期，这里重算成
// 当前还在 LeagueCards.cs 里的旧式登记（字符串字面量、类常量、字符串数组三种写法都要解析）。
// 2026-12-20 晚旧式登记全部转成 [LeagueCard] 后 LeagueCards.cs 删除：文件不在即 0 条旧式登记，
// 基线是空表；以后若又写出登记表，检查照旧抓未入基线的 id。
// 这条 proof 比对全部带 fp 的卡表行（wild.json，加上基文件里刷新过的行）：
// 行了但基线没有（新登记忘了重算）、基线有但行变了（卡表漂移，行为要复核）、基线有但行没了。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LegacyFingerprintsProof
{
    private static readonly Regex CallPattern = new Regex(@"\b(register(?:Id)?)\s*\(", RegexOptions.Compiled);
    private static readonly Regex StringLiteralPattern = new Regex("^\"([A-Za-z0-9_]+)\"$", RegexOptions.Compiled);
    private static readonly Regex ConstRefPattern = new Regex(@"^([A-Za-z_]\w*)\.([A-Za-z_]\w*)$", RegexOptions.Compiled);
    private static readonly Regex ArrayRefPattern = new Regex(@"^([A-Za-z_]\w*)\.([A-Za-z_]\w*)\[i\]$", RegexOptions.Compiled);

    [GroupProof("legacy-fingerprints")]
    internal static void Run()
    {
        var root = FindRepoRoot();
        var baseline = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(root, "facts", "league", "legacy-fingerprints.json")));
        var rows = new Dictionary<string, string>();
        foreach (string file in new[] { Path.Combine(root, "facts", "league", "wild.json"),
                                        Path.Combine(root, "facts", "violet-hold-2026-09.json") })
        {
            if (!File.Exists(file)) continue;
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            // 联赛定义文件只有 overlay 段；基文件带主体段，刷新过的行（带 fp）两边都算。
            foreach (var section in new[] { "overlay", "cards" })
            {
                if (!doc.RootElement.TryGetProperty(section, out var node)) continue;
                var cards = section == "overlay"
                    ? node.GetProperty("cards").EnumerateArray() : node.EnumerateArray();
                foreach (var card in cards)
                {
                    var id = card.GetProperty("id").GetString();
                    if (card.TryGetProperty("fp", out var fp) && fp.ValueKind == JsonValueKind.String)
                        rows[id] = fp.GetString();
                }
            }
        }
        var (oldStyleIds, unresolved) = OldStyleRegisteredIds(root);

        var drifted = baseline.Where(kv => rows.TryGetValue(kv.Key, out var fp) && fp != kv.Value).ToList();
        var missing = baseline.Keys.Where(id => !rows.ContainsKey(id)).ToList();
        var unregistered = oldStyleIds.Where(id => rows.ContainsKey(id) && !baseline.ContainsKey(id)).ToList();
        Check(unresolved.Count == 0,
            "every old-style registration id resolves: " + string.Join("; ", unresolved));
        Check(drifted.Count == 0,
            "no legacy registration's fingerprint drifted: " + string.Join("; ",
                drifted.Select(kv => $"{kv.Key}: {kv.Value} -> {rows[kv.Key]} (the card table changed, review the behaviour)")));
        Check(missing.Count == 0, "every baselined id still has a row: " + string.Join(", ", missing));
        Check(unregistered.Count == 0,
            "no new register id is missing from the baseline (rerun cardgen/legacy_fp.py): " + string.Join(", ", unregistered));
        Console.WriteLine($"PASS legacy fingerprints: {baseline.Count} old-style registrations pinned to their card-table rows");
    }

    // LeagueCards.cs 里 register / registerId 的每一行都解析出卡牌 id；解析不了要显性报出来。
    private static (List<string> Ids, List<string> Unresolved) OldStyleRegisteredIds(string root)
    {
        string leagueDirectory = Path.Combine(root, "engine", "SabberStoneCore", "src", "CardSets", "Client", "Sets", "League");
        string cardsFile = Path.Combine(leagueDirectory, "LeagueCards.cs");
        // 旧式登记表已清空删除：没有文件就没有旧式登记，不报错；有文件就照旧逐行解析。
        if (!File.Exists(cardsFile))
            return (new List<string>(), new List<string>());
        string text = StripComments(File.ReadAllText(cardsFile));
        var bodies = LoadClassBodies(leagueDirectory);
        var ids = new List<string>();
        var seen = new HashSet<string>();
        var unresolved = new List<string>();
        foreach (Match call in CallPattern.Matches(text))
        {
            string kind = call.Groups[1].Value;
            var args = SplitArguments(InvocationArguments(text, call.Index + call.Length - 1));
            string expr = kind == "registerId"
                ? (args.Count > 0 ? args[0] : "")
                : (args.Count > 1 ? args[1] : "");
            foreach (string id in ResolveRegisteredId(expr, bodies, unresolved))
                if (seen.Add(id))
                    ids.Add(id);
        }
        return (ids, unresolved);
    }

    // id 的三种写法：字符串字面量；类里的字符串常量（Class.Member）；类里的字符串数组（Class.Array[i]）。
    private static IEnumerable<string> ResolveRegisteredId(string expr, Dictionary<string, string> bodies, List<string> unresolved)
    {
        expr = expr.Trim();
        var literal = StringLiteralPattern.Match(expr);
        if (literal.Success)
            return new[] { literal.Groups[1].Value };
        var array = ArrayRefPattern.Match(expr);
        if (array.Success)
        {
            string cls = array.Groups[1].Value;
            string member = array.Groups[2].Value;
            if (!bodies.TryGetValue(cls, out string body))
            {
                unresolved.Add(expr + " (class " + cls + " not found)");
                return Array.Empty<string>();
            }
            var found = Regex.Match(body,
                @"\bstring\[\]\s+" + Regex.Escape(member) + @"\s*=\s*(?:new\s*(?:string)?\[\]\s*)?\{([^}]*)\}",
                RegexOptions.Singleline);
            if (!found.Success)
            {
                unresolved.Add(expr + " (string array not found)");
                return Array.Empty<string>();
            }
            var ids = new List<string>();
            foreach (Match id in Regex.Matches(found.Groups[1].Value, "\"([A-Za-z0-9_]+)\""))
                ids.Add(id.Groups[1].Value);
            if (ids.Count == 0)
                unresolved.Add(expr + " (empty string array)");
            return ids;
        }
        var constant = ConstRefPattern.Match(expr);
        if (constant.Success)
        {
            string cls = constant.Groups[1].Value;
            string member = constant.Groups[2].Value;
            if (!bodies.TryGetValue(cls, out string body))
            {
                unresolved.Add(expr + " (class " + cls + " not found)");
                return Array.Empty<string>();
            }
            var found = Regex.Match(body,
                @"\bstring\s+" + Regex.Escape(member) + @"\s*=\s*""([A-Za-z0-9_]+)""");
            if (!found.Success)
            {
                unresolved.Add(expr + " (string constant not found)");
                return Array.Empty<string>();
            }
            return new[] { found.Groups[1].Value };
        }
        unresolved.Add(expr + " (unrecognized id expression)");
        return Array.Empty<string>();
    }

    // 把 League 目录里的每个类体按大括号配平切出来，用来查常量和数组。
    private static Dictionary<string, string> LoadClassBodies(string leagueDirectory)
    {
        var bodies = new Dictionary<string, string>();
        foreach (string file in Directory.EnumerateFiles(leagueDirectory, "*.cs", SearchOption.AllDirectories))
        {
            string text = StripComments(File.ReadAllText(file));
            foreach (Match match in Regex.Matches(text, @"\bclass\s+([A-Za-z_]\w*)\b"))
            {
                int open = text.IndexOf('{', match.Index + match.Length);
                if (open < 0) continue;
                int close = FindMatchingBrace(text, open);
                if (close > open)
                    bodies.TryAdd(match.Groups[1].Value, text.Substring(open + 1, close - open - 1));
            }
        }
        return bodies;
    }

    private static int FindMatchingBrace(string text, int openBrace)
    {
        int depth = 0;
        bool inString = false;
        for (int i = openBrace; i < text.Length; i++)
        {
            char c = text[i];
            if (inString)
            {
                if (c == '\\') i++;
                else if (c == '"') inString = false;
                continue;
            }
            if (c == '"')
            {
                inString = true;
                continue;
            }
            if (c == '{')
                depth++;
            else if (c == '}')
            {
                depth--;
                if (depth == 0) return i;
            }
        }
        return -1;
    }

    private static string InvocationArguments(string text, int openParen)
    {
        int depth = 0;
        bool inString = false;
        for (int i = openParen; i < text.Length; i++)
        {
            char c = text[i];
            if (inString)
            {
                if (c == '\\') i++;
                else if (c == '"') inString = false;
            }
            else if (c == '"')
                inString = true;
            else if (c == '(')
                depth++;
            else if (c == ')')
            {
                depth--;
                if (depth == 0)
                    return text.Substring(openParen + 1, i - openParen - 1);
            }
        }
        throw new InvalidOperationException("unbalanced register call in LeagueCards.cs");
    }

    private static List<string> SplitArguments(string inner)
    {
        var args = new List<string>();
        int depth = 0;
        bool inString = false;
        int start = 0;
        for (int i = 0; i < inner.Length; i++)
        {
            char c = inner[i];
            if (inString)
            {
                if (c == '\\') i++;
                else if (c == '"') inString = false;
                continue;
            }
            if (c == '"')
            {
                inString = true;
                continue;
            }
            if (c == '(' || c == '[' || c == '{')
                depth++;
            else if (c == ')' || c == ']' || c == '}')
                depth--;
            else if (c == ',' && depth == 0)
            {
                args.Add(inner.Substring(start, i - start).Trim());
                start = i + 1;
            }
        }
        args.Add(inner.Substring(start).Trim());
        return args;
    }

    // 去掉 // 与 /* */ 注释；字符串字面量原样保留（后面的配平与解析还要用）。
    private static string StripComments(string text)
    {
        var output = new StringBuilder(text.Length);
        string state = "code";
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            char next = i + 1 < text.Length ? text[i + 1] : '\0';
            if (state == "code")
            {
                if (c == '/' && next == '/')
                {
                    state = "line";
                    i++;
                }
                else if (c == '/' && next == '*')
                {
                    state = "block";
                    i++;
                }
                else if (c == '"')
                {
                    state = "string";
                    output.Append(c);
                }
                else if (c == '\'')
                {
                    state = "char";
                    output.Append(c);
                }
                else
                    output.Append(c);
            }
            else if (state == "line")
            {
                if (c == '\n')
                {
                    state = "code";
                    output.Append(c);
                }
            }
            else if (state == "block")
            {
                if (c == '*' && next == '/')
                {
                    state = "code";
                    i++;
                }
            }
            else
            {
                output.Append(c);
                if (c == '\\' && i + 1 < text.Length)
                    output.Append(text[++i]);
                else if ((state == "string" && c == '"') || (state == "char" && c == '\''))
                    state = "code";
            }
        }
        return output.ToString();
    }

    private static string FindRepoRoot()
    {
        var dir = Directory.GetCurrentDirectory();
        while (dir != null && !File.Exists(Path.Combine(dir, "facts", "league", "wild.json")))
            dir = Directory.GetParent(dir)?.FullName;
        return dir ?? Directory.GetCurrentDirectory();
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
}
