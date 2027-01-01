using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Program
{
    private sealed record SplitCard(string Id, string Path, AttributeSyntax Attribute, MethodDeclarationSyntax Method);

    private sealed record SplitSource(string Path, string Text, CompilationUnitSyntax Unit, List<SplitCard> Cards);

    private static int SplitAttributes(string root, bool dry)
    {
        var client = Path.Combine(root, "engine/SabberStoneCore/src/CardSets/Client");
        var league = Path.Combine(client, "Sets", "League");
        var paths = Directory.EnumerateFiles(client, "*.cs", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal).ToArray();
        var occupied = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
        var ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var sources = new List<SplitSource>();
        var failures = new List<string>();
        foreach (var path in paths)
        {
            var text = File.ReadAllText(path);
            if (!text.Contains("LeagueCard", StringComparison.Ordinal)) continue;
            var unit = CSharpSyntaxTree.ParseText(text, path: path).GetCompilationUnitRoot();
            if (unit.DescendantTrivia().Any(trivia => trivia.IsKind(SyntaxKind.DisabledTextTrivia)
                && trivia.ToString().Contains("LeagueCard", StringComparison.Ordinal)))
                failures.Add($"{path}: LeagueCard in a disabled preprocessor branch");
            var cards = new List<SplitCard>();
            foreach (var attribute in unit.DescendantNodes().OfType<AttributeSyntax>().Where(IsSplitAttribute))
            {
                var id = SplitAttributeId(attribute);
                if (string.IsNullOrEmpty(id) || !id.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '_')
                    || attribute.Parent?.Parent is not MethodDeclarationSyntax method
                    || method.Parent is not ClassDeclarationSyntax)
                {
                    failures.Add($"{path}:{LineOf(unit.SyntaxTree, attribute.SpanStart) + 1}: unsupported LeagueCard declaration");
                    continue;
                }
                var destination = Path.Combine(league, id + ".cs");
                if (!ids.TryAdd(id, path))
                    failures.Add($"{id}: duplicate registration in {ids[id]} and {path}");
                if (destination != path && (occupied.Contains(destination) || File.Exists(destination) || Directory.Exists(destination)))
                    failures.Add($"{id}: target already exists: {destination}");
                cards.Add(new SplitCard(id, destination, attribute, method));
            }
            if (cards.Count > 0) sources.Add(new SplitSource(path, text, unit, cards));
        }

        var renames = new List<(string Source, string Destination)>();
        var writes = new Dictionary<string, string>(StringComparer.Ordinal);
        var removes = new List<string>();
        var planned = new HashSet<string>(StringComparer.Ordinal);
        var methodNames = sources.SelectMany(source => source.Unit.DescendantTokens())
            .Where(token => token.IsKind(SyntaxKind.IdentifierToken)).Select(token => token.ValueText)
            .ToHashSet(StringComparer.Ordinal);
        if (failures.Count == 0)
        {
            foreach (var source in sources)
            {
                var firstCard = source.Cards[0];
                if (source.Cards.Count == 1 && firstCard.Path == source.Path)
                    planned.Add(firstCard.Id);
                else if (source.Cards.Count == 1 && IsSingleSplitClass(source.Unit, (ClassDeclarationSyntax)firstCard.Method.Parent))
                {
                    renames.Add((source.Path, firstCard.Path));
                    planned.Add(firstCard.Id);
                }
                else PlanSplitSource(source, methodNames, writes, removes, failures);
            }
        }

        foreach (var (path, contents) in writes)
        {
            var parsed = CSharpSyntaxTree.ParseText(contents, path: path);
            var error = parsed.GetDiagnostics().FirstOrDefault(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            if (error != null)
                failures.Add(error.ToString());
            var cards = parsed.GetRoot().DescendantNodes().OfType<AttributeSyntax>().Where(IsSplitAttribute).ToArray();
            if (cards.Length == 0) continue;
            var id = SplitAttributeId(cards[0]);
            if (id == null || cards.Length > 1 || path != Path.Combine(league, id + ".cs") || !planned.Add(id))
                failures.Add($"{path}: output has an unexpected registration");
        }
        if (failures.Count == 0 && !planned.SetEquals(ids.Keys))
            failures.Add("The split plan does not preserve the set of registration IDs.");

        if (failures.Count > 0)
        {
            foreach (var failure in failures) Console.Error.WriteLine(failure);
            return 1;
        }

        Console.WriteLine($"LeagueCard registrations: {ids.Count}; rename: {renames.Count}; "
            + $"create: {writes.Keys.Count(path => !occupied.Contains(path))}; "
            + $"update: {writes.Keys.Count(occupied.Contains)}; remove emptied sources: {removes.Count}; dry run: {dry}");
        if (dry) return 0;

        foreach (var (path, contents) in writes)
        {
            if (occupied.Contains(path)) WriteText(path, contents);
            else File.WriteAllText(path, contents);
        }
        foreach (var (source, destination) in renames) File.Move(source, destination);
        foreach (var path in removes) File.Delete(path);
        return 0;
    }

    private static bool IsSplitAttribute(AttributeSyntax attribute) =>
        LastIdentifier(attribute.Name) is "LeagueCard" or "LeagueCardAttribute";

    private static string SplitAttributeId(AttributeSyntax attribute) =>
        attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression is LiteralExpressionSyntax literal
            && literal.IsKind(SyntaxKind.StringLiteralExpression) ? literal.Token.ValueText : null;

    private static bool IsSingleSplitClass(CompilationUnitSyntax unit, ClassDeclarationSyntax type)
    {
        var members = unit.Members;
        while (members.Count == 1 && members[0] is BaseNamespaceDeclarationSyntax scope)
            members = scope.Members;
        return members.Count == 1 && members[0] == type
            && !type.Members.Any(member => member is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax);
    }

    private static void PlanSplitSource(SplitSource source, HashSet<string> methodNames,
        Dictionary<string, string> writes, List<string> removes, List<string> failures)
    {
        var registrations = source.Cards.GroupBy(card => (ClassDeclarationSyntax)card.Method.Parent).ToArray();
        if (registrations.Any(group => group.Key.Modifiers.Any(SyntaxKind.FileKeyword)
                || group.Key.ParameterList != null
                || group.Key.Ancestors().Any(node => node is not (BaseNamespaceDeclarationSyntax or CompilationUnitSyntax)))
            || source.Unit.AttributeLists.Count > 0
            || source.Unit.Usings.Any(directive => directive.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword)))
        {
            failures.Add($"{source.Path}: unsupported class or compilation-unit declarations");
            return;
        }
        // 方法内部的指令随登记方法移动。跨成员的指令需要同时知道其他配置下的声明。
        var methodSpans = source.Cards.Select(card => card.Method.Span).Distinct().ToArray();
        if (source.Unit.DescendantTrivia(descendIntoTrivia: true)
            .Any(trivia => trivia.IsDirective && !methodSpans.Any(span => span.Contains(trivia.Span))))
        {
            failures.Add($"{source.Path}: preprocessor directive outside a registration method");
            return;
        }

        var replacements = new Dictionary<ClassDeclarationSyntax, ClassDeclarationSyntax>();
        var newline = source.Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        foreach (var group in registrations)
        {
            var type = group.Key;
            var home = group.SingleOrDefault(card => card.Path == source.Path);
            var methods = group.GroupBy(card => card.Method).ToDictionary(items => items.Key, items => items.ToArray());
            var allMembersMove = home == null && type.Members.All(member =>
                member is MethodDeclarationSyntax method && methods.ContainsKey(method));
            if (allMembersMove) home = group.First();
            var owner = type;
            if (group.Any(card => card != home) && !type.Modifiers.Any(SyntaxKind.PartialKeyword))
                owner = type.AddModifiers(SyntaxFactory.Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(SyntaxFactory.Space));

            var kept = new List<MemberDeclarationSyntax>();
            foreach (var member in type.Members)
            {
                if (member is not MethodDeclarationSyntax method || !methods.TryGetValue(method, out var cards))
                {
                    kept.Add(member);
                    continue;
                }
                var primary = cards.Contains(home) ? home : cards[0];
                var implementation = cards.Length == 1 ? method : KeepSplitRegistration(method, primary.Id);
                if (primary == home) kept.Add(implementation);
                else AddSplitFile(source, type, SplitClassPart(owner, implementation), primary.Path, writes);

                foreach (var alias in cards.Where(card => card != primary))
                {
                    if (!TryMakeSplitForwarder(source, method, alias, methodNames, newline, out var forwarder))
                        failures.Add($"{source.Path}: unsupported shared registration signature for {alias.Id}");
                    else AddSplitFile(source, type, SplitClassPart(owner, forwarder), alias.Path, writes);
                }
            }

            owner = owner.WithMembers(SyntaxFactory.List(kept));
            if (allMembersMove) AddSplitFile(source, type, owner, home.Path, writes);
            replacements.Add(type, allMembersMove ? null : owner);
        }

        var remaining = RewriteSplitMembers(source.Unit.Members, replacements);
        if (remaining.Count == 0) removes.Add(source.Path);
        else
        {
            var updated = source.Unit.WithMembers(remaining).ToFullString();
            if (updated != source.Text) writes.Add(source.Path, updated);
        }
    }

    private static MethodDeclarationSyntax KeepSplitRegistration(MethodDeclarationSyntax method, string id)
    {
        var lists = new List<AttributeListSyntax>();
        foreach (var list in method.AttributeLists)
        {
            var attributes = list.Attributes;
            for (var index = attributes.Count - 1; index >= 0; index--)
            {
                var attribute = attributes[index];
                if (IsSplitAttribute(attribute) && SplitAttributeId(attribute) != id) attributes = attributes.RemoveAt(index);
            }
            if (attributes.Count > 0) lists.Add(list.WithAttributes(attributes));
        }
        return method.WithAttributeLists(SyntaxFactory.List(lists)).WithLeadingTrivia(method.GetLeadingTrivia());
    }

    private static bool TryMakeSplitForwarder(SplitSource source, MethodDeclarationSyntax method, SplitCard alias,
        HashSet<string> methodNames, string newline, out MethodDeclarationSyntax forwarder)
    {
        forwarder = null;
        if (!method.Modifiers.Any(SyntaxKind.StaticKeyword) || method.TypeParameterList != null
            || method.ReturnType is not PredefinedTypeSyntax result || !result.Keyword.IsKind(SyntaxKind.VoidKeyword)
            || method.ParameterList.Parameters.Count != 1 || method.ParameterList.Parameters[0].Modifiers.Count != 0
            || method.ParameterList.Parameters[0].AttributeLists.Count != 0)
            return false;

        var baseName = "Register_" + alias.Id;
        var name = baseName;
        for (var suffix = 2; !methodNames.Add(name); suffix++) name = baseName + "_" + suffix;
        var parameter = method.ParameterList.Parameters[0];
        var invocation = SyntaxFactory.InvocationExpression(SyntaxFactory.IdentifierName(method.Identifier.WithoutTrivia()),
            SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(
                SyntaxFactory.Argument(SyntaxFactory.IdentifierName(parameter.Identifier.WithoutTrivia())))));
        var indent = IndentOf(source.Text, alias.Attribute.SpanStart);
        var endOfLine = SyntaxFactory.EndOfLine(newline);
        var attributes = (AttributeListSyntax)alias.Attribute.Parent;
        if (attributes == method.AttributeLists[0])
            attributes = attributes.WithLeadingTrivia(SyntaxFactory.Whitespace(indent));
        attributes = attributes.WithAttributes(SyntaxFactory.SingletonSeparatedList(alias.Attribute.WithoutTrivia()));
        forwarder = SyntaxFactory.MethodDeclaration(result.WithoutTrivia(), name)
            .WithModifiers(SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PrivateKeyword), SyntaxFactory.Token(SyntaxKind.StaticKeyword)))
            .WithParameterList(method.ParameterList.WithoutTrivia())
            .WithExpressionBody(SyntaxFactory.ArrowExpressionClause(invocation))
            .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken))
            .NormalizeWhitespace(eol: newline)
            .WithLeadingTrivia(SyntaxFactory.Whitespace(indent))
            .WithTrailingTrivia(endOfLine)
            .WithAttributeLists(SyntaxFactory.SingletonList(attributes.WithTrailingTrivia(endOfLine)));
        return true;
    }

    private static ClassDeclarationSyntax SplitClassPart(ClassDeclarationSyntax type, MethodDeclarationSyntax method) =>
        type.WithAttributeLists(default).WithBaseList(null).WithConstraintClauses(default)
            .WithMembers(SyntaxFactory.SingletonList<MemberDeclarationSyntax>(method))
            .WithLeadingTrivia(type.GetLeadingTrivia().Reverse().TakeWhile(trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia)).Reverse());

    private static void AddSplitFile(SplitSource source, ClassDeclarationSyntax original, ClassDeclarationSyntax part,
        string path, Dictionary<string, string> writes)
    {
        MemberDeclarationSyntax member = part;
        foreach (var scope in original.Ancestors().OfType<BaseNamespaceDeclarationSyntax>())
            member = scope.WithMembers(SyntaxFactory.SingletonList(member));
        writes.Add(path, source.Unit.WithMembers(SyntaxFactory.SingletonList(member)).ToFullString());
    }

    private static SyntaxList<MemberDeclarationSyntax> RewriteSplitMembers(SyntaxList<MemberDeclarationSyntax> members,
        Dictionary<ClassDeclarationSyntax, ClassDeclarationSyntax> replacements)
    {
        var updated = new List<MemberDeclarationSyntax>();
        foreach (var member in members)
        {
            if (member is ClassDeclarationSyntax type && replacements.TryGetValue(type, out var replacement))
            {
                if (replacement != null) updated.Add(replacement);
            }
            else if (member is BaseNamespaceDeclarationSyntax scope)
            {
                var scoped = RewriteSplitMembers(scope.Members, replacements);
                if (scoped.Count != 0 || scope.Members.Count == 0) updated.Add(scope.WithMembers(scoped));
            }
            else updated.Add(member);
        }
        return SyntaxFactory.List(updated);
    }
}
