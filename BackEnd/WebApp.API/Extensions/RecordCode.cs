using App.Application.Features.PageDesigner;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// A table's record file (Saves/&lt;Table&gt;Record.cs, DataCode.Record) as the page designer changes it once it is written:
    /// Save's new-row check of a required column that is written now (owner's rule 2026-12-01: a required column bound later gets
    /// its check - a column added to the table after the record file was written has none). The class, its Save, the name Save
    /// gives the row and its "rows.Add(row);" are found by the C# parser, so a comment or a string never misleads it (as StepCode).
    /// The check goes on a line of its own above that add, at its indentation, in the file's shape: the present one (StepResult?
    /// Save, NotSaved) or the first (string? Save answering the sentence, DataCode.SavesASentence). Nothing else in the text
    /// changes, its line ends included; what it cannot do safely is refused with the line to add by hand.
    /// </summary>
    public static class RecordCode
    {
        /// <summary>
        /// The text with the column's check above Save's "rows.Add(row);" (check: given the name Save gives the row and whether
        /// Save answers the sentence, the line - DataCode.RequiredCheck). Text and Error null: nothing to add - Save names the
        /// column already (its check, or the developer's own). Error: what it cannot do safely, with the line to add by hand.
        /// </summary>
        public static (string? Text, string? Error) AddCheck(string text, string table, string column, Func<string, bool, string> check)
        {
            var savesASentence = DataCode.SavesASentence(text.Split('\n'));
            return AddCheck(text, DataCode.RecordFile(table), 2, DataCode.RowVariable(table), column, (row, _) => check(row, savesASentence));
        }

        /// <summary>
        /// The same for a rows file (Saves/&lt;Table&gt;Rows.cs, DataCode.Rows; SDK 1.18): the check - given the names Save gives the
        /// row and the grid row's number (DataCode.RequiredCheck's number) - above "rows.Add(row);" of its Save(context, row, number).
        /// </summary>
        public static (string? Text, string? Error) AddRowsCheck(string text, string table, string column, Func<string, string, string> check) =>
            AddCheck(text, DataCode.RowsFile(table), 3, DataCode.RowVariable(table), column, check);

        // The check above Save's add in the class named owner, whose Save takes parameters values (the row second, a rows file's
        // number third); check: given the row's name and the number's ("" for a record).
        private static (string? Text, string? Error) AddCheck(string text, string owner, int parameters, string plainRow, string column, Func<string, string, string> check)
        {
            var record = owner;
            var plainNumber = parameters == 3 ? DataCode.NumberName : "";
            string ByHand(string why, string row, string number) =>
                App.Application.Texts.Text.Of("processCode.addCheckByHand", new { why, record, line = check(row, number) });
            var root = CSharpSyntaxTree.ParseText(text).GetRoot();
            if (root.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } broken)
                return (null, ByHand(App.Application.Texts.Text.Of("processCode.doesNotParseAt", new { line = broken.Location.GetLineSpan().StartLinePosition.Line + 1, message = broken.GetMessage() }),
                    plainRow, plainNumber));
            var shape = parameters == 3 ? "Save(context, row, number)" : "Save(context, row)";
            var saves = root.DescendantNodes().OfType<ClassDeclarationSyntax>()
                .Where(c => c.Identifier.ValueText == record)
                .SelectMany(c => c.Members.OfType<MethodDeclarationSyntax>())
                .Where(m => m.Identifier.ValueText == "Save" && m.ParameterList.Parameters.Count == parameters)
                .ToList();
            if (saves.Count != 1)
                return (null, ByHand(saves.Count == 0 ? App.Application.Texts.Text.Of("processCode.hasNoMethod", new { record, method = shape }) : App.Application.Texts.Text.Of("processCode.hasTwoMethods", new { record, method = shape }), plainRow, plainNumber));
            var save = saves[0];
            var row = save.ParameterList.Parameters[1].Identifier.ValueText;
            var numberName = parameters == 3 ? save.ParameterList.Parameters[2].Identifier.ValueText : "";
            // Save names the column already: its check is there, or the developer's own way of it.
            if (save.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
                .Any(a => a.Name.Identifier.ValueText == column && a.Expression is IdentifierNameSyntax target && target.Identifier.ValueText == row))
                return (null, null);
            if (save.Body is not { } body)
                return (null, ByHand(App.Application.Texts.Text.Of("processCode.saveOneExpression"), row, numberName));
            // The new row's add: "rows.Add(row);", one statement of Save's own, on a line of its own.
            var adds = body.Statements.OfType<ExpressionStatementSyntax>()
                .Where(s => s.Expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add" } } call
                    && call.ArgumentList.Arguments.Count == 1
                    && call.ArgumentList.Arguments[0].Expression is IdentifierNameSyntax added && added.Identifier.ValueText == row)
                .ToList();
            if (adds.Count != 1 || !StepCode.OnItsOwnLine(text, adds[0].SpanStart))
                return (null, ByHand(App.Application.Texts.Text.Of("processCode.saveAddNotOwnLine", new { row }), row, numberName));
            var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var start = StepCode.LineStart(text, adds[0].SpanStart);
            return (text.Insert(start, text[start..adds[0].SpanStart] + check(row, numberName) + newLine), null);
        }

        /// <summary>
        /// The text of a record file of the first shape (2026-12-01, before the code was made plain: "string? Save" answering the
        /// sentence, each check "return "X must be filled.";") brought to the present shape in place - no file deleted, nothing
        /// that does not compile on the way (owner's request 2026-12-02): Save answers "StepResult?", each sentence it returns
        /// goes through NotSaved, the member added after Save (DataCode.NotSavedMember), and the first shape's summary above Save
        /// becomes the present one (DataCode.SaveSummary). Everything else - the developer's own lines too - stays as it is, its
        /// line ends included. Text and Error null: Save does not answer a sentence (not the first shape). Error: what it cannot
        /// change safely - a return of Save that is neither null nor a sentence, a NotSaved the class has already...
        /// </summary>
        public static (string? Text, string? Error) Upgrade(string text, string table)
        {
            var record = DataCode.RecordFile(table);
            var tree = CSharpSyntaxTree.ParseText(text);
            var root = tree.GetRoot();
            if (root.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } broken)
                return (null, App.Application.Texts.Text.Of("processCode.doesNotParseAt", new { line = broken.Location.GetLineSpan().StartLinePosition.Line + 1, message = broken.GetMessage() }));
            var classes = root.DescendantNodes().OfType<ClassDeclarationSyntax>().Where(c => c.Identifier.ValueText == record).ToList();
            var saves = classes.SelectMany(c => c.Members.OfType<MethodDeclarationSyntax>())
                .Where(m => m.Identifier.ValueText == "Save" && m.ParameterList.Parameters.Count == 2)
                .ToList();
            if (saves.Count != 1)
                return (null, saves.Count == 0 ? App.Application.Texts.Text.Of("processCode.hasNoMethod", new { record, method = "Save(context, row)" }) : App.Application.Texts.Text.Of("processCode.hasTwoMethods", new { record, method = "Save(context, row)" }));
            var save = saves[0];
            if (!AnswersASentence(save.ReturnType))
                return (null, null);
            if (save.Body is not { } body)
                return (null, App.Application.Texts.Text.Of("processCode.saveOneExpression"));
            if (classes.Any(c => c.DescendantTokens().Any(t => t.IsKind(SyntaxKind.IdentifierToken) && t.ValueText == DataCode.NotSavedMethod)))
                return (null, App.Application.Texts.Text.Of("processCode.hasOwnA", new { record, member = DataCode.NotSavedMethod }));

            var source = tree.GetText();
            var lines = source.Lines;
            var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var line = lines.GetLineFromPosition(save.SpanStart);
            var indent = line.ToString()[..(line.ToString().Length - line.ToString().TrimStart().Length)];
            var edits = new List<(int Start, int End, string With)>
            {
                (save.ReturnType.SpanStart, save.ReturnType.Span.End, "StepResult?")
            };
            // Each sentence Save answers goes through NotSaved; null (saved) stays.
            foreach (var answer in body.DescendantNodes(n => n is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)).OfType<ReturnStatementSyntax>())
            {
                if (answer.Expression is LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression or (int)SyntaxKind.DefaultLiteralExpression })
                    continue;
                if (answer.Expression is not { } sentence || !IsSentence(sentence))
                    return (null, App.Application.Texts.Text.Of("processCode.saveReturnsOther", new { expression = answer.Expression, line = lines.GetLineFromPosition(answer.SpanStart).LineNumber + 1 }));
                edits.Add((sentence.SpanStart, sentence.Span.End, $"{DataCode.NotSavedMethod}({sentence})"));
            }
            // The summary the designer wrote above Save then says it answers the sentence: the present one in its place.
            if (save.GetLeadingTrivia().FirstOrDefault(t => t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)) is { } summary
                && summary.ToFullString().Contains(DataCode.FirstSaveSummaryWords, StringComparison.Ordinal))
            {
                var first = lines.GetLineFromPosition(summary.SpanStart);
                var last = lines.GetLineFromPosition(Math.Max(summary.SpanStart, summary.Span.End - 1));
                edits.Add((first.Start, last.EndIncludingLineBreak, string.Concat(DataCode.SaveSummary.Select(l => indent + l + newLine))));
            }
            // NotSaved after Save, an empty line between them.
            var end = lines.GetLineFromPosition(body.CloseBraceToken.SpanStart);
            edits.Add((end.EndIncludingLineBreak, end.EndIncludingLineBreak, newLine + string.Concat(DataCode.NotSavedMember.Select(l => indent + l + newLine))));

            var written = text;
            foreach (var (start, stop, with) in edits.OrderByDescending(e => e.Start))
                written = written[..start] + with + written[stop..];
            return (written, null);
        }

        /// <summary>
        /// The text of a record file written before 2026-12-02 (its Open reads the row each time it is called) brought to share the
        /// row within a press of a button (DataCode.Record, owner's decision 2026-12-02) in place - no file deleted, nothing that
        /// does not compile on the way: Open's expression is wrapped in DataCode.OpenedCall(...) and ")", the member that keeps the
        /// row goes after Open (DataCode.OpenedMember, after an empty line), the using it needs is added (DataCode.RecordUsing), and
        /// a summary above Open the designer wrote (DataCode.FirstOpenSummaryWords) becomes DataCode.OpenSummary. Everything else -
        /// Save of either shape, the developer's lines - stays as it is, its line ends included. Text and Error null: it shares the
        /// row already. Error: what it cannot change safely - no Open(context), Open written as a block, an Opened of its own...
        /// </summary>
        public static (string? Text, string? Error) Share(string text, string table)
        {
            if (DataCode.SharesTheRow(text.Split('\n')))
                return (null, null);
            var record = DataCode.RecordFile(table);
            var tree = CSharpSyntaxTree.ParseText(text);
            var root = (CompilationUnitSyntax)tree.GetRoot();
            if (root.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } broken)
                return (null, App.Application.Texts.Text.Of("processCode.doesNotParseAt", new { line = broken.Location.GetLineSpan().StartLinePosition.Line + 1, message = broken.GetMessage() }));
            var classes = root.DescendantNodes().OfType<ClassDeclarationSyntax>().Where(c => c.Identifier.ValueText == record).ToList();
            var opens = classes.SelectMany(c => c.Members.OfType<MethodDeclarationSyntax>())
                .Where(m => m.Identifier.ValueText == "Open" && m.ParameterList.Parameters.Count == 1)
                .ToList();
            if (opens.Count != 1)
                return (null, opens.Count == 0 ? App.Application.Texts.Text.Of("processCode.hasNoMethod", new { record, method = "Open(context)" }) : App.Application.Texts.Text.Of("processCode.hasTwoMethods", new { record, method = "Open(context)" }));
            var open = opens[0];
            if (open.ExpressionBody is not { } arrow)
                return (null, App.Application.Texts.Text.Of("processCode.openNotExpression"));
            if (classes.Any(c => c.DescendantTokens().Any(t => t.IsKind(SyntaxKind.IdentifierToken) && t.ValueText == DataCode.OpenedField)))
                return (null, App.Application.Texts.Text.Of("processCode.hasOwnAn", new { record, member = DataCode.OpenedField }));

            var lines = tree.GetText().Lines;
            var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            static string IndentOf(string line) => line[..(line.Length - line.TrimStart().Length)];
            var indent = IndentOf(lines.GetLineFromPosition(open.SpanStart).ToString());
            var expression = arrow.Expression;
            var context = open.ParameterList.Parameters[0].Identifier.ValueText;
            var end = lines.GetLineFromPosition(open.Span.End);
            var edits = new List<(int Start, int End, string With)>
            {
                // Open: the row this press opened, else - one level in - what it read before.
                (expression.SpanStart, expression.SpanStart,
                    DataCode.OpenedCall(context) + newLine + IndentOf(lines.GetLineFromPosition(expression.SpanStart).ToString()) + "    "),
                (expression.Span.End, expression.Span.End, ")"),
                // The member that keeps it, after Open and an empty line.
                (end.EndIncludingLineBreak, end.EndIncludingLineBreak,
                    newLine + string.Concat(DataCode.OpenedMember(open.ReturnType.ToString()).Select(l => indent + l + newLine)))
            };
            // The summary the designer wrote above Open: the present one in its place.
            if (open.GetLeadingTrivia().FirstOrDefault(t => t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)) is { } summary
                && summary.ToFullString().Contains(DataCode.FirstOpenSummaryWords, StringComparison.Ordinal))
            {
                var first = lines.GetLineFromPosition(summary.SpanStart);
                var last = lines.GetLineFromPosition(Math.Max(summary.SpanStart, summary.Span.End - 1));
                edits.Add((first.Start, last.EndIncludingLineBreak, string.Concat(DataCode.OpenSummary.Select(l => indent + l + newLine))));
            }
            // The using the member needs, after the file's last one (or first in the file).
            var name = DataCode.RecordUsing["using ".Length..^1];
            if (!root.DescendantNodes().OfType<UsingDirectiveSyntax>().Any(u => u.Name?.ToString() == name))
            {
                var at = root.Usings.Count > 0 ? lines.GetLineFromPosition(root.Usings.Last().Span.End).EndIncludingLineBreak : 0;
                edits.Add((at, at, DataCode.RecordUsing + newLine));
            }

            var written = text;
            foreach (var (start, stop, with) in edits.OrderByDescending(e => e.Start))
                written = written[..start] + with + written[stop..];
            return (written, null);
        }

        /// <summary>
        /// The lines (1-based) of a text that use the table's record's Save other than as its present shape answers - "is StepResult
        /// x", or as a statement of its own: what would not compile once Save answers a StepResult (the first shape's "is string",
        /// a sentence kept in a variable...). Null: the text does not parse.
        /// </summary>
        public static IReadOnlyList<int>? SentenceUses(string text, string table)
        {
            var record = DataCode.RecordFile(table);
            var tree = CSharpSyntaxTree.ParseText(text);
            var root = tree.GetRoot();
            if (root.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
                return null;
            var lines = tree.GetText().Lines;
            return root.DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Where(call => call.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Save" } access
                    && StepCode.LastName(access.Expression) == record)
                .Where(call => !(call.Parent is ExpressionStatementSyntax
                    || call.Parent is IsPatternExpressionSyntax { Pattern: DeclarationPatternSyntax declared } && StepCode.LastName(declared.Type) == "StepResult"))
                .Select(call => lines.GetLineFromPosition(call.SpanStart).LineNumber + 1)
                .Distinct()
                .ToList();
        }

        // "string" or "string?": the type a first-shape Save answers.
        private static bool AnswersASentence(TypeSyntax type) =>
            (type is NullableTypeSyntax nullable ? nullable.ElementType : type) is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.StringKeyword };

        // A sentence Save answers as the designer wrote it, or as a developer words one: a text, an interpolated text, or one put
        // together with "+" from one.
        private static bool IsSentence(ExpressionSyntax expression) => expression switch
        {
            LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.StringLiteralExpression),
            InterpolatedStringExpressionSyntax => true,
            ParenthesizedExpressionSyntax parenthesized => IsSentence(parenthesized.Expression),
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression } sum => IsSentence(sum.Left) || IsSentence(sum.Right),
            _ => false
        };
    }
}
