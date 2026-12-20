using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// 存量卡清洗·原位版（负责人 2026-12-20：「现在进行重构，在代价最小的时候」）：给 LeagueCards.cs 里
// register(...) 旧式登记的卡，在它的 Configure 方法上原位注入 [LeagueCard("ID", dbf, Version = "fp")]
// 指纹钉（Corrected 卡取校正行），并删掉已转换的那几条 register 行。不搬文件、不改命名空间、不拆成员——
// 整类搬移会把跨命名空间引用网和 CORE 重印的双属性（StandardCard+LeagueCard）全部牵动，2026-12-20
// 实测 3,932 个编译错；原位注入只动两处：方法前的属性行、LeagueCards 的对应行。
// 留册不动：lambda / const-id / 多行 register；facts 里没有行（无 fp）的卡按 AGENTS.md 留 register；
// 方法已带 [LeagueCard] 或找不到的：如实报告留人工。文件改名（单卡文件归位 <ID>.cs）是后续零风险一步。
// 幂等：转过的 id 不再出现在 register 行。--dry-run 只分类不落盘。
// 用法: dotnet run --project tools/league/cardgen/LegacyConvert -- [仓库根] [--dry-run]
internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var argv = args.ToList();
        var dry = argv.Remove("--dry-run");
        var root = argv.Count > 0 ? Path.GetFullPath(argv[0]) : GitRoot();
        var setsDir = Path.Combine(root, "engine/SabberStoneCore/src/CardSets/Client/Sets");
        var league = Path.Combine(setsDir, "League");
        var cardsPath = Path.Combine(league, "LeagueCards.cs");

        var wild = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "facts/league/wild.json")))
            .RootElement.GetProperty("overlay").GetProperty("cards").EnumerateArray()
            .ToDictionary(r => r.GetProperty("id").GetString()!, r => r);
        var patch = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "facts/league/wild-patch.json")))
            .RootElement.GetProperty("overlay").GetProperty("cards").EnumerateArray()
            .ToDictionary(r => r.GetProperty("id").GetString()!, r => r);

        // CardSets 全部源文件解析成树（按类的索引只用于归属报告）。
        var files = Directory.EnumerateFiles(setsDir, "*.cs", SearchOption.AllDirectories).OrderBy(p => p)
            .ToDictionary(p => p, p => File.ReadAllText(p));
        var classIndex = new Dictionary<string, (string Path, SyntaxTree Tree, ClassDeclarationSyntax Node)>();
        foreach (var (path, text) in files)
            foreach (var c in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes()
                         .OfType<ClassDeclarationSyntax>())
                classIndex.TryAdd(c.Identifier.ValueText, (path, c.SyntaxTree, c));

        // 解析 LeagueCards.cs 的 register 调用：参数齐且目标是 Class.Method 的才转，其余留册。
        var targets = new List<(Microsoft.CodeAnalysis.Text.TextSpan StmtSpan, int Line, string Id, string Class, string Method)>();
        var kept = new List<(string Id, string Reason)>();
        foreach (var call in CSharpSyntaxTree.ParseText(files[cardsPath]).GetRoot().DescendantNodes()
                     .OfType<InvocationExpressionSyntax>()
                     .Where(i => i.Expression is IdentifierNameSyntax id && id.Identifier.ValueText == "register"))
        {
            var stmt = call.Ancestors().OfType<ExpressionStatementSyntax>().First();
            var stmtText = stmt.ToString();
            var a = call.ArgumentList.Arguments;
            if (a.Count != 3 || a[1].Expression is not LiteralExpressionSyntax idLit
                || idLit.Token.Value is not string cid
                || a[2].Expression is not MemberAccessExpressionSyntax target
                || target.Expression is not IdentifierNameSyntax clsId)
            {
                kept.Add((stmtText[..Math.Min(56, stmtText.Length)],
                    "lambda / const-id / multi-line; keeps its register line"));
                continue;
            }
            targets.Add((stmt.FullSpan, LineOf(stmt.SyntaxTree, stmt.SpanStart), cid,
                clsId.Identifier.ValueText, target.Name.Identifier.ValueText));
        }

        // 定位每个 (class, method) 的声明：全 CardSets 扫描，同名成员按「首个未带 [LeagueCard] 的」取。
        // 家族多卡共用一个方法：第一张卡挂属性，其余卡生成转发包装方法（一个 LeagueCard 属性只能注册一张卡）。
        var lineInserts = new Dictionary<string, SortedDictionary<int, List<string>>>();
        var cardsConverted = new List<Microsoft.CodeAnalysis.Text.TextSpan>();   // 已转换的 register 语句跨度
        var converted = new List<string>();
        var skippedList = new List<(string Id, string Reason)>();
        var claimed = new HashSet<(string Path, int Line)>();
        var methodEnd = new Dictionary<(string Path, int Line), int>();
        foreach (var (stmtSpan, _, cid, cls, method) in targets)
        {
            if (!wild.TryGetValue(cid, out var row) || !row.TryGetProperty("fp", out var fpEl))
            {
                kept.Add((cid, "no facts row / no fp; keeps its register line"));
                continue;
            }
            if (!classIndex.TryGetValue(cls, out var hit))
            {
                skippedList.Add((cid, $"class {cls} not found under CardSets"));
                continue;
            }
            var (path, srcTree, cnode) = hit;
            var mnode = cnode.Members.OfType<MethodDeclarationSyntax>()
                .FirstOrDefault(x => x.Identifier.ValueText == method
                    && !x.AttributeLists.Any(al => al.ToString().Contains("LeagueCard")));
            if (mnode == null)
            {
                skippedList.Add((cid, $"method {cls}.{method}(Card) not found under CardSets"));
                continue;
            }
            var text = files[path];
            var tree = mnode.SyntaxTree;
            var methodLine = LineOf(tree, mnode.SpanStart);
            var methodEndLine = LineOf(tree, mnode.Span.End);
            var ns = mnode.Ancestors().OfType<NamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString() ?? "";
            var attrName = ns == "SabberStoneCore.CardSets.Client.Sets.League"
                ? "LeagueCard"
                : "SabberStoneCore.CardSets.Client.Sets.League.LeagueCard";
            var version = fpEl.GetString()!;
            if (patch.TryGetValue(cid, out var prow)) version = prow.GetProperty("fp").GetString()!;
            var corrected = patch.ContainsKey(cid) ? ", Corrected = true" : "";
            lineInserts.TryAdd(path, new SortedDictionary<int, List<string>>());
            var inserts = lineInserts[path];
            if (claimed.Add((path, methodLine)))
            {
                var indent = IndentOf(text, mnode.SpanStart);
                inserts.TryAdd(methodLine, new List<string>());
                inserts[methodLine].Add(indent + $"// 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 {version}）。");
                inserts[methodLine].Add(indent + $"[{attrName}(\"{cid}\", {row.GetProperty("dbf").GetInt32()}, Version = \"{version}\"{corrected})]");
                converted.Add($"{cid} <- {Path.GetFileName(path)}:{cls}.{method}");
            }
            else
            {
                // 家族第 N 张卡共用方法：生成转发包装（每卡一个方法 + 各自的属性钉）。
                var idsafe = Regex.Replace(cid, @"[^A-Za-z0-9]", "");
                var wname = "Configure_" + idsafe;
                var wrapper = $"        internal static void {wname}(Card card) => {method}(card);";
                inserts.TryAdd(methodEndLine + 1, new List<string>());
                inserts[methodEndLine + 1].Add($"        // {cid} 与上一张卡共用行为：转发包装，指纹钉 {version}。");
                inserts[methodEndLine + 1].Add($"        [{attrName}(\"{cid}\", {row.GetProperty("dbf").GetInt32()}, Version = \"{version}\"{corrected})]");
                inserts[methodEndLine + 1].Add(wrapper);
                converted.Add($"{cid} <- {Path.GetFileName(path)}:{cls}.{method} (wrapper {wname})");
            }
            cardsConverted.Add(stmtSpan);
        }

        // 应用：按行插入（从后往前不挪位）+ LeagueCards 已转换行删除。
        foreach (var (path, perLine) in lineInserts)
        {
            var lines = new List<string>(files[path].Split('\n'));
            foreach (var kv in perLine.OrderByDescending(k => k.Key))
                lines.InsertRange(kv.Key, kv.Value);
            if (!dry) File.WriteAllText(path, string.Join("\n", lines), Encoding.UTF8);
        }
        var cardsText = files[cardsPath];
        foreach (var span in cardsConverted.OrderByDescending(s => s.Start))
            cardsText = cardsText.Remove(span.Start, span.Length);
        if (!dry) File.WriteAllText(cardsPath, Tidy(cardsText), Encoding.UTF8);

        Console.WriteLine($"cards converted: {converted.Count}, register lines removed: {cardsConverted.Count}, "
            + $"kept lines: {kept.Count}"
            + (dry ? "  (dry run)" : ""));
        foreach (var c in converted.Take(8)) Console.WriteLine("  + " + c);
        if (converted.Count > 8) Console.WriteLine($"  … and {converted.Count - 8} more");
        foreach (var (id, why) in kept) Console.WriteLine("  = " + id + ": " + why);
        foreach (var (id, why) in skippedList) Console.WriteLine("  ! " + id + ": " + why);
        return 0;

        static string GitRoot()
        {
            var dir = Directory.GetCurrentDirectory();
            while (dir != null && !File.Exists(Path.Combine(dir, "facts", "league", "wild.json")))
                dir = Path.GetDirectoryName(dir)!;
            return dir ?? Directory.GetCurrentDirectory();
        }
        static int LineOf(SyntaxTree tree, int pos) => tree.GetText().Lines.IndexOf(pos);
        static int LineStart(string text, int pos) => text.LastIndexOf('\n', Math.Max(pos - 1, 0)) + 1;
        static string IndentOf(string text, int pos)
        {
            var start = LineStart(text, pos);
            var spaces = 0;
            while (start + spaces < text.Length && text[start + spaces] == ' ') spaces++;
            return text.Substring(start, spaces);
        }
        static string Tidy(string text) => Regex.Replace(text, @"(\r?\n){3,}", "\n\n").TrimEnd() + "\n";
    }
}
