using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using System.Text.Json;

// 读取公开卡表，把经过校验的旧 Version 改钉行为指纹。
internal static partial class Program
{
    private static int SplitPins(string root, bool dry)
    {
        var rows = LoadFingerprintRows(root);
        using var wild = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "facts/league/wild.json")));
        foreach (var row in wild.RootElement.GetProperty("overlay").GetProperty("cards").EnumerateArray())
        {
            if (row.TryGetProperty("fp", out _))
                rows.Add(row.GetProperty("id").GetString()!, row);
        }

        var client = Path.Combine(root, "engine/SabberStoneCore/src/CardSets/Client");
        var trees = new List<SyntaxTree>();
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        foreach (var path in Directory.EnumerateFiles(Path.Combine(client, "Sets"), "*.cs", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal))
        {
            using var reader = new StreamReader(path, utf8, detectEncodingFromByteOrderMarks: true);
            var source = reader.ReadToEnd();
            trees.Add(CSharpSyntaxTree.ParseText(source, path: path, encoding: reader.CurrentEncoding));
        }

        // 同一个 partial 类的 dbf 常量可能声明在另一张卡的文件里。
        var attributePath = Path.Combine(client, "LeagueCardAttribute.cs");
        var bindingTrees = File.Exists(attributePath)
            ? trees.Append(CSharpSyntaxTree.ParseText(File.ReadAllText(attributePath), path: attributePath))
            : trees;
        var compilation = CSharpCompilation.Create("SplitPins", bindingTrees,
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var errors = new List<string>();
        var updates = new List<(SyntaxTree Tree, List<TextChange> Changes)>();
        foreach (var tree in trees)
        {
            var parseErrors = tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            if (parseErrors.Length > 0)
            {
                errors.AddRange(parseErrors.Select(d => d.ToString()));
                continue;
            }

            var unit = tree.GetRoot();
            if (unit.DescendantTrivia().Any(trivia => trivia.IsKind(SyntaxKind.DisabledTextTrivia)
                && trivia.ToString().Contains("LeagueCard", StringComparison.Ordinal)))
            {
                errors.Add($"{tree.FilePath}: LeagueCard in a disabled preprocessor branch");
                continue;
            }

            var semantics = compilation.GetSemanticModel(tree);
            var changes = new List<TextChange>();
            foreach (var attribute in unit.DescendantNodes().OfType<AttributeSyntax>().Where(IsSplitAttribute))
            {
                var line = LineOf(tree, attribute.SpanStart) + 1;
                var location = $"{Path.GetRelativePath(root, tree.FilePath)}:{line}";
                var arguments = attribute.ArgumentList?.Arguments ?? default;
                var positional = arguments.Where(arg => arg.NameEquals is null).ToArray();
                var id = SplitAttributeId(attribute);
                if (positional.Length != 2 || positional.Any(arg => arg.NameColon is not null)
                    || string.IsNullOrEmpty(id))
                {
                    errors.Add($"{location}: expected a literal card id and a dbf argument");
                    continue;
                }

                if (!seen.Add(id))
                {
                    errors.Add($"{location}: duplicate LeagueCard registration for {id}");
                    continue;
                }

                var versions = arguments.Where(arg => arg.NameEquals?.Name.Identifier.ValueText == "Version").ToArray();
                if (!rows.TryGetValue(id, out var row))
                {
                    if (versions.Length != 0)
                        errors.Add($"{location}: {id} has a Version but no public fingerprint row");
                    continue;
                }

                var dbf = semantics.GetConstantValue(positional[1].Expression);
                if (!dbf.HasValue || dbf.Value is not int value || value != row.GetProperty("dbf").GetInt32())
                {
                    errors.Add($"{location}: {id} dbf argument does not match the public fingerprint row");
                    continue;
                }

                if (versions.Length != 1 || versions[0].Expression is not LiteralExpressionSyntax version
                    || !version.IsKind(SyntaxKind.StringLiteralExpression) || version.Token.Value is not string pin)
                {
                    errors.Add($"{location}: {id} requires one literal Version");
                    continue;
                }

                if (row.GetProperty("fp").ValueKind != JsonValueKind.String
                    || string.IsNullOrEmpty(row.GetProperty("fp").GetString())
                    || !row.TryGetProperty("behaviorFp", out var behavior)
                    || behavior.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(behavior.GetString()))
                {
                    errors.Add($"{location}: {id} public row requires fp and behaviorFp strings");
                    continue;
                }

                var behaviorPin = behavior.GetString()!;
                if (pin == behaviorPin)
                    continue;
                if (pin != row.GetProperty("fp").GetString())
                {
                    errors.Add($"{location}: {id} Version matches neither fp nor behaviorFp");
                    continue;
                }

                changes.Add(new TextChange(version.Span, SyntaxFactory.Literal(behaviorPin).Text));
            }

            if (changes.Count > 0)
                updates.Add((tree, changes));
        }

        if (errors.Count > 0)
        {
            foreach (var error in errors)
                Console.Error.WriteLine(error);
            return 1;
        }

        if (!dry)
        {
            foreach (var (tree, changes) in updates)
                File.WriteAllText(tree.FilePath, tree.GetText().WithChanges(changes).ToString(), tree.Encoding!);
        }

        Console.WriteLine($"split-pins: {updates.Sum(update => update.Changes.Count)} pins in {updates.Count} files{(dry ? " (dry run)" : "")}");
        return 0;
    }
}
