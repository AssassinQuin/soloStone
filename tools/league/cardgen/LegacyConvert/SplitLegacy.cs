using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static partial class Program
{
    private const string LegacyDefinitionPrefix = "Define_";

    private sealed record LegacySource(string Text, NamespaceDeclarationSyntax Namespace,
        ClassDeclarationSyntax Type, string NewLine, string Indent)
    {
        public string Header => Text[..Namespace.SpanStart];
    }

    private sealed record LegacyCardMove(LegacySource Source, string Id, string Parameters, string Body);

    private static int SplitLegacy(string root, bool dry)
    {
        var cardSets = Path.Combine(root, "engine", "SabberStoneCore", "src", "CardSets");
        var legacy = Path.Combine(cardSets, "Legacy");
        var league = Path.Combine(cardSets, "Client", "Sets", "League");
        var destinations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var dispatchers = new Dictionary<string, string>(StringComparer.Ordinal);
        var allIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int add = 0, index = 0, aliases = 0, merged = 0, staged = 0, alreadySplit = 0;
        var paths = new[] { cardSets, Path.Combine(cardSets, "Standard") }
            .SelectMany(directory => Directory.GetFiles(directory, "*CardsGen.cs"))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        try
        {
            if (paths.Length == 0)
                throw new InvalidDataException($"没有找到旧注册类：{cardSets}");
            foreach (var path in paths)
            {
                var content = File.ReadAllText(path);
                var unit = ParseLegacyUnit(content, path);
                if (unit.Members.Count != 1 || unit.Members[0] is not NamespaceDeclarationSyntax ns
                    || ns.Members.Count != 1 || ns.Members[0] is not ClassDeclarationSyntax type
                    || type.Identifier.ValueText != Path.GetFileNameWithoutExtension(path)
                    || ns.Usings.Count != 0 || ns.Externs.Count != 0 || unit.Externs.Count != 0
                    || unit.AttributeLists.Count != 0 || type.TypeParameterList != null
                    || type.ParameterList != null)
                    throw LegacyShape(unit, "旧注册文件应只有一个块式命名空间和一个同名普通类");

                var nl = content.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
                var source = new LegacySource(content, ns, type, nl, LegacyIndent(content, type.SpanStart));
                var changes = new List<(TextSpan Span, string Text)>();
                var partial = type.Modifiers.Any(SyntaxKind.PartialKeyword);
                var initializerCount = 0;
                foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (!method.ParameterList.Parameters.Any(parameter => parameter.Identifier.ValueText == "cards"))
                        continue;
                    initializerCount++;
                    if (method.ParameterList.Parameters.Count != 1 || method.Body == null
                        || !method.Modifiers.Any(SyntaxKind.StaticKeyword) || method.Body.ContainsDirectives)
                        throw LegacyShape(method, "旧注册方法的参数、方法体或条件编译形状未知");

                    var parameter = method.ParameterList.Parameters[0];
                    if (parameter.Modifiers.Count != 0 || parameter.Type is not GenericNameSyntax dictionary
                        || dictionary.Identifier.ValueText is not ("IDictionary" or "Dictionary")
                        || dictionary.TypeArgumentList.Arguments.Count != 2
                        || dictionary.TypeArgumentList.Arguments[0].ToString() != "string"
                        || dictionary.TypeArgumentList.Arguments[1].ToString() != "CardDef")
                        throw LegacyShape(parameter, "旧注册方法应接收单个 cards 字典参数");

                    var statements = method.Body.Statements;
                    var locals = new Dictionary<StatementSyntax, LocalDeclarationStatementSyntax>();
                    var captures = new Dictionary<StatementSyntax, List<LocalDeclarationStatementSyntax>>();
                    PlanLegacyLocals(statements, locals, captures);
                    for (int i = 0; i < statements.Count; i++)
                    {
                        var statement = statements[i];
                        if (statement is LocalDeclarationStatementSyntax declaration)
                        {
                            if (!IsAliasDeclaration(declaration)) continue;
                            if (i + 1 == statements.Count || statements[++i] is not ForEachStatementSyntax loop)
                                throw LegacyShape(declaration, "找不到紧随别名表的 foreach");
                            var entries = ReadLegacyAliases(declaration, loop);
                            for (int aliasIndex = 0; aliasIndex < entries.Count; aliasIndex++)
                            {
                                var (id, original) = entries[aliasIndex];
                                var leading = aliasIndex == 0 ? declaration.GetLeadingTrivia().ToFullString()
                                    : LegacyIndent(content, declaration.SpanStart);
                                var trailing = aliasIndex == entries.Count - 1
                                    ? loop.GetTrailingTrivia().ToFullString() : nl;
                                Stage(new LegacyCardMove(source, id, parameter.ToString(),
                                    leading + $"cards.Add({SyntaxFactory.Literal(id)}, cards[{SyntaxFactory.Literal(original)}]);"
                                    + trailing));
                                aliases++;
                            }
                            LegacyReplace(changes, source, declaration, loop,
                                entries.Select(entry => LegacyDefinitionPrefix + entry.Id + "(cards);"));
                            continue;
                        }

                        if (ReadLegacyCardId(statement, out var isIndex) is string cardId)
                        {
                            var first = locals.GetValueOrDefault(statement);
                            var arguments = captures.GetValueOrDefault(statement) ?? [];
                            var parameters = new[] { parameter.ToString() }.Concat(arguments.Select(local =>
                                $"{local.Declaration.Type} {local.Declaration.Variables[0].Identifier.Text}"));
                            var callArguments = new[] { "cards" }.Concat(arguments.Select(local =>
                                local.Declaration.Variables[0].Identifier.Text));
                            Stage(new LegacyCardMove(source, cardId, string.Join(", ", parameters),
                                (first?.ToFullString() ?? "") + statement.ToFullString()));
                            LegacyReplace(changes, source, first ?? statement, statement,
                                [$"{LegacyDefinitionPrefix}{cardId}({string.Join(", ", callArguments)});"]);
                            if (isIndex) index++;
                            else add++;
                            continue;
                        }

                        if (statement is ExpressionStatementSyntax
                            {
                                Expression: InvocationExpressionSyntax
                                {
                                    Expression: IdentifierNameSyntax callee,
                                    ArgumentList.Arguments: var argumentsList
                                }
                            } && argumentsList.Count > 0 && IsLegacyName(argumentsList[0].Expression, "cards"))
                        {
                            var calleeName = callee.Identifier.ValueText;
                            if (calleeName.StartsWith(LegacyDefinitionPrefix, StringComparison.Ordinal) && partial)
                            {
                                VerifyExisting(source, calleeName[LegacyDefinitionPrefix.Length..]);
                                alreadySplit++;
                                continue;
                            }
                            if (argumentsList.Count == 1 && type.Members.OfType<MethodDeclarationSyntax>()
                                .Any(candidate => candidate.Identifier.ValueText == calleeName
                                    && candidate.ParameterList.Parameters.Count == 1
                                    && candidate.ParameterList.Parameters[0].Identifier.ValueText == "cards"))
                                continue;
                        }

                        throw LegacyShape(statement, "无法识别的旧注册语句");
                    }
                }

                if (initializerCount == 0)
                    throw LegacyShape(type, "没有发现旧注册方法");
                if (changes.Count == 0) continue;
                if (!partial)
                    changes.Add((new TextSpan(type.Keyword.SpanStart, 0), "partial "));
                var updated = new StringBuilder(content);
                foreach (var (span, replacement) in changes.OrderByDescending(change => change.Span.Start))
                    updated.Remove(span.Start, span.Length).Insert(span.Start, replacement);
                var written = updated.ToString();
                ParseLegacyUnit(written, path);
                dispatchers.Add(path, written);
            }
        }
        catch (InvalidDataException ex)
        {
            Console.Error.WriteLine($"旧定义拆分预检失败，未写入：{ex.Message}");
            return 1;
        }

        if (!dry && (destinations.Count > 0 || dispatchers.Count > 0))
        {
            Directory.CreateDirectory(legacy);
            // 先写定义，再更新调用点。中断后可利用完全一致的目标内容继续。
            foreach (var (path, content) in destinations)
            {
                if (File.Exists(path)) WriteText(path, content);
                else File.WriteAllText(path, content);
            }
            foreach (var (path, content) in dispatchers) WriteText(path, content);
        }

        Console.WriteLine($"旧定义拆分{(dry ? "（预检）" : "")}：扫描 {paths.Length} 个类，更新 {dispatchers.Count} 个；"
            + $"Add {add}，索引赋值 {index}，别名 {aliases}，其中合并 {merged}，已有目标 {staged}；"
            + $"已拆调用 {alreadySplit}，跳过 0。");
        return 0;

        void ClaimId(string id)
        {
            if (id.Length == 0 || id.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '_')
                || !allIds.Add(id))
                throw new InvalidDataException($"卡 ID 无效、重复或仅大小写不同：{id}");
        }

        void Stage(LegacyCardMove move)
        {
            ClaimId(move.Id);
            var standalonePath = Path.Combine(legacy, move.Id + ".cs");
            var leaguePath = Path.Combine(league, move.Id + ".cs");
            var leagueText = File.Exists(leaguePath) ? File.ReadAllText(leaguePath) : null;
            var leagueUnit = leagueText == null ? null : ParseLegacyUnit(leagueText, leaguePath);
            var combine = leagueUnit != null && RegistersLegacy(leagueUnit, move.Id);
            if (combine && (File.Exists(standalonePath)
                || leagueUnit.Members.OfType<FileScopedNamespaceDeclarationSyntax>().Any()))
                throw new InvalidDataException($"旧定义无法追加到 {leaguePath}");

            var fragment = RenderLegacyCard(move, combine);
            var output = combine ? leaguePath : standalonePath;
            var existing = combine ? leagueText : File.Exists(output) ? File.ReadAllText(output) : null;
            if (combine) merged++;
            if (combine ? existing.EndsWith(fragment, StringComparison.Ordinal) : existing == fragment)
            {
                staged++;
                return;
            }
            if (existing != null && (!combine || ContainsLegacyDefinition(leagueUnit, move.Source, move.Id)))
                throw new InvalidDataException($"目标已有不同的旧定义：{output}");
            var proposed = combine ? existing.TrimEnd('\r', '\n') + move.Source.NewLine + move.Source.NewLine + fragment
                : fragment;
            ParseLegacyUnit(proposed, output);
            destinations.Add(output, proposed);
        }

        void VerifyExisting(LegacySource source, string id)
        {
            ClaimId(id);
            var standalonePath = Path.Combine(legacy, id + ".cs");
            var leaguePath = Path.Combine(league, id + ".cs");
            var leagueUnit = File.Exists(leaguePath) ? ParseLegacyUnit(File.ReadAllText(leaguePath), leaguePath) : null;
            if (leagueUnit != null && RegistersLegacy(leagueUnit, id))
            {
                if (!File.Exists(standalonePath) && ContainsLegacyDefinition(leagueUnit, source, id)) return;
                throw new InvalidDataException($"旧定义缺失或重复：{leaguePath}");
            }
            if (!File.Exists(standalonePath)
                || !ContainsLegacyDefinition(ParseLegacyUnit(File.ReadAllText(standalonePath), standalonePath), source, id))
                throw new InvalidDataException($"旧定义缺失：{standalonePath}");
        }
    }

    private static CompilationUnitSyntax ParseLegacyUnit(string text, string path)
    {
        var tree = CSharpSyntaxTree.ParseText(text, path: path);
        Check(tree);
        if (tree.GetRoot().DescendantTrivia().Any(trivia => trivia.IsKind(SyntaxKind.IfDirectiveTrivia)))
            Check(CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(preprocessorSymbols: ["NOSPAN"]), path));
        return tree.GetCompilationUnitRoot();

        static void Check(SyntaxTree tree)
        {
            if (tree.GetDiagnostics().FirstOrDefault(item => item.Severity == DiagnosticSeverity.Error) is Diagnostic error)
                throw new InvalidDataException(error.ToString());
        }
    }

    private static InvalidDataException LegacyShape(SyntaxNode node, string message)
    {
        var location = node.GetLocation().GetLineSpan();
        return new InvalidDataException($"{location.Path}:{location.StartLinePosition.Line + 1}：{message}");
    }

    private static bool IsLegacyName(ExpressionSyntax expression, string name) =>
        expression is IdentifierNameSyntax identifier && identifier.Identifier.ValueText == name;

    private static string LegacyLiteral(ExpressionSyntax expression) =>
        expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)
            ? literal.Token.ValueText : null;

    private static string ReadLegacyCardId(StatementSyntax statement, out bool isIndex)
    {
        isIndex = false;
        if (statement is not ExpressionStatementSyntax expression) return null;
        if (expression.Expression is InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Expression: var receiver, Name.Identifier.ValueText: "Add" },
                ArgumentList.Arguments: var args
            } && IsLegacyName(receiver, "cards") && args.Count == 2)
            return LegacyLiteral(args[0].Expression);
        if (expression.Expression is AssignmentExpressionSyntax
            {
                Left: ElementAccessExpressionSyntax { Expression: var dictionary, ArgumentList.Arguments: var keys }
            } assignment && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
            && IsLegacyName(dictionary, "cards") && keys.Count == 1)
        {
            isIndex = true;
            return LegacyLiteral(keys[0].Expression);
        }
        return null;
    }

    private static bool IsAliasDeclaration(LocalDeclarationStatementSyntax local) =>
        local.Declaration.Variables.Count == 1 && local.Declaration.Variables[0].Identifier.ValueText == "aliases";

    private static List<(string Id, string Original)> ReadLegacyAliases(
        LocalDeclarationStatementSyntax local, ForEachStatementSyntax loop)
    {
        if (local.Declaration.Variables[0].Initializer?.Value is not ObjectCreationExpressionSyntax
            {
                Type: GenericNameSyntax { Identifier.ValueText: "Dictionary", TypeArgumentList.Arguments: var types },
                Initializer: { } values
            } creation || types.Count != 2 || types.Any(type => type.ToString() != "string")
            || creation.ArgumentList?.Arguments.Count > 0
            || loop.Type is not GenericNameSyntax { Identifier.ValueText: "KeyValuePair", TypeArgumentList.Arguments: var loopTypes }
            || loopTypes.Count != 2 || loopTypes.Any(type => type.ToString() != "string")
            || !IsLegacyName(loop.Expression, "aliases")
            || loop.Statement is not ExpressionStatementSyntax
            {
                Expression: InvocationExpressionSyntax
                {
                    Expression: MemberAccessExpressionSyntax { Expression: var receiver, Name.Identifier.ValueText: "Add" },
                    ArgumentList.Arguments: var args
                }
            } || !IsLegacyName(receiver, "cards") || args.Count != 2
            || !AliasMember(args[0].Expression, "Key")
            || args[1].Expression is not ElementAccessExpressionSyntax
            {
                Expression: var dictionary, ArgumentList.Arguments: var keys
            } || !IsLegacyName(dictionary, "cards") || keys.Count != 1 || !AliasMember(keys[0].Expression, "Value")
            || local.DescendantTrivia().Concat(loop.DescendantTrivia()).Any(trivia =>
                (local.Span.Contains(trivia.Span) || loop.Span.Contains(trivia.Span))
                && (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)))
            || values.Expressions.Count == 0)
            throw LegacyShape(local, "无法按原顺序展开别名表");

        var entries = new List<(string Id, string Original)>();
        foreach (var expression in values.Expressions)
        {
            if (expression is not InitializerExpressionSyntax { Expressions.Count: 2 } pair
                || LegacyLiteral(pair.Expressions[0]) is not string alias
                || LegacyLiteral(pair.Expressions[1]) is not string original)
                throw LegacyShape(expression, "别名表条目应为两个字符串字面量");
            entries.Add((alias, original));
        }
        return entries;

        bool AliasMember(ExpressionSyntax expression, string member) =>
            expression is MemberAccessExpressionSyntax access && access.Name.Identifier.ValueText == member
                && IsLegacyName(access.Expression, loop.Identifier.ValueText);
    }

    private static void PlanLegacyLocals(SyntaxList<StatementSyntax> statements,
        Dictionary<StatementSyntax, LocalDeclarationStatementSyntax> locals,
        Dictionary<StatementSyntax, List<LocalDeclarationStatementSyntax>> captures)
    {
        for (int i = 0; i < statements.Count; i++)
        {
            if (statements[i] is not LocalDeclarationStatementSyntax local || IsAliasDeclaration(local)) continue;
            if (local.Declaration.Variables.Count != 1 || local.Declaration.Variables[0].Initializer == null
                || local.UsingKeyword.RawKind != 0 || local.AwaitKeyword.RawKind != 0
                || local.Declaration.Type is RefTypeSyntax)
                throw LegacyShape(local, "旧注册局部变量声明形状未知");

            var name = local.Declaration.Variables[0].Identifier.ValueText;
            var uses = statements.Skip(i + 1).Select(statement => (Statement: statement, References: statement
                .DescendantNodes().OfType<IdentifierNameSyntax>()
                .Where(reference => reference.Identifier.ValueText == name
                    && !(reference.Parent is MemberAccessExpressionSyntax access && access.Name == reference))
                .ToArray())).Where(use => use.References.Length > 0).ToArray();
            // 仅供紧邻卡牌使用的初始化随卡移动，保持求值顺序和闭包对象。
            if (uses.Length == 1 && uses[0].Statement == statements[i + 1]
                && ReadLegacyCardId(uses[0].Statement, out _) != null)
            {
                locals.Add(uses[0].Statement, local);
                continue;
            }
            // 共享任务在原作用域构造一次。遇到重赋值、推断类型或非卡牌引用时保留人工检查。
            if (uses.Length == 0) continue;
            if (local.Declaration.Type.IsVar || local.Modifiers.Count != 0
                || uses.Any(use => !IsExistingLegacyCall(use.Statement)
                    && (ReadLegacyCardId(use.Statement, out _) == null || use.References.Any(IsLegacyWrite))))
                throw LegacyShape(local, $"无法安全传递局部变量 {name}");
            foreach (var use in uses.Where(use => !IsExistingLegacyCall(use.Statement)))
            {
                if (!captures.TryGetValue(use.Statement, out var declarations))
                    captures.Add(use.Statement, declarations = []);
                declarations.Add(local);
            }
        }
    }

    private static bool IsExistingLegacyCall(StatementSyntax statement) =>
        statement is ExpressionStatementSyntax
        {
            Expression: InvocationExpressionSyntax { Expression: IdentifierNameSyntax callee }
        } && callee.Identifier.ValueText.StartsWith(LegacyDefinitionPrefix, StringComparison.Ordinal);

    private static bool IsLegacyWrite(IdentifierNameSyntax reference) => reference.Ancestors().Any(ancestor => ancestor switch
    {
        AssignmentExpressionSyntax assignment => assignment.Left.Span.Contains(reference.Span),
        ArgumentSyntax argument => argument.RefKindKeyword.RawKind != 0,
        PostfixUnaryExpressionSyntax postfix => postfix.IsKind(SyntaxKind.PostIncrementExpression)
            || postfix.IsKind(SyntaxKind.PostDecrementExpression),
        PrefixUnaryExpressionSyntax prefix => prefix.IsKind(SyntaxKind.PreIncrementExpression)
            || prefix.IsKind(SyntaxKind.PreDecrementExpression) || prefix.IsKind(SyntaxKind.AddressOfExpression),
        _ => false
    });

    private static bool RegistersLegacy(CompilationUnitSyntax unit, string id) =>
        unit.DescendantNodes().OfType<AttributeSyntax>().Any(attribute =>
            attribute.Name.ToString() is "LeagueCard" or "LeagueCardAttribute"
            && attribute.ArgumentList is { Arguments.Count: > 1 } list
            && LegacyLiteral(list.Arguments[0].Expression) == id
            && list.Arguments.Any(argument => argument.NameEquals?.Name.Identifier.ValueText == "UsesLegacy"
                && argument.Expression.IsKind(SyntaxKind.TrueLiteralExpression)));

    private static bool ContainsLegacyDefinition(CompilationUnitSyntax unit, LegacySource source, string id) =>
        unit.Members.OfType<NamespaceDeclarationSyntax>().Where(ns => ns.Name.ToString() == source.Namespace.Name.ToString())
            .SelectMany(ns => ns.Members.OfType<ClassDeclarationSyntax>())
            .Any(type => type.Identifier.ValueText == source.Type.Identifier.ValueText
                && type.Modifiers.Any(SyntaxKind.PartialKeyword)
                && type.Members.OfType<MethodDeclarationSyntax>()
                    .Any(method => method.Identifier.ValueText == LegacyDefinitionPrefix + id));

    private static string LegacyIndent(string text, int position)
    {
        var lineStart = text.LastIndexOf('\n', Math.Max(0, position - 1)) + 1;
        return text[lineStart..position];
    }

    private static void LegacyReplace(List<(TextSpan Span, string Text)> changes, LegacySource source,
        StatementSyntax first, StatementSyntax last, IEnumerable<string> calls)
    {
        var leading = first.GetLeadingTrivia().ToFullString();
        var indent = LegacyIndent(source.Text, first.SpanStart);
        var beforeComment = leading[..LegacyBlankLines(leading)];
        var replacement = beforeComment + string.Join(source.NewLine, calls.Select(call => indent + call))
            + source.NewLine;
        changes.Add((TextSpan.FromBounds(first.FullSpan.Start, last.FullSpan.End), replacement));
    }

    private static string RenderLegacyCard(LegacyCardMove move, bool combine)
    {
        var source = move.Source;
        var nl = source.NewLine;
        var indent = source.Indent;
        var modifiers = source.Type.Modifiers.Select(modifier => modifier.Text)
            .Where(modifier => modifier != "partial").Append("partial");
        var body = move.Body[LegacyBlankLines(move.Body)..].TrimEnd('\r', '\n');
        var header = source.Header;
        var builder = new StringBuilder();
        if (!combine) builder.Append(header);
        builder.Append("namespace ").Append(source.Namespace.Name).Append(nl).Append('{').Append(nl);
        if (combine)
        {
            foreach (var line in header.TrimEnd('\r', '\n').Split(nl))
            {
                if (line.Length > 0) builder.Append(indent).Append(line);
                builder.Append(nl);
            }
            builder.Append(nl);
        }
        builder.Append(indent).AppendJoin(' ', modifiers).Append(" class ").Append(source.Type.Identifier.Text)
            .Append(nl).Append(indent).Append('{').Append(nl)
            .Append(indent).Append(indent).Append("private static void ").Append(LegacyDefinitionPrefix)
            .Append(move.Id).Append('(').Append(move.Parameters).Append(')').Append(nl)
            .Append(indent).Append(indent).Append('{').Append(nl).Append(body).Append(nl)
            .Append(indent).Append(indent).Append('}').Append(nl).Append(indent).Append('}').Append(nl)
            .Append('}').Append(nl);
        var result = builder.ToString();
        if (!combine) return result;
        // using 移入命名空间后同名类型优先于兄弟命名空间，显式限定旧代码的 Enchants。
        var unit = ParseLegacyUnit(result, move.Id + ".cs");
        var names = unit.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
            .Where(node => node.Expression is IdentifierNameSyntax { Identifier.ValueText: "Enchants" }
                && node.Name.Identifier.ValueText == "Enchants");
        return unit.ReplaceNodes(names, (node, _) =>
            SyntaxFactory.ParseExpression("global::SabberStoneCore.Enchants.Enchants").WithTriviaFrom(node)).ToFullString();
    }

    private static int LegacyBlankLines(string text)
    {
        int start = 0;
        for (int index = 0; index < text.Length && char.IsWhiteSpace(text[index]); index++)
            if (text[index] == '\n') start = index + 1;
        return start;
    }
}
