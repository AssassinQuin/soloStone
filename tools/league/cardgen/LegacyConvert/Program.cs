using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// 存量卡清洗·原位版：给 LeagueCards.cs 里
// 旧式登记（register / registerId）的卡，在它的 Configure 方法上原位注入 [LeagueCard("ID", dbf, Version = "fp")]
// 指纹钉（校正过的卡取基文件里刷新过的行），并删掉已转换的那几条登记行。不搬文件、不改命名空间、不拆成员——
// 整类搬移会把跨命名空间引用网和 CORE 重印的双属性（StandardCard+LeagueCard）全部牵动（实测 3,932 个编译错）；
// 原位注入只动两处：方法前的属性行、LeagueCards 的对应行。
// 处理的形态：
//   - 字面 id + Class.Method（原有形态）；
//   - registerId("ID", Class.Method)：取基文件里刷新过的行（dbf + fp）；卡表是唯一数据源，属性不带 Corrected；
//   - const / static readonly 字符串字段作 id（如 Class.Field）；方法目标支持带命名空间前缀的
//     Sets.FirstFlame.Configure（取最后两段作类名 + 方法名，类名按简单类名查 classIndex）；
//   - lambda 登记（card => ...）且 id 在 wild.json 有 overlay fp 行：生成新文件
//     Sets/League/<ID>.cs（类名 LeagueCard_<ID>，冲突时加序号），方法体是 lambda 体，删掉登记行；
//   - 无人机拆解器那张 for 循环（8 个火花机器人代币）：从源码解析类里 string[] / int[] 字段初始化器，
//     每个 id 生成一份 <ID>.cs（card => card.Implemented = true），删掉整个 for 语句；
//   - lambda / 字段里的 id 没有 wild overlay fp 行（自带定义的卡）：按 AGENTS.md 保留登记行并报告。
// 留册不动：lambda / const-id / 多行 register 里解析不了的；facts 里没有行（无 fp）的卡按 AGENTS.md 留 register；
// 方法已带 [LeagueCard] 或找不到的：如实报告留人工。幂等：转过的 id 不再出现在 register 行，第二次运行是空操作。
// --dry-run 只分类不落盘。--rename-single：单卡文件归位（文件里只有一个 LeagueCard 属性和一个类，
// 文件名不是 <ID>.cs 时改名为 <ID>.cs；只改文件名，命名空间和类不变；同样支持 --dry-run）。
// --base-rows：把无卡表行的基础定义卡登记（register 行）改写成不带 Version 的 [LeagueCard("ID", dbf)]
// （反射自动登记）；全部处理完删掉 LeagueCards.cs 和 EffectModules 里的 Apply 调用；支持 --dry-run。
// --prune-consts：删掉 Sets/League 里没人引用的登记用常量（const / static readonly int、string 及数组），
// 用 Roslyn 整个仓库的标识符计数判断，只删声明处那一个成员；支持 --dry-run。
// --literal-ids：把 LeagueCard 属性首参引用的同类 const string 标识符原位替换为字符串字面量；支持 --dry-run。
// --unify-registrations：按 TSV 在 CardSets 原位统一 StandardCard / LeagueCard 属性；整批校验后才写入。
// 用法: dotnet run --project tools/league/cardgen/LegacyConvert -- [仓库根] [--dry-run]
//       [--rename-single | --base-rows | --prune-consts | --literal-ids]
//       [--unify-registrations <id-db-standard-legacy-fp.tsv> | --split-attributes | --split-legacy | --split-pins]
internal static partial class Program
{
    private sealed class FieldInfo
    {
        public bool IsInt;
        public int IntValue;
        public bool IsString;
        public string StringValue;
        public List<string> StringArray;
        public List<int> IntArray;
    }

    private sealed class MethodTarget
    {
        public TextSpan StmtSpan;
        public string Id;
        public string Class;
        public string Method;
        public int Dbf;
        public string Version;
    }

    private sealed class FileCard
    {
        public string Id;
        public int Dbf;
        public string Version;
        public string Body;
        public string FileName;
        public string ClassName;
    }

    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var argv = args.ToList();
        var dry = argv.Remove("--dry-run");
        var splitAttributes = argv.Remove("--split-attributes");
        var splitLegacy = argv.Remove("--split-legacy");
        var splitPins = argv.Remove("--split-pins");
        var modes = new[] { splitAttributes, splitLegacy, splitPins }.Count(value => value);
        if (modes > 0)
        {
            if (modes != 1 || argv.Count != 1 || argv[0].StartsWith("--"))
            {
                Console.Error.WriteLine("provide a repository root and one split mode");
                return 2;
            }
            var repo = Path.GetFullPath(argv[0]);
            if (!Directory.Exists(Path.Combine(repo, "engine/SabberStoneCore/src/CardSets/Client/Sets/League")))
                throw new DirectoryNotFoundException("missing CardSets in " + repo);
            if (splitPins) return SplitPins(repo, dry);
            return splitAttributes ? SplitAttributes(repo, dry) : SplitLegacy(repo, dry);
        }
        var renameSingle = argv.Remove("--rename-single");
        var baseRows = argv.Remove("--base-rows");
        var pruneConsts = argv.Remove("--prune-consts");
        var literalIds = argv.Remove("--literal-ids");
        var unifyAt = argv.IndexOf("--unify-registrations");
        string unifyTsv = null;
        if (unifyAt >= 0)
        {
            if (unifyAt + 1 >= argv.Count)
            {
                Console.Error.WriteLine("--unify-registrations requires a TSV path");
                return 1;
            }
            unifyTsv = argv[unifyAt + 1];
            argv.RemoveAt(unifyAt + 1);
            argv.RemoveAt(unifyAt);
        }
        var root = argv.Count > 0 ? Path.GetFullPath(argv[0]) : GitRoot();
        var setsDir = Path.Combine(root, "engine/SabberStoneCore/src/CardSets/Client/Sets");
        var league = Path.Combine(setsDir, "League");
        var cardsPath = Path.Combine(league, "LeagueCards.cs");

        if (literalIds)
            return InlineLeagueCardLiteralIds(Path.Combine(root, "engine/SabberStoneCore/src/CardSets"), dry);
        if (renameSingle)
            return RenameSingleCards(league, dry);
        if (pruneConsts)
            return PruneUnusedConstants(root, league, dry);
        if (baseRows)
            return ConvertBaseRows(root, setsDir, league, cardsPath, dry);
        if (unifyTsv != null)
            return UnifyRegistrations(Path.Combine(root, "engine/SabberStoneCore/src/CardSets"),
                Path.GetFullPath(unifyTsv), dry);

        // 旧式登记表清空后删除，所有卡走 [LeagueCard] 反射自动登记；工具无事可做（幂等）。
        if (!File.Exists(cardsPath))
        {
            Console.WriteLine("LeagueCards.cs is gone: all league cards register through [LeagueCard]; nothing to convert (cards converted: 0, register lines removed: 0)");
            return 0;
        }

        var wild = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "facts/league/wild.json")))
            .RootElement.GetProperty("overlay").GetProperty("cards").EnumerateArray()
            .ToDictionary(r => r.GetProperty("id").GetString()!, r => r);
        var refreshed = LoadFingerprintRows(root);

        // CardSets 全部源文件解析成树；按简单类名建索引（归属报告 + 方法定位），同时收集类里的
        // const / static readonly 字符串常量与数组字段（id 与循环用）。
        var files = Directory.EnumerateFiles(setsDir, "*.cs", SearchOption.AllDirectories).OrderBy(p => p)
            .ToDictionary(p => p, p => File.ReadAllText(p));
        var classIndex = new Dictionary<string, (string Path, SyntaxTree Tree, ClassDeclarationSyntax Node)>();
        var fieldIndex = new Dictionary<string, Dictionary<string, FieldInfo>>();
        foreach (var (path, text) in files)
        {
            var tree = CSharpSyntaxTree.ParseText(text);
            var fileRoot = tree.GetRoot();
            foreach (var c in fileRoot.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                classIndex.TryAdd(c.Identifier.ValueText, (path, tree, c));
                IndexFields(c, fieldIndex);
            }
        }

        var leagueText = files[cardsPath];
        var leagueRoot = CSharpSyntaxTree.ParseText(leagueText).GetRoot();
        var methodTargets = new List<MethodTarget>();
        var newCards = new List<FileCard>();
        var kept = new List<(string Id, string Reason)>();
        var skippedList = new List<(string Id, string Reason)>();
        var removedSpans = new List<TextSpan>();
        var plannedIds = new HashSet<string>(StringComparer.Ordinal);
        var handledLoopCalls = new HashSet<InvocationExpressionSyntax>();

        // 先处理 for 循环登记（无人机拆解器的 8 个火花机器人代币）：数组从类字段的字面量初始化器解析。
        foreach (var forStmt in leagueRoot.DescendantNodes().OfType<ForStatementSyntax>())
        {
            var innerCalls = forStmt.DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Where(i => i.Expression is IdentifierNameSyntax idn && idn.Identifier.ValueText == "register")
                .ToList();
            if (innerCalls.Count == 0) continue;
            foreach (var innerCall in innerCalls) handledLoopCalls.Add(innerCall);
            var loopText = forStmt.ToString();
            var loopSnippet = loopText.Length > 56 ? loopText[..56] : loopText;
            if (!TryParseLoop(forStmt, fieldIndex, out var loopWhy, out var loopEntries, out var loopLambda))
            {
                kept.Add((loopSnippet, "for-loop: " + loopWhy + "; keeps its register line"));
                continue;
            }
            if (!TryLambdaBody(loopLambda, out var loopParam, out var loopBody, out var lambdaWhy))
            {
                kept.Add((loopSnippet, "for-loop lambda: " + lambdaWhy + "; keeps its register line"));
                continue;
            }
            if (loopParam != "card")
            {
                kept.Add((loopSnippet, $"for-loop lambda parameter '{loopParam}' is not card; keeps its register line"));
                continue;
            }
            var built = new List<FileCard>();
            var loopMissing = new List<string>();
            foreach (var (entryId, _) in loopEntries)
            {
                if (!TryOverlayRow(entryId, wild, refreshed, out var entryDbf, out var entryVersion))
                {
                    loopMissing.Add(entryId);
                    continue;
                }
                built.Add(new FileCard {
                    Id = entryId, Dbf = entryDbf, Version = entryVersion, Body = loopBody
                });
            }
            if (built.Count != loopEntries.Count)
            {
                kept.Add((loopSnippet, "for-loop: no facts row / no fp for " + string.Join(",", loopMissing)
                    + "; keeps its register line"));
                continue;
            }
            if (built.Select(x => x.Id).Distinct().Count() != built.Count
                || built.Any(x => plannedIds.Contains(x.Id)
                    || File.Exists(Path.Combine(league, SanitizeFileName(x.Id) + ".cs"))))
            {
                kept.Add((loopSnippet, "for-loop: target card file already exists or duplicate id; keeps its register line"));
                continue;
            }
            foreach (var fc in built)
            {
                plannedIds.Add(fc.Id);
                newCards.Add(fc);
            }
            removedSpans.Add(forStmt.FullSpan);
        }

        // 解析 LeagueCards.cs 的 register / registerId 调用。
        foreach (var call in leagueRoot.DescendantNodes().OfType<InvocationExpressionSyntax>()
                     .Where(i => i.Expression is IdentifierNameSyntax idn
                         && (idn.Identifier.ValueText == "register" || idn.Identifier.ValueText == "registerId")))
        {
            if (handledLoopCalls.Contains(call)) continue;
            var callName = ((IdentifierNameSyntax)call.Expression).Identifier.ValueText;
            var stmt = call.Ancestors().OfType<ExpressionStatementSyntax>().FirstOrDefault();
            if (stmt == null)
            {
                skippedList.Add((callName, "register call is not a statement; keeps its register line"));
                continue;
            }
            var stmtText = stmt.ToString();
            var snippet = stmtText.Length > 56 ? stmtText[..56] : stmtText;
            var a = call.ArgumentList.Arguments;

            if (callName == "registerId")
            {
                if (a.Count != 2 || !TryResolveString(a[0].Expression, fieldIndex, out var rid))
                {
                    kept.Add((snippet, "unrecognized registerId call; keeps its register line"));
                    continue;
                }
                if (!TryOverlayRow(rid, wild, refreshed, out var rDbf, out var rVersion))
                {
                    kept.Add((rid, "no facts row / no fp; keeps its register line"));
                    continue;
                }
                if (!TryResolveMethodTarget(a[1].Expression, out var rcls, out var rmethod))
                {
                    kept.Add((rid, "registerId target is not Class.Method; keeps its register line"));
                    continue;
                }
                methodTargets.Add(new MethodTarget {
                    StmtSpan = stmt.FullSpan, Id = rid, Class = rcls, Method = rmethod,
                    Dbf = rDbf, Version = rVersion
                });
                continue;
            }

            if (a.Count != 3)
            {
                kept.Add((snippet, "multi-line / unrecognized register; keeps its register line"));
                continue;
            }
            if (!TryResolveString(a[1].Expression, fieldIndex, out var cid))
            {
                kept.Add((snippet, "unresolved card id expression; keeps its register line"));
                continue;
            }
            var behavior = a[2].Expression;

            if (behavior is LambdaExpressionSyntax)
            {
                if (!TryOverlayRow(cid, wild, refreshed, out var lDbf, out var lVersion))
                {
                    kept.Add((cid, "no facts row / no fp; keeps its register line"));
                    continue;
                }
                if (!TryLambdaBody(behavior, out var lParam, out var lBody, out var lambdaWhy))
                {
                    kept.Add((cid, "lambda: " + lambdaWhy + "; keeps its register line"));
                    continue;
                }
                if (lParam != "card")
                {
                    kept.Add((cid, $"lambda parameter '{lParam}' is not card; keeps its register line"));
                    continue;
                }
                if (plannedIds.Contains(cid) || File.Exists(Path.Combine(league, SanitizeFileName(cid) + ".cs")))
                {
                    kept.Add((cid, "target card file already exists; keeps its register line"));
                    continue;
                }
                plannedIds.Add(cid);
                newCards.Add(new FileCard {
                    Id = cid, Dbf = lDbf, Version = lVersion, Body = lBody
                });
                removedSpans.Add(stmt.FullSpan);
                continue;
            }

            if (!TryResolveMethodTarget(behavior, out var cls, out var method))
            {
                kept.Add((cid, "target is not Class.Method; keeps its register line"));
                continue;
            }
            if (!TryOverlayRow(cid, wild, refreshed, out var cDbf, out var cVersion))
            {
                kept.Add((cid, "no facts row / no fp; keeps its register line"));
                continue;
            }
            methodTargets.Add(new MethodTarget {
                StmtSpan = stmt.FullSpan, Id = cid, Class = cls, Method = method,
                Dbf = cDbf, Version = cVersion
            });
        }

        // 定位每个 (class, method) 的声明：全 CardSets 扫描，同名成员按「首个未带 [LeagueCard] 的」取。
        // 家族多卡共用一个方法：第一张卡挂属性，其余卡生成转发包装方法（一个 LeagueCard 属性只能注册一张卡）。
        var lineInserts = new Dictionary<string, SortedDictionary<int, List<string>>>();
        var converted = new List<string>();
        var claimed = new HashSet<(string Path, int Line)>();
        foreach (var t in methodTargets)
        {
            if (!classIndex.TryGetValue(t.Class, out var hit))
            {
                skippedList.Add((t.Id, $"class {t.Class} not found under CardSets"));
                continue;
            }
            var (path, _, cnode) = hit;
            var mnode = cnode.Members.OfType<MethodDeclarationSyntax>()
                .FirstOrDefault(x => x.Identifier.ValueText == t.Method
                    && !x.AttributeLists.Any(al => al.ToString().Contains("LeagueCard")));
            if (mnode == null)
            {
                skippedList.Add((t.Id, $"method {t.Class}.{t.Method}(Card) not found under CardSets"));
                continue;
            }
            var text = files[path];
            var tree = mnode.SyntaxTree;
            var methodLine = LineOf(tree, mnode.SpanStart);
            var methodEndLine = LineOf(tree, mnode.Span.End);
            var ns = mnode.Ancestors().OfType<NamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString() ?? "";
            var attrName = ns == "SabberStoneCore.CardSets.Client.Sets.League"
                ? "LeagueCard"
                : "SabberStoneCore.CardSets.Client.LeagueCard";
            lineInserts.TryAdd(path, new SortedDictionary<int, List<string>>());
            var inserts = lineInserts[path];
            if (claimed.Add((path, methodLine)))
            {
                var indent = IndentOf(text, mnode.SpanStart);
                inserts.TryAdd(methodLine, new List<string>());
                inserts[methodLine].Add(indent + $"// tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 {t.Version}）。");
                inserts[methodLine].Add(indent + $"[{attrName}(\"{t.Id}\", {t.Dbf}, Version = \"{t.Version}\")]");
                converted.Add($"{t.Id} <- {Path.GetFileName(path)}:{t.Class}.{t.Method}");
            }
            else
            {
                // 家族第 N 张卡共用方法：生成转发包装（每卡一个方法 + 各自的属性钉）。
                var idsafe = Regex.Replace(t.Id, @"[^A-Za-z0-9]", "");
                var wname = "Configure_" + idsafe;
                var wrapper = $"        internal static void {wname}(Card card) => {t.Method}(card);";
                inserts.TryAdd(methodEndLine + 1, new List<string>());
                inserts[methodEndLine + 1].Add($"        // {t.Id} 与上一张卡共用行为：转发包装，指纹钉 {t.Version}。");
                inserts[methodEndLine + 1].Add($"        [{attrName}(\"{t.Id}\", {t.Dbf}, Version = \"{t.Version}\")]");
                inserts[methodEndLine + 1].Add(wrapper);
                converted.Add($"{t.Id} <- {Path.GetFileName(path)}:{t.Class}.{t.Method} (wrapper {wname})");
            }
            removedSpans.Add(t.StmtSpan);
        }

        // 生成 lambda / 循环的新单卡文件。
        var takenClassNames = new HashSet<string>(classIndex.Keys, StringComparer.Ordinal);
        var newFileNames = new List<string>();
        foreach (var fc in newCards)
        {
            fc.FileName = SanitizeFileName(fc.Id) + ".cs";
            fc.ClassName = ClassNameFor(fc.Id, takenClassNames);
            var path = Path.Combine(league, fc.FileName);
            if (!dry) File.WriteAllText(path, BuildCardFile(fc), Encoding.UTF8);
            newFileNames.Add(fc.FileName);
            converted.Add($"{fc.Id} <- League/{fc.FileName} ({fc.ClassName})");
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
        foreach (var span in removedSpans.OrderByDescending(s => s.Start))
            cardsText = cardsText.Remove(span.Start, span.Length);
        var tidied = Tidy(cardsText);
        if (!dry && tidied != files[cardsPath]) File.WriteAllText(cardsPath, tidied, Encoding.UTF8);

        Console.WriteLine($"cards converted: {converted.Count}, register lines removed: {removedSpans.Count}, "
            + $"kept lines: {kept.Count}"
            + (dry ? "  (dry run)" : ""));
        Console.WriteLine($"new single-card files: {newFileNames.Count}");
        foreach (var c in converted.Take(8)) Console.WriteLine("  + " + c);
        if (converted.Count > 8) Console.WriteLine($"  … and {converted.Count - 8} more");
        foreach (var (id, why) in kept) Console.WriteLine("  = " + id + ": " + why);
        foreach (var (id, why) in skippedList) Console.WriteLine("  ! " + id + ": " + why);
        return 0;
    }

    private sealed record RegistrationRow(string Id, int Dbf, bool Standard, bool Legacy, string Fingerprint);

    private static int UnifyRegistrations(string setsDir, string tsvPath, bool dry)
    {
        var failures = new List<string>();
        var rows = new Dictionary<string, RegistrationRow>(StringComparer.Ordinal);
        try
        {
            var lines = File.ReadAllLines(tsvPath, Encoding.UTF8);
            if (lines.Length == 0 || lines[0].TrimStart('\uFEFF') != "id\tdbf\tstandard\tlegacy\tfp")
                failures.Add("TSV header must be id,dbf,standard,legacy,fp (tab separated)");
            for (var i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) { failures.Add($"TSV line {i + 1}: empty row"); continue; }
                var cells = lines[i].Split('\t');
                if (cells.Length != 5 || string.IsNullOrWhiteSpace(cells[0])
                    || !int.TryParse(cells[1], out var dbf) || dbf <= 0
                    || cells[2] is not ("0" or "1") || cells[3] is not ("0" or "1")
                    || !Regex.IsMatch(cells[4], "^(?:[0-9a-f]{12})?$"))
                {
                    failures.Add($"TSV line {i + 1}: invalid id, dbf, flags or fingerprint");
                    continue;
                }
                var row = new RegistrationRow(cells[0], dbf, cells[2] == "1", cells[3] == "1", cells[4]);
                if (!rows.TryAdd(row.Id, row)) failures.Add($"TSV line {i + 1}: duplicate id {row.Id}");
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"unify registrations rejected: cannot read TSV: {ex.Message}");
            return 1;
        }

        var seen = new Dictionary<string, (string Path, int Line)>(StringComparer.Ordinal);
        var edits = new List<(string Path, int Start, int Length, string Replacement)>();
        foreach (var path in Directory.EnumerateFiles(setsDir, "*.cs", SearchOption.AllDirectories)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            var text = File.ReadAllText(path);
            var tree = CSharpSyntaxTree.ParseText(text);
            var parseError = tree.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error);
            if (parseError != null)
            {
                failures.Add($"{Path.GetRelativePath(setsDir, path)}:{parseError.Location.GetLineSpan().StartLinePosition.Line + 1}: Roslyn parse error");
                continue;
            }
            foreach (var attr in tree.GetRoot().DescendantNodes().OfType<AttributeSyntax>()
                         .Where(a => LastIdentifier(a.Name) is "StandardCard" or "LeagueCard"))
            {
                var line = tree.GetLineSpan(attr.Span).StartLinePosition.Line + 1;
                var file = Path.GetRelativePath(setsDir, path);
                var positional = attr.ArgumentList?.Arguments
                    .Where(a => a.NameEquals == null && a.NameColon == null).ToList();
                var first = positional?.FirstOrDefault()?.Expression;
                if (first is not LiteralExpressionSyntax idLiteral
                    || !idLiteral.IsKind(SyntaxKind.StringLiteralExpression)
                    || idLiteral.Token.Value is not string id)
                {
                    failures.Add($"{file}:{line}: registration ID is not a string literal");
                    continue;
                }
                if (!rows.TryGetValue(id, out var row))
                {
                    failures.Add($"{file}:{line}: registration {id} is absent from TSV");
                    continue;
                }
                if (seen.TryGetValue(id, out var prior))
                {
                    failures.Add($"{file}:{line}: duplicate registration {id} (also {prior.Path}:{prior.Line})");
                    continue;
                }
                seen.Add(id, (file, line));
                var attrName = LastIdentifier(attr.Name);
                var args = attr.ArgumentList?.Arguments;
                if (args == null || positional == null || positional.Count != 2
                    || args.Value.Any(a => a.NameColon != null))
                {
                    failures.Add($"{file}:{line}: {id} must have exactly two positional arguments");
                    continue;
                }
                var dbfExpr = positional[1].Expression;
                if (dbfExpr is LiteralExpressionSyntax dbfLiteral
                    && dbfLiteral.IsKind(SyntaxKind.NumericLiteralExpression)
                    && (!int.TryParse(dbfLiteral.Token.ValueText, out var literalDbf) || literalDbf != row.Dbf))
                {
                    failures.Add($"{file}:{line}: {id} numeric dbf does not match TSV ({row.Dbf})");
                    continue;
                }
                if (attrName == "StandardCard" && !row.Standard
                    || attrName == "LeagueCard" && row.Standard && !HasNamedTrue(args.Value, "StandardModule"))
                {
                    failures.Add($"{file}:{line}: {id} registration kind conflicts with TSV standard flag");
                    continue;
                }

                var desired = new List<(string Name, string Value)>();
                if (row.Standard) desired.Add(("StandardModule", "true"));
                if (!string.IsNullOrEmpty(row.Fingerprint)) desired.Add(("Version", SyntaxFactory.Literal(row.Fingerprint).ToFullString()));
                if (row.Legacy) desired.Add(("UsesLegacy", "true"));
                var conflict = false;
                foreach (var named in args.Value.Where(a => a.NameEquals != null))
                {
                    var name = named.NameEquals!.Name.Identifier.ValueText;
                    var expected = desired.FirstOrDefault(d => d.Name == name);
                    if (expected.Name == null || named.Expression.ToString() != expected.Value)
                    {
                        failures.Add($"{file}:{line}: {id} has conflicting or unexpected {name} named argument");
                        conflict = true;
                    }
                }
                foreach (var d in desired)
                    if (args.Value.Count(a => a.NameEquals?.Name.Identifier.ValueText == d.Name) > 1)
                    {
                        failures.Add($"{file}:{line}: {id} repeats {d.Name}");
                        conflict = true;
                    }
                if (conflict) continue;

                var additions = desired.Where(d => !args.Value.Any(a => a.NameEquals?.Name.Identifier.ValueText == d.Name))
                    .Select(d => d.Name + " = " + d.Value).ToList();
                // 特性归到共同的 Client 命名空间，子命名空间中保留短名即可。
                var replacement = attr.ToString();
                if (additions.Count > 0)
                {
                    var close = attr.ArgumentList.CloseParenToken.SpanStart - attr.SpanStart;
                    var trailing = args.Value.SeparatorCount == args.Value.Count;
                    replacement = replacement.Insert(close, (trailing ? " " : ", ") + string.Join(", ", additions));
                }
                replacement = "LeagueCard" + replacement.Substring(attr.Name.Span.Length);
                if (replacement != attr.ToString()) edits.Add((path, attr.SpanStart, attr.Span.Length, replacement));
            }
        }
        foreach (var row in rows.Values)
            if (!seen.ContainsKey(row.Id)) failures.Add($"TSV registration {row.Id} is missing from CardSets");
        if (failures.Count > 0)
        {
            Console.Error.WriteLine($"unify registrations rejected: {failures.Count} issue(s); no files changed");
            foreach (var failure in failures) Console.Error.WriteLine("  ! " + failure);
            return 1;
        }

        foreach (var group in edits.GroupBy(e => e.Path, StringComparer.Ordinal))
        {
            var updated = new StringBuilder(File.ReadAllText(group.Key));
            foreach (var edit in group.OrderByDescending(e => e.Start))
                updated.Remove(edit.Start, edit.Length).Insert(edit.Start, edit.Replacement);
            if (!dry) WriteText(group.Key, updated.ToString());
        }
        Console.WriteLine($"registrations unified: {edits.Count}, rows: {rows.Count}, unchanged: {rows.Count - edits.Count}"
            + (dry ? "  (dry run)" : ""));

        return 0;
    }

    private static bool HasNamedTrue(SeparatedSyntaxList<AttributeArgumentSyntax> args, string name)
        => args.Any(a => a.NameEquals?.Name.Identifier.ValueText == name && a.Expression.IsKind(SyntaxKind.TrueLiteralExpression));

    // 只替换首参标识符自身的字符区间，避免格式化整棵语法树造成无关字节变化。
    private static int InlineLeagueCardLiteralIds(string league, bool dry)
    {
        var edits = new List<(string Path, int Start, int Length, string Replacement)>();
        var failures = new List<(string Path, int Line, string Reason)>();
        var alreadyLiteral = 0;

        foreach (var path in Directory.EnumerateFiles(league, "*.cs", SearchOption.AllDirectories)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            var text = File.ReadAllText(path);
            var tree = CSharpSyntaxTree.ParseText(text);
            var fileRoot = tree.GetRoot();
            var parseError = tree.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error);
            if (parseError != null)
            {
                var errorLine = parseError.Location.GetLineSpan().StartLinePosition.Line + 1;
                failures.Add((path, errorLine, "file has Roslyn parse errors"));
                continue;
            }
            foreach (var attr in fileRoot.DescendantNodes().OfType<AttributeSyntax>()
                         .Where(a => LastIdentifier(a.Name) == "LeagueCard"))
            {
                var first = attr.ArgumentList?.Arguments.FirstOrDefault()?.Expression;
                if (first is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.StringLiteralExpression))
                {
                    alreadyLiteral++;
                    continue;
                }
                if (first is not IdentifierNameSyntax identifier)
                {
                    failures.Add((path, tree.GetLineSpan(attr.Span).StartLinePosition.Line + 1,
                        "unsupported LeagueCard ID expression"));
                    continue;
                }

                var cls = attr.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault();
                var line = tree.GetLineSpan(identifier.Span).StartLinePosition.Line + 1;
                if (cls == null)
                {
                    failures.Add((path, line, "attribute is not inside a class"));
                    continue;
                }

                var declarations = cls.Members.OfType<FieldDeclarationSyntax>()
                    .Where(f => f.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword))
                        && f.Declaration.Type is PredefinedTypeSyntax type
                        && type.Keyword.IsKind(SyntaxKind.StringKeyword))
                    .SelectMany(f => f.Declaration.Variables)
                    .Where(v => v.Identifier.ValueText == identifier.Identifier.ValueText)
                    .ToList();
                if (declarations.Count != 1
                    || declarations[0].Initializer?.Value is not LiteralExpressionSyntax value
                    || !value.IsKind(SyntaxKind.StringLiteralExpression)
                    || value.Token.Value is not string stringValue)
                {
                    failures.Add((path, line, $"{identifier.Identifier.ValueText} is not a unique same-class const string literal"));
                    continue;
                }
                edits.Add((path, identifier.SpanStart, identifier.Span.Length,
                    SyntaxFactory.Literal(stringValue).ToFullString()));
            }
        }

        if (failures.Count > 0)
        {
            Console.Error.WriteLine($"literal ids rejected: {failures.Count} unsafe declaration(s); no files changed");
            foreach (var (path, line, reason) in failures)
                Console.Error.WriteLine($"  ! {Path.GetFileName(path)}:{line}: {reason}");
            return 1;
        }

        foreach (var group in edits.GroupBy(e => e.Path, StringComparer.Ordinal))
        {
            var updated = new StringBuilder(File.ReadAllText(group.Key));
            foreach (var edit in group.OrderByDescending(e => e.Start))
                updated.Remove(edit.Start, edit.Length).Insert(edit.Start, edit.Replacement);
            if (!dry) WriteText(group.Key, updated.ToString());
        }

        Console.WriteLine($"literal ids inlined: {edits.Count}, already literal: {alreadyLiteral}"
            + (dry ? "  (dry run)" : ""));
        return 0;
    }

    // 字段索引：类里的 const / static readonly 字符串常量、字符串数组、整数数组（字面量初始化器）。
    private static void IndexFields(ClassDeclarationSyntax c, Dictionary<string, Dictionary<string, FieldInfo>> index)
    {
        var cls = c.Identifier.ValueText;
        if (!index.TryGetValue(cls, out var map))
            index[cls] = map = new Dictionary<string, FieldInfo>();
        foreach (var f in c.Members.OfType<FieldDeclarationSyntax>())
        {
            var isConst = f.Modifiers.Any(m => m.ValueText == "const");
            var isStaticReadonly = f.Modifiers.Any(m => m.ValueText == "static")
                && f.Modifiers.Any(m => m.ValueText == "readonly");
            if (!isConst && !isStaticReadonly) continue;
            var type = f.Declaration.Type;
            bool isArray = false;
            string elem = null;
            if (type is PredefinedTypeSyntax p)
                elem = p.Keyword.ValueText;
            else if (type is ArrayTypeSyntax at && at.ElementType is PredefinedTypeSyntax ep)
            {
                elem = ep.Keyword.ValueText;
                isArray = true;
            }
            if (elem != "string" && elem != "int") continue;
            foreach (var v in f.Declaration.Variables)
            {
                var init = v.Initializer?.Value;
                if (init == null) continue;
                var name = v.Identifier.ValueText;
                if (!isArray)
                {
                    if (elem == "string" && init is LiteralExpressionSyntax sl
                        && sl.IsKind(SyntaxKind.StringLiteralExpression)
                        && sl.Token.Value is string sv)
                        map[name] = new FieldInfo { IsString = true, StringValue = sv };
                    else if (elem == "int" && init is LiteralExpressionSyntax il
                        && il.IsKind(SyntaxKind.NumericLiteralExpression)
                        && int.TryParse(il.Token.ValueText, out var iv))
                        map[name] = new FieldInfo { IsInt = true, IntValue = iv };
                    continue;
                }
                var items = ArrayElements(init);
                if (items == null) continue;
                if (elem == "string")
                {
                    var list = new List<string>();
                    var ok = true;
                    foreach (var it in items)
                    {
                        if (it is LiteralExpressionSyntax l && l.IsKind(SyntaxKind.StringLiteralExpression)
                            && l.Token.Value is string s) list.Add(s);
                        else { ok = false; break; }
                    }
                    if (ok) map[name] = new FieldInfo { StringArray = list };
                }
                else
                {
                    var list = new List<int>();
                    var ok = true;
                    foreach (var it in items)
                    {
                        if (it is LiteralExpressionSyntax l && l.IsKind(SyntaxKind.NumericLiteralExpression)
                            && int.TryParse(l.Token.ValueText, out var n)) list.Add(n);
                        else { ok = false; break; }
                    }
                    if (ok) map[name] = new FieldInfo { IntArray = list };
                }
            }
        }
    }

    private static List<ExpressionSyntax> ArrayElements(ExpressionSyntax init)
    {
        if (init is InitializerExpressionSyntax ie) return ie.Expressions.ToList();
        if (init is ArrayCreationExpressionSyntax ac && ac.Initializer != null)
            return ac.Initializer.Expressions.ToList();
        if (init is ImplicitArrayCreationExpressionSyntax ia && ia.Initializer != null)
            return ia.Initializer.Expressions.ToList();
        return null;
    }

    // 解析 id 表达式：字符串字面量，或 Class.Field / 带前缀的限定名（最后两段是类和字段）。
    private static bool TryResolveString(ExpressionSyntax expr, Dictionary<string, Dictionary<string, FieldInfo>> fields,
        out string value)
    {
        value = null;
        if (expr is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.StringLiteralExpression)
            && lit.Token.Value is string sv)
        {
            value = sv;
            return true;
        }
        if (!TryGetQualifiedNames(expr, out var names) || names.Count < 2) return false;
        var cls = names[names.Count - 2];
        var field = names[names.Count - 1];
        if (fields.TryGetValue(cls, out var map) && map.TryGetValue(field, out var fi) && fi.IsString)
        {
            value = fi.StringValue;
            return true;
        }
        return false;
    }

    // 卡表行的 fp/dbf：wild.json 的行，或基文件里刷新过的行（带 fp；单一数据源，两者不相交）。
    private static bool TryOverlayRow(string id, Dictionary<string, JsonElement> wild,
        Dictionary<string, JsonElement> refreshed, out int dbf, out string version)
    {
        dbf = 0;
        version = null;
        if (!wild.TryGetValue(id, out var row) || !row.TryGetProperty("fp", out var fpEl))
        {
            if (!refreshed.TryGetValue(id, out row) || !row.TryGetProperty("fp", out fpEl)) return false;
        }
        dbf = row.GetProperty("dbf").GetInt32();
        version = (row.TryGetProperty("behaviorFp", out var behavior) ? behavior : fpEl).GetString()!;
        return true;
    }

    // 基文件里带 fp 的行（overlay 段与主体段都算；工具只需要 id → 行）。
    private static Dictionary<string, JsonElement> LoadFingerprintRows(string root)
    {
        var path = Path.Combine(root, "facts/violet-hold-2026-09.json");
        if (!File.Exists(path)) return new Dictionary<string, JsonElement>();
        var doc = JsonDocument.Parse(File.ReadAllText(path));
        var rows = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        void Collect(JsonElement.ArrayEnumerator array)
        {
            foreach (var row in array)
                if (row.TryGetProperty("fp", out _) && !row.TryGetProperty("snapshot", out _))
                    rows[row.GetProperty("id").GetString()!] = row;
        }
        Collect(doc.RootElement.GetProperty("overlay").GetProperty("cards").EnumerateArray());
        Collect(doc.RootElement.GetProperty("cards").EnumerateArray());
        return rows;
    }

    // 方法目标表达式：最后一段是方法名，倒数第二段是类简单名（Sets.FirstFlame.Configure -> FirstFlame.Configure）。
    private static bool TryResolveMethodTarget(ExpressionSyntax expr, out string cls, out string method)
    {
        cls = null;
        method = null;
        if (!TryGetQualifiedNames(expr, out var names) || names.Count < 2) return false;
        method = names[names.Count - 1];
        cls = names[names.Count - 2];
        return method.Length > 0 && cls.Length > 0;
    }

    // 把 Class.A.B 拆成 ["Class","A","B"]；只认纯标识符链。
    private static bool TryGetQualifiedNames(ExpressionSyntax expr, out List<string> names)
    {
        names = new List<string>();
        var cur = expr;
        while (cur is MemberAccessExpressionSyntax ma)
        {
            if (ma.Name is not IdentifierNameSyntax mn)
            {
                names = null;
                return false;
            }
            names.Insert(0, mn.Identifier.ValueText);
            cur = ma.Expression;
        }
        if (cur is IdentifierNameSyntax id)
        {
            names.Insert(0, id.Identifier.ValueText);
            return true;
        }
        names = null;
        return false;
    }

    // for (int i = 0; i < Class.Arr.Length; i++) register(Class.DbfArr[i], Class.Arr[i], lambda);
    private static bool TryParseLoop(ForStatementSyntax forStmt,
        Dictionary<string, Dictionary<string, FieldInfo>> fields,
        out string why, out List<(string Id, int Dbf)> entries, out ExpressionSyntax lambda)
    {
        why = null;
        entries = new List<(string Id, int Dbf)>();
        lambda = null;
        if (forStmt.Declaration == null || forStmt.Declaration.Variables.Count != 1)
        {
            why = "unrecognized loop header";
            return false;
        }
        var loopVar = forStmt.Declaration.Variables[0].Identifier.ValueText;
        if (forStmt.Condition is not BinaryExpressionSyntax cond || !cond.IsKind(SyntaxKind.LessThanExpression)
            || cond.Left is not IdentifierNameSyntax leftName || leftName.Identifier.ValueText != loopVar)
        {
            why = "unrecognized loop condition";
            return false;
        }
        if (!TryGetQualifiedNames(cond.Right, out var condNames) || condNames.Count < 3 || condNames[^1] != "Length")
        {
            why = "unrecognized loop bound";
            return false;
        }
        var arrClass = condNames[condNames.Count - 3];
        var arrField = condNames[condNames.Count - 2];
        if (forStmt.Incrementors.Count != 1)
        {
            why = "unrecognized loop increment";
            return false;
        }
        var inc = forStmt.Incrementors[0];
        SyntaxToken incId;
        if (inc is PostfixUnaryExpressionSyntax post && post.IsKind(SyntaxKind.PostIncrementExpression)
            && post.Operand is IdentifierNameSyntax pi) incId = pi.Identifier;
        else if (inc is PrefixUnaryExpressionSyntax pre && pre.IsKind(SyntaxKind.PreIncrementExpression)
            && pre.Operand is IdentifierNameSyntax pr) incId = pr.Identifier;
        else
        {
            why = "unrecognized loop increment";
            return false;
        }
        if (incId.ValueText != loopVar)
        {
            why = "loop increment is not the loop variable";
            return false;
        }
        var bodyStmt = forStmt.Statement as ExpressionStatementSyntax
            ?? (forStmt.Statement is BlockSyntax b && b.Statements.Count == 1 ? b.Statements[0] as ExpressionStatementSyntax : null);
        if (bodyStmt?.Expression is not InvocationExpressionSyntax call)
        {
            why = "loop body is not a single register call";
            return false;
        }
        if (call.Expression is not IdentifierNameSyntax callName || callName.Identifier.ValueText != "register")
        {
            why = "loop body is not a single register call";
            return false;
        }
        var a = call.ArgumentList.Arguments;
        if (a.Count != 3)
        {
            why = "register call does not have three arguments";
            return false;
        }
        if (!TryParseIndexed(a[0].Expression, loopVar, out var dbfClass, out var dbfField)
            || !TryParseIndexed(a[1].Expression, loopVar, out var idClass, out var idField))
        {
            why = "register arguments are not indexed array fields";
            return false;
        }
        if (!fields.TryGetValue(idClass, out var idMap) || !idMap.TryGetValue(idField, out var idFi)
            || idFi.StringArray == null)
        {
            why = $"field {idClass}.{idField} is not a literal string[]";
            return false;
        }
        if (!fields.TryGetValue(dbfClass, out var dbfMap) || !dbfMap.TryGetValue(dbfField, out var dbfFi)
            || dbfFi.IntArray == null)
        {
            why = $"field {dbfClass}.{dbfField} is not a literal int[]";
            return false;
        }
        if (idFi.StringArray.Count != dbfFi.IntArray.Count)
        {
            why = "id and dbf arrays have different lengths";
            return false;
        }
        // 数组长度以循环边界字段为准（确保循环长度和数组一致）。
        if (arrField != idField || arrClass != idClass)
        {
            why = $"loop bound {arrClass}.{arrField} does not match id array {idClass}.{idField}";
            return false;
        }
        for (var i = 0; i < idFi.StringArray.Count; i++)
            entries.Add((idFi.StringArray[i], dbfFi.IntArray[i]));
        lambda = a[2].Expression;
        return true;
    }

    private static bool TryParseIndexed(ExpressionSyntax expr, string loopVar, out string cls, out string field)
    {
        cls = null;
        field = null;
        if (expr is not ElementAccessExpressionSyntax ea) return false;
        if (ea.ArgumentList.Arguments.Count != 1) return false;
        if (ea.ArgumentList.Arguments[0].Expression is not IdentifierNameSyntax idx
            || idx.Identifier.ValueText != loopVar) return false;
        if (!TryGetQualifiedNames(ea.Expression, out var names) || names.Count < 2) return false;
        cls = names[names.Count - 2];
        field = names[names.Count - 1];
        return true;
    }

    // lambda 体：表达式体变成一条语句（加 ;），块体保留语句并按公共缩进去掉原缩进。
    private static bool TryLambdaBody(ExpressionSyntax expr, out string paramName, out string body, out string why)
    {
        paramName = null;
        body = null;
        why = null;
        CSharpSyntaxNode node;
        if (expr is SimpleLambdaExpressionSyntax simple)
        {
            paramName = simple.Parameter.Identifier.ValueText;
            node = simple.Body;
        }
        else if (expr is ParenthesizedLambdaExpressionSyntax paren)
        {
            if (paren.ParameterList.Parameters.Count != 1)
            {
                why = "lambda has more than one parameter";
                return false;
            }
            paramName = paren.ParameterList.Parameters[0].Identifier.ValueText;
            node = paren.Body;
        }
        else
        {
            why = "not a lambda";
            return false;
        }
        if (node is BlockSyntax block)
        {
            body = ReindentStatements(block.Statements);
            if (body.Length == 0)
            {
                why = "empty block";
                return false;
            }
            return true;
        }
        if (node is ExpressionSyntax e)
        {
            body = e.ToString().Trim() + ";";
            return true;
        }
        why = "unrecognized lambda body";
        return false;
    }

    private static string ReindentStatements(IEnumerable<StatementSyntax> statements)
    {
        var lines = new List<string>();
        foreach (var st in statements)
        {
            var raw = st.ToString().Replace("\r\n", "\n").Split('\n');
            var nonEmpty = raw.Where(l => l.Trim().Length > 0).ToList();
            var indent = nonEmpty.Count == 0 ? 0 : nonEmpty.Min(l => l.Length - l.TrimStart().Length);
            foreach (var l in raw)
            {
                if (l.Trim().Length == 0)
                {
                    lines.Add("");
                    continue;
                }
                lines.Add(l.Length >= indent ? l.Substring(indent).TrimEnd() : l.Trim());
            }
        }
        return string.Join("\n", lines).Trim();
    }

    private static string BuildCardFile(FileCard fc)
    {
        var version = fc.Version == null ? "" : $", Version = \"{fc.Version}\"";
        var note = fc.Version == null ? "基础定义卡（无卡表行、无指纹）" : $"行为原样，指纹钉 {fc.Version}";
        var bodyLines = fc.Body.Replace("\r\n", "\n").Split('\n')
            .Select(l => l.Length == 0 ? "" : "            " + l.TrimEnd());
        var sb = new StringBuilder();
        sb.Append("using SabberStoneCore.Model;\n\n");
        sb.Append("namespace SabberStoneCore.CardSets.Client.Sets.League\n{\n");
        sb.Append("    /// <summary>\n");
        sb.Append($"    /// {fc.Id}（dbf {fc.Dbf}）：从旧式 lambda 登记转标准单卡文件（{note}）。\n");
        sb.Append("    /// </summary>\n");
        sb.Append($"    internal static class {fc.ClassName}\n    {{\n");
        sb.Append($"        [LeagueCard(\"{fc.Id}\", {fc.Dbf}{version})]\n");
        sb.Append("        internal static void Configure(Card card)\n        {\n");
        foreach (var line in bodyLines) sb.Append(line + "\n");
        sb.Append("        }\n    }\n}\n");
        return sb.ToString();
    }

    private static string SanitizeFileName(string id) => Regex.Replace(id, @"[^A-Za-z0-9_]", "_");

    private static string ClassNameFor(string id, HashSet<string> taken)
    {
        var baseName = "LeagueCard_" + Regex.Replace(id, @"[^A-Za-z0-9_]", "_");
        var name = baseName;
        var n = 2;
        while (!taken.Add(name)) name = baseName + "_" + n++;
        return name;
    }

    // 解析 dbf 表达式：整数字面量，或 Class.Field（类里的 const int / static readonly int）。
    private static bool TryResolveInt(ExpressionSyntax expr, Dictionary<string, Dictionary<string, FieldInfo>> fields,
        out int value)
    {
        value = 0;
        if (expr is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.NumericLiteralExpression)
            && int.TryParse(lit.Token.ValueText, out value))
            return true;
        if (!TryGetQualifiedNames(expr, out var names) || names.Count < 2) return false;
        var cls = names[names.Count - 2];
        var field = names[names.Count - 1];
        if (fields.TryGetValue(cls, out var map) && map.TryGetValue(field, out var fi) && fi.IsInt)
        {
            value = fi.IntValue;
            return true;
        }
        return false;
    }

    private static void WriteText(string path, string text)
    {
        var bom = File.ReadAllBytes(path).Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF });
        File.WriteAllText(path, text, new UTF8Encoding(bom));
    }

    // --base-rows：把无卡表行的基础定义卡（register 行）改成不带 Version 的 [LeagueCard("ID", dbf)]；
    // 全部改完后删掉 LeagueCards.cs 和 EffectModules 里的 LeagueCards.Apply 调用。
    private static int ConvertBaseRows(string root, string setsDir, string league, string cardsPath, bool dry)
    {
        if (!File.Exists(cardsPath))
        {
            Console.WriteLine("LeagueCards.cs is gone: all league cards register through [LeagueCard]; nothing to do (base rows converted: 0)");
            return 0;
        }
        var wild = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "facts/league/wild.json")))
            .RootElement.GetProperty("overlay").GetProperty("cards").EnumerateArray()
            .ToDictionary(r => r.GetProperty("id").GetString()!, r => r);
        var refreshed = LoadFingerprintRows(root);

        var files = Directory.EnumerateFiles(setsDir, "*.cs", SearchOption.AllDirectories).OrderBy(p => p)
            .ToDictionary(p => p, p => File.ReadAllText(p));
        var classIndex = new Dictionary<string, (string Path, SyntaxTree Tree, ClassDeclarationSyntax Node)>();
        var fieldIndex = new Dictionary<string, Dictionary<string, FieldInfo>>();
        foreach (var (path, text) in files)
        {
            var tree = CSharpSyntaxTree.ParseText(text);
            foreach (var c in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                classIndex.TryAdd(c.Identifier.ValueText, (path, tree, c));
                IndexFields(c, fieldIndex);
            }
        }
        var leagueText = files[cardsPath];
        var leagueRoot = CSharpSyntaxTree.ParseText(leagueText).GetRoot();
        var lineInserts = new Dictionary<string, SortedDictionary<int, List<string>>>();
        var newCards = new List<FileCard>();
        var kept = new List<(string Id, string Why)>();
        var removedSpans = new List<TextSpan>();
        var plannedIds = new HashSet<string>(StringComparer.Ordinal);
        var handledLoopCalls = new HashSet<InvocationExpressionSyntax>();
        foreach (var forStmt in leagueRoot.DescendantNodes().OfType<ForStatementSyntax>())
            foreach (var innerCall in forStmt.DescendantNodes().OfType<InvocationExpressionSyntax>()
                         .Where(i => i.Expression is IdentifierNameSyntax idn && idn.Identifier.ValueText == "register"))
                handledLoopCalls.Add(innerCall);

        foreach (var call in leagueRoot.DescendantNodes().OfType<InvocationExpressionSyntax>()
                     .Where(i => i.Expression is IdentifierNameSyntax idn && idn.Identifier.ValueText == "register"))
        {
            if (handledLoopCalls.Contains(call)) { kept.Add((call.ToString(), "for-loop registration; not handled by --base-rows")); continue; }
            var stmt = call.Ancestors().OfType<ExpressionStatementSyntax>().FirstOrDefault();
            if (stmt == null) { kept.Add((call.ToString(), "register call is not a statement")); continue; }
            var a = call.ArgumentList.Arguments;
            if (a.Count != 3 || !TryResolveString(a[1].Expression, fieldIndex, out var cid))
            {
                kept.Add((stmt.ToString(), "unrecognized register call"));
                continue;
            }
            if (wild.ContainsKey(cid) || refreshed.ContainsKey(cid))
            {
                kept.Add((cid, "has a card-table row; run the default conversion instead"));
                continue;
            }
            if (!TryResolveInt(a[0].Expression, fieldIndex, out var dbf))
            {
                kept.Add((cid, "unresolved dbf expression"));
                continue;
            }
            var behavior = a[2].Expression;
            if (behavior is LambdaExpressionSyntax)
            {
                if (!TryLambdaBody(behavior, out var param, out var body, out var why) || param != "card")
                {
                    kept.Add((cid, "lambda: " + (why ?? "parameter is not card")));
                    continue;
                }
                if (plannedIds.Contains(cid) || File.Exists(Path.Combine(league, SanitizeFileName(cid) + ".cs")))
                {
                    kept.Add((cid, "target card file already exists"));
                    continue;
                }
                plannedIds.Add(cid);
                newCards.Add(new FileCard { Id = cid, Dbf = dbf, Version = null, Body = body });
                removedSpans.Add(stmt.FullSpan);
                continue;
            }
            if (!TryResolveMethodTarget(behavior, out var cls, out var method))
            {
                kept.Add((cid, "target is not Class.Method"));
                continue;
            }
            if (!classIndex.TryGetValue(cls, out var hit))
            {
                kept.Add((cid, "class " + cls + " not found"));
                continue;
            }
            var (path, _, cnode) = hit;
            var mnode = cnode.Members.OfType<MethodDeclarationSyntax>()
                .FirstOrDefault(x => x.Identifier.ValueText == method
                    && !x.AttributeLists.Any(al => al.ToString().Contains("LeagueCard")));
            if (mnode == null)
            {
                kept.Add((cid, "method " + cls + "." + method + "(Card) not found"));
                continue;
            }
            var text = files[path];
            var methodLine = LineOf(mnode.SyntaxTree, mnode.SpanStart);
            var ns = mnode.Ancestors().OfType<NamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString() ?? "";
            var attrName = ns == "SabberStoneCore.CardSets.Client.Sets.League"
                ? "LeagueCard" : "SabberStoneCore.CardSets.Client.LeagueCard";
            lineInserts.TryAdd(path, new SortedDictionary<int, List<string>>());
            var inserts = lineInserts[path];
            if (!inserts.ContainsKey(methodLine))
            {
                var indent = IndentOf(text, mnode.SpanStart);
                inserts[methodLine] = new List<string> { indent + $"[{attrName}(\"{cid}\", {dbf})]" };
            }
            removedSpans.Add(stmt.FullSpan);
        }

        var takenClassNames = new HashSet<string>(classIndex.Keys, StringComparer.Ordinal);
        foreach (var fc in newCards)
        {
            fc.FileName = SanitizeFileName(fc.Id) + ".cs";
            fc.ClassName = ClassNameFor(fc.Id, takenClassNames);
            if (!dry) File.WriteAllText(Path.Combine(league, fc.FileName), BuildCardFile(fc), Encoding.UTF8);
        }
        foreach (var (path, perLine) in lineInserts)
        {
            var lines = new List<string>(files[path].Split('\n'));
            foreach (var kv in perLine.OrderByDescending(k => k.Key))
                lines.InsertRange(kv.Key, kv.Value);
            if (!dry) WriteText(path, string.Join("\n", lines));
        }
        var cardsText = leagueText;
        foreach (var span in removedSpans.OrderByDescending(s => s.Start))
            cardsText = cardsText.Remove(span.Start, span.Length);
        var tidied = Tidy(cardsText);
        var remaining = CSharpSyntaxTree.ParseText(tidied).GetRoot().DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Count(i => i.Expression is IdentifierNameSyntax idn
                && (idn.Identifier.ValueText == "register" || idn.Identifier.ValueText == "registerId"));
        bool deleted = false;
        if (remaining == 0)
        {
            if (!dry) File.Delete(cardsPath);
            deleted = true;
            var modulesPath = Path.Combine(root, "engine/SabberStoneCore/src/CardSets/Client/EffectModules.cs");
            if (File.Exists(modulesPath))
            {
                var modulesText = File.ReadAllText(modulesPath);
                var callLine = "            Sets.League.LeagueCards.Apply(Register, RegisterId);\r\n";
                if (modulesText.Contains(callLine)) modulesText = modulesText.Replace(callLine, "");
                else if (modulesText.Contains(callLine.TrimEnd('\n'))) modulesText = modulesText.Replace("            Sets.League.LeagueCards.Apply(Register, RegisterId);\n", "");
                if (!dry) WriteText(modulesPath, modulesText);
            }
        }
        else if (!dry) WriteText(cardsPath, tidied);

        Console.WriteLine($"base rows converted: {removedSpans.Count}, new files: {newCards.Count}, kept: {kept.Count}, "
            + $"remaining register calls: {remaining}, LeagueCards.cs deleted: {deleted}" + (dry ? "  (dry run)" : ""));
        foreach (var (id, why) in kept) Console.WriteLine("  = " + id + ": " + why);
        return 0;
    }

    // --prune-consts：删掉 Sets/League 里只被声明、从未被代码引用的 const / static readonly 常量与数组。
    // 标识符计数跨 engine、sim、tests 的全部 C# 源文件（用 Roslyn token，不看注释和字符串）。
    private static int PruneUnusedConstants(string root, string league, bool dry)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var area in new[] { "engine", "sim", "tests" })
        {
            var dir = Path.Combine(root, area);
            if (!Directory.Exists(dir)) continue;
            foreach (var path in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                var norm = path.Replace('\\', '/');
                if (norm.Contains("/bin/") || norm.Contains("/obj/")) continue;
                var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(path));
                foreach (var token in tree.GetRoot().DescendantTokens())
                {
                    if (!token.IsKind(SyntaxKind.IdentifierToken)) continue;
                    var name = token.ValueText;
                    counts[name] = counts.TryGetValue(name, out var n) ? n + 1 : 1;
                }
            }
        }
        var removed = new List<(string File, string Name)>();
        var skipped = new List<(string File, string Name)>();
        foreach (var path in Directory.EnumerateFiles(league, "*.cs", SearchOption.TopDirectoryOnly)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            var text = File.ReadAllText(path);
            var tree = CSharpSyntaxTree.ParseText(text);
            var rootNode = tree.GetRoot();
            var spans = new List<(int Start, int End, string Name)>();
            foreach (var field in rootNode.DescendantNodes().OfType<FieldDeclarationSyntax>())
            {
                var isConst = field.Modifiers.Any(m => m.ValueText == "const");
                var isStaticReadonly = field.Modifiers.Any(m => m.ValueText == "static")
                    && field.Modifiers.Any(m => m.ValueText == "readonly");
                if (!isConst && !isStaticReadonly) continue;
                var type = field.Declaration.Type;
                bool scalar = type is PredefinedTypeSyntax p && (p.Keyword.ValueText == "int" || p.Keyword.ValueText == "string");
                bool array = type is ArrayTypeSyntax at && at.ElementType is PredefinedTypeSyntax ep
                    && (ep.Keyword.ValueText == "int" || ep.Keyword.ValueText == "string");
                if (!scalar && !array) continue;
                var variables = field.Declaration.Variables.ToList();
                var unused = variables.Where(v => counts.TryGetValue(v.Identifier.ValueText, out var n) && n == 1).ToList();
                if (unused.Count == 0) continue;
                if (unused.Count != variables.Count)
                {
                    skipped.Add((Path.GetFileName(path), string.Join(",", unused.Select(v => v.Identifier.ValueText))));
                    continue;
                }
                var startPos = field.SpanStart;
                var lineStart = startPos == 0 ? 0 : text.LastIndexOf('\n', startPos - 1) + 1;
                var endPos = field.Span.End;
                var lineEnd = text.IndexOf('\n', endPos);
                lineEnd = lineEnd < 0 ? text.Length : lineEnd + 1;
                foreach (var v in variables) spans.Add((lineStart, lineEnd, v.Identifier.ValueText));
            }
            if (spans.Count == 0) continue;
            var sb = new StringBuilder(text);
            foreach (var span in spans.OrderByDescending(s => s.Start))
            {
                sb.Remove(span.Start, span.End - span.Start);
                removed.Add((Path.GetFileName(path), span.Name));
            }
            if (!dry) WriteText(path, sb.ToString());
        }
        Console.WriteLine($"unused constants removed: {removed.Count}, skipped mixed declarations: {skipped.Count}"
            + (dry ? "  (dry run)" : ""));
        foreach (var (file, name) in removed) Console.WriteLine($"  - {file}: {name}");
        foreach (var (file, name) in skipped) Console.WriteLine($"  ! {file}: {name} (partially used)");
        return 0;
    }

    // --rename-single：单卡文件归位 <ID>.cs。只改文件名，命名空间和类名不变。
    private static int RenameSingleCards(string league, bool dry)
    {
        var renamed = new List<(string From, string To)>();
        var skipped = new List<(string File, string Why)>();
        var alreadyId = 0;
        var existingNames = new HashSet<string>(
            Directory.EnumerateFiles(league, "*.cs", SearchOption.TopDirectoryOnly)
                .Select(p => Path.GetFileNameWithoutExtension(p)), StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(league, "*.cs", SearchOption.TopDirectoryOnly)
                     .OrderBy(p => p, StringComparer.Ordinal).ToList())
        {
            var text = File.ReadAllText(path);
            var fileRoot = CSharpSyntaxTree.ParseText(text).GetRoot();
            var attrs = fileRoot.DescendantNodes().OfType<AttributeSyntax>()
                .Where(a => LastIdentifier(a.Name) == "LeagueCard").ToList();
            if (attrs.Count == 0) continue;
            if (attrs.Count != 1)
            {
                skipped.Add((Path.GetFileName(path), $"{attrs.Count} LeagueCard attributes"));
                continue;
            }
            var argList = attrs[0].ArgumentList;
            var firstArg = argList == null ? null : argList.Arguments.FirstOrDefault()?.Expression;
            string id = null;
            if (firstArg is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.StringLiteralExpression))
                id = lit.Token.Value as string;
            if (string.IsNullOrEmpty(id))
            {
                skipped.Add((Path.GetFileName(path), "no literal card id in LeagueCard"));
                continue;
            }
            var types = fileRoot.DescendantNodes().OfType<BaseTypeDeclarationSyntax>().ToList();
            if (types.Count != 1 || types[0] is not ClassDeclarationSyntax)
            {
                skipped.Add((Path.GetFileName(path), $"{types.Count} type declarations"));
                continue;
            }
            var ns = types[0].Ancestors().OfType<NamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString();
            if (ns != "SabberStoneCore.CardSets.Client.Sets.League")
            {
                skipped.Add((Path.GetFileName(path), $"namespace {ns} is not League"));
                continue;
            }
            var baseName = Path.GetFileNameWithoutExtension(path);
            if (baseName == id)
            {
                alreadyId++;
                continue;
            }
            if (!Regex.IsMatch(id, @"^[A-Za-z0-9_]+$"))
            {
                skipped.Add((Path.GetFileName(path), $"unsafe card id {id}"));
                continue;
            }
            if (existingNames.Contains(id))
            {
                skipped.Add((Path.GetFileName(path), $"target {id}.cs already exists"));
                continue;
            }
            if (!dry) File.Move(path, Path.Combine(league, id + ".cs"));
            existingNames.Remove(baseName);
            existingNames.Add(id);
            renamed.Add((baseName + ".cs", id + ".cs"));
        }
        Console.WriteLine($"single-card files renamed: {renamed.Count}, already id-named: {alreadyId}, "
            + $"skipped: {skipped.Count}" + (dry ? "  (dry run)" : ""));
        foreach (var r in renamed.Take(10)) Console.WriteLine($"  ~ {r.From} -> {r.To}");
        if (renamed.Count > 10) Console.WriteLine($"  … and {renamed.Count - 10} more");
        foreach (var (file, why) in skipped) Console.WriteLine("  ! " + file + ": " + why);
        return 0;
    }

    private static string LastIdentifier(SyntaxNode node)
    {
        return node.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
            .Select(n => n.Identifier.ValueText).LastOrDefault();
    }

    private static string GitRoot()
    {
        var dir = Directory.GetCurrentDirectory();
        while (dir != null && !File.Exists(Path.Combine(dir, "facts", "league", "wild.json")))
            dir = Path.GetDirectoryName(dir)!;
        return dir ?? Directory.GetCurrentDirectory();
    }

    private static int LineOf(SyntaxTree tree, int pos) => tree.GetText().Lines.IndexOf(pos);

    private static string IndentOf(string text, int pos)
    {
        var start = text.LastIndexOf('\n', Math.Max(pos - 1, 0)) + 1;
        var spaces = 0;
        while (start + spaces < text.Length && text[start + spaces] == ' ') spaces++;
        return text.Substring(start, spaces);
    }

    private static string Tidy(string text) => Regex.Replace(text, @"(\r?\n){3,}", "\n\n").TrimEnd() + "\n";
}
