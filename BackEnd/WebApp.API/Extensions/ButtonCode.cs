using App.Application.Features.Designer;
using App.Application.Features.PageDesigner;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using System.Text;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The buttons that start another process (2026-12-05) in a process's code, read and written by the C# parser, so a comment or a
    /// string never misleads it: a [Command]'s [RowAction]s (a list's row buttons) and the process class's [StartButton]s. A new button
    /// is one attribute line under the method's or the class's attributes, with their indentation and the file's line ends. A list's
    /// command is marked ReadOnly = true, and its rows get the record a Dropdown is filled with, only while its query is as the designer
    /// writes a list's (DataCode.List); a button is taken out only while its line is as the designer writes it. Nothing else of a file
    /// changes; nothing is written here (the caller writes the text, NewErrors first).
    /// </summary>
    public static class ButtonCode
    {
        // What a list's query, as the designer writes it, calls: the reading steps of a query and nothing else - so it only reads
        // (FirstOrDefault: a related column, read from the table an Id column points to - DataCode.RelatedMember, 2026-12-06).
        private static readonly HashSet<string> Reads = ["Query", "Where", "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending", "Select", "ToList", "FirstOrDefault"];

        /// <summary>The text's [Command] methods with their row buttons (path, shown: the file's, for the buttons' lines).</summary>
        public static IReadOnlyList<CommandButtons> Commands(string text, string path, string shown)
        {
            var found = new List<CommandButtons>();
            foreach (var method in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (CommandOf(method) is not { } command)
                    continue;
                var tables = method.DescendantNodes().OfType<GenericNameSyntax>()
                    .Where(g => g.Identifier.ValueText == "Query" && g.TypeArgumentList.Arguments.Count == 1)
                    .Select(g => StepCode.LastName(g.TypeArgumentList.Arguments[0]))
                    .Distinct()
                    .ToList();
                // The rows' property holding a record: "Name = new Reference(...)".
                var record = method.DescendantNodes().OfType<AnonymousObjectMemberDeclaratorSyntax>()
                    .FirstOrDefault(m => m.NameEquals is not null && m.Expression is ObjectCreationExpressionSyntax made && StepCode.LastName(made.Type) == "Reference")
                    ?.NameEquals!.Name.Identifier.ValueText;
                found.Add(new CommandButtons(command.Name, NamespaceOf(method), OuterTable(method) ?? (tables.Count == 1 ? tables[0] : null), record,
                    Lines(method.AttributeLists, "RowAction", path, shown)));
            }
            return found;
        }

        // The table a list's query as the designer writes it reads its rows from: the Query<T>() its steps start from - its related
        // columns read other tables (DataCode.RelatedMember, 2026-12-06). Null: written otherwise.
        private static string? OuterTable(MethodDeclarationSyntax method)
        {
            if (DesignersQuery(method) is not { } query)
                return null;
            var at = ((MemberAccessExpressionSyntax)query.Rows.Ancestors().OfType<InvocationExpressionSyntax>().First().Expression).Expression;
            while (at is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax step })
            {
                if (step.Name is GenericNameSyntax { Identifier.ValueText: "Query", TypeArgumentList.Arguments: [var type] })
                    return StepCode.LastName(type);
                at = step.Expression;
            }
            return null;
        }

        /// <summary>The process class's ([Process("&lt;processId&gt;")]) namespace and start buttons; null: the text has no such class.</summary>
        public static (string Namespace, IReadOnlyList<ButtonLine> Buttons)? StartButtons(string text, Guid processId, string path, string shown) =>
            ProcessClass(CSharpSyntaxTree.ParseText(text).GetRoot(), processId) is { } process
                ? (NamespaceOf(process), Lines(process.AttributeLists, "StartButton", path, shown))
                : null;

        /// <summary>
        /// The text with a row button on the command (attribute: DataCode.RowAction) - and, while its query is as the designer writes a
        /// list's, ReadOnly = true when the command says nothing of it, and record (given the query's row: DataCode.RowRecord) added to its
        /// rows. Error (Text null): why not, with the line to add by hand.
        /// </summary>
        public static (string? Text, string? Error) AddRowButton(string text, string command, string attribute, Func<string, string>? record, string shown)
        {
            var tree = CSharpSyntaxTree.ParseText(text);
            var methods = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Where(m => CommandOf(m) is { } c && c.Name.Equals(command, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (methods.Count != 1)
                return (null, App.Application.Texts.Text.Of("processCode.commandNotOnce", new { name = command, file = shown }));
            var method = methods[0];
            if (Under(tree, text, method.AttributeLists, attribute) is not { } line)
                return (null, App.Application.Texts.Text.Of("processCode.cannotPutRowButton", new { name = command, place = $"{shown}:{LineOf(method)}", attribute }));
            var edits = new List<(int At, string Text)> { line };
            var query = DesignersQuery(method);
            var arguments = CommandOf(method)!.Value.Attribute.ArgumentList!.Arguments;
            if (query is not null && !arguments.Any(a => a.NameEquals?.Name.Identifier.ValueText == "ReadOnly"))
                edits.Add((arguments.Last().Span.End, ", ReadOnly = true"));
            if (record is not null)
            {
                if (query is not { } rows)
                    return (null, App.Application.Texts.Text.Of("processCode.rowsNoRecordByHand", new { name = command, place = $"{shown}:{LineOf(method)}", record = record("r") }));
                edits.Add((rows.Rows.Initializers.Last().Span.End, ", " + record(rows.Row)));
            }
            return (Apply(text, edits), null);
        }

        /// <summary>The text with a start button on the process class (attribute: DataCode.StartButton). Error (Text null): why not.</summary>
        public static (string? Text, string? Error) AddStartButton(string text, Guid processId, string attribute, string shown)
        {
            var tree = CSharpSyntaxTree.ParseText(text);
            if (ProcessClass(tree.GetRoot(), processId) is not { } process)
                return (null, App.Application.Texts.Text.Of("processCode.processClassNotFound", new { file = shown }));
            if (Under(tree, text, process.AttributeLists, attribute) is not { } line)
                return (null, App.Application.Texts.Text.Of("processCode.cannotPutStartButton", new { place = $"{shown}:{LineOf(process)}", attribute }));
            return (Apply(text, [line]), null);
        }

        /// <summary>
        /// The text without the button labelled so - the command's [RowAction] or, command null, the process class's [StartButton] - while
        /// its line holds only it, as the designer writes it. Error (Text null): why not, naming the line.
        /// </summary>
        public static (string? Text, string? Error) Remove(string text, string? command, Guid processId, string label, string shown)
        {
            var tree = CSharpSyntaxTree.ParseText(text);
            var root = tree.GetRoot();
            var kind = command is null ? "StartButton" : "RowAction";
            var lists = command is null
                ? ProcessClass(root, processId)?.AttributeLists
                : root.DescendantNodes().OfType<MethodDeclarationSyntax>()
                    .FirstOrDefault(m => CommandOf(m) is { } c && c.Name.Equals(command, StringComparison.OrdinalIgnoreCase))?.AttributeLists;
            var found = lists.GetValueOrDefault().SelectMany(l => l.Attributes.Select(a => (List: l, Attribute: a)))
                .FirstOrDefault(x => Is(x.Attribute, kind) && LabelOf(x.Attribute) == label);
            if (found.List is null)
                return (null, App.Application.Texts.Text.Of("processCode.buttonNotIn", new { label, file = shown }));
            var lines = tree.GetText().Lines;
            var first = lines.GetLineFromPosition(found.List.SpanStart);
            var last = lines.GetLineFromPosition(found.List.Span.End);
            if (found.List.Attributes.Count != 1 || Written(kind, found.Attribute) != found.List.ToString()
                || text[first.Start..found.List.SpanStart].Trim().Length > 0 || text[found.List.Span.End..last.End].Trim().Length > 0)
                return (null, App.Application.Texts.Text.Of("processCode.buttonChangedByHand", new { label, place = $"{shown}:{first.LineNumber + 1}" }));
            return (text[..first.Start] + text[last.EndIncludingLineBreak..], null);
        }

        /// <summary>
        /// The errors the file at path would bring into the process code with the text after (files: every C# file of the process code as
        /// it is now) - each error of the file as it would be that it does not have now, compared by message (its lines move) - as
        /// "file(line): message". Empty: none.
        /// </summary>
        public static IReadOnlyList<string> NewErrors(IReadOnlyList<string> files, string path, string after, Func<string, string> shown)
        {
            var parse = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
            var full = Path.GetFullPath(path);
            var trees = files.Select(f => CSharpSyntaxTree.ParseText(SourceText.From(File.ReadAllText(f), Encoding.UTF8), parse, Path.GetFullPath(f))).ToList();
            var compilation = CSharpCompilation.Create("Buttons", trees.Append(CSharpSyntaxTree.ParseText(LiveProcessCode.ImplicitUsings, parse)),
                LiveProcessCode.References(), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            var now = trees.FirstOrDefault(t => string.Equals(t.FilePath, full, StringComparison.OrdinalIgnoreCase));
            var changed = CSharpSyntaxTree.ParseText(SourceText.From(after, Encoding.UTF8), parse, full);
            var had = (now is null ? new List<(string Message, int Line)>() : Errors(compilation, now)).GroupBy(e => e.Message).ToDictionary(g => g.Key, g => g.Count());
            var added = new List<string>();
            foreach (var (message, line) in Errors(now is null ? compilation.AddSyntaxTrees(changed) : compilation.ReplaceSyntaxTree(now, changed), changed))
            {
                if (had.TryGetValue(message, out var count) && count > 0)
                    had[message] = count - 1;
                else
                    added.Add($"{shown(full)}({line}): {message}");
            }
            return added;
        }

        private static List<(string Message, int Line)> Errors(CSharpCompilation compilation, SyntaxTree tree) =>
            compilation.GetSemanticModel(tree).GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(d => (d.GetMessage(), d.Location.GetLineSpan().StartLinePosition.Line + 1))
                .ToList();

        // The attribute on a line of its own under the last of these attribute lists - its indentation the first's, the file's line ends;
        // null when the last does not end its line (the declaration goes on on it) or the first does not start one.
        private static (int At, string Text)? Under(SyntaxTree tree, string text, SyntaxList<AttributeListSyntax> lists, string attribute)
        {
            if (lists.Count == 0)
                return null;
            var lines = tree.GetText().Lines;
            var last = lines.GetLineFromPosition(lists.Last().Span.End);
            if (lists.Last().GetLastToken().GetNextToken().SpanStart <= last.End)
                return null;
            var indent = text[lines.GetLineFromPosition(lists.First().SpanStart).Start..lists.First().SpanStart];
            if (indent.Trim().Length > 0)
                return null;
            return (last.EndIncludingLineBreak, indent + attribute + (text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n"));
        }

        // The query as the designer writes a list's (DataCode.List): setting lines (var person = ...;), then
        // "return <query>.Select(r => new { ... }).ToList();", calling nothing but a query's reading steps. Its rows' object and the row's
        // name; null: written otherwise.
        internal static (AnonymousObjectCreationExpressionSyntax Rows, string Row)? DesignersQuery(MethodDeclarationSyntax method)
        {
            if (method.Body is not { } body || body.Statements.Count == 0
                || body.Statements.Take(body.Statements.Count - 1).Any(s => s is not LocalDeclarationStatementSyntax)
                || body.Statements.Last() is not ReturnStatementSyntax { Expression: InvocationExpressionSyntax toList }
                || toList.ArgumentList.Arguments.Count != 0
                || toList.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToList", Expression: InvocationExpressionSyntax select }
                || select.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Select" }
                || select.ArgumentList.Arguments.Count != 1
                || select.ArgumentList.Arguments[0].Expression is not SimpleLambdaExpressionSyntax { Body: AnonymousObjectCreationExpressionSyntax rows } lambda
                || rows.Initializers.Count == 0
                || body.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(i => !Reads.Contains(StepCode.LastName(i.Expression))))
                return null;
            return (rows, lambda.Parameter.Identifier.ValueText);
        }

        // The line the designer writes for this attribute's own parts - typeof, label, Fill (DataCode.RowAction / StartButton); null: it has
        // others (When...).
        private static string? Written(string kind, AttributeSyntax attribute)
        {
            if (attribute.ArgumentList?.Arguments is not { Count: 2 or 3 } given || given[0].NameEquals is not null
                || given[0].Expression is not TypeOfExpressionSyntax target || LabelOf(attribute) is not string label)
                return null;
            var fill = "";
            if (given.Count == 3)
            {
                if (given[2].NameEquals?.Name.Identifier.ValueText != "Fill" || given[2].Expression is not LiteralExpressionSyntax literal
                    || !literal.IsKind(SyntaxKind.StringLiteralExpression))
                    return null;
                fill = literal.Token.ValueText;
            }
            return kind == "RowAction" ? DataCode.RowAction(target.Type.ToString(), label, fill) : DataCode.StartButton(target.Type.ToString(), label, fill);
        }

        private static IReadOnlyList<ButtonLine> Lines(SyntaxList<AttributeListSyntax> lists, string kind, string path, string shown) =>
            lists.SelectMany(l => l.Attributes)
                .Where(a => Is(a, kind) && LabelOf(a) is not null && a.ArgumentList!.Arguments[0].Expression is TypeOfExpressionSyntax)
                .Select(a => new ButtonLine(LabelOf(a)!, ((TypeOfExpressionSyntax)a.ArgumentList!.Arguments[0].Expression).Type.ToString(), path, shown, LineOf(a)))
                .ToList();

        // A button's label: its second argument, a string.
        internal static string? LabelOf(AttributeSyntax attribute) =>
            attribute.ArgumentList?.Arguments is { Count: >= 2 } given && given[1].NameEquals is null && given[1].NameColon is null
            && given[1].Expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)
                ? literal.Token.ValueText
                : null;

        // A method's [Command("name")] and its name.
        internal static (AttributeSyntax Attribute, string Name)? CommandOf(MethodDeclarationSyntax method) =>
            method.AttributeLists.SelectMany(l => l.Attributes).FirstOrDefault(a => Is(a, "Command")) is { } attribute
            && attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)
                ? (attribute, literal.Token.ValueText)
                : null;

        // The class bound to the process: [Process("<processId>")].
        private static ClassDeclarationSyntax? ProcessClass(SyntaxNode root, Guid processId) =>
            root.DescendantNodes().OfType<ClassDeclarationSyntax>().FirstOrDefault(c => c.AttributeLists.SelectMany(l => l.Attributes).Any(a => Is(a, "Process")
                && a.ArgumentList?.Arguments.FirstOrDefault()?.Expression is LiteralExpressionSyntax literal
                && Guid.TryParse(literal.Token.ValueText, out var id) && id == processId));

        internal static bool Is(AttributeSyntax attribute, string name) => StepCode.LastName(attribute.Name) is var last && (last == name || last == name + "Attribute");

        private static string NamespaceOf(SyntaxNode node) =>
            string.Join(".", node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString()));

        internal static int LineOf(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

        // The edits made from the last to the first, so each place is where it was read.
        private static string Apply(string text, IEnumerable<(int At, string Text)> edits)
        {
            var result = new StringBuilder(text);
            foreach (var (at, inserted) in edits.OrderByDescending(e => e.At))
                result.Insert(at, inserted);
            return result.ToString();
        }
    }
}
