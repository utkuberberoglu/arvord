using App.Application.Features.Designer;
using App.Application.Features.PageDesigner;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text.RegularExpressions;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// A list's command (DataCode.List) read back, and its method body written again, by the C# parser - the page designer's
    /// "Edit list…" (2026-12-06). Read only while its query is as the designer writes a list's (ButtonCode.DesignersQuery, with at most
    /// the one setting line of a filter); whether the body is still DataCode.ListBody's text is the caller's to compare
    /// (DataCode.SameCode). Only the body changes: the attributes ([Command], a row button's [RowAction]), the summary and the
    /// signature stay as written. Nothing is written here.
    /// </summary>
    public static partial class ListCode
    {
        // The indentation DataCode.ListBody writes its "{" with: a method of a class in a namespace block.
        private const string BodyIndent = "        ";

        /// <summary>
        /// The command in the text. (null, null): the text has no such command; (null, Problem): its query was written another way,
        /// naming its line.
        /// </summary>
        public static (ListQuery? List, string? Problem) Read(string text, string command, string path, string shown)
        {
            var methods = Methods(text, command);
            if (methods.Count == 0)
                return (null, null);
            var method = methods[0];
            var byHand = App.Application.Texts.Text.Of("pageDesigner.listChangedByHand", new { list = command, place = $"{shown}:{ButtonCode.LineOf(method)}" });
            if (methods.Count != 1 || ButtonCode.DesignersQuery(method) is not { } query || method.Body is not { } body || body.Statements.Count > 2)
                return (null, byHand);

            // The setting line a filter writes (DataCode.Filter): var person = request.Context.Initiator.Id; (Actor), or
            // var chosen = request.Form.<Dropdown>?.Id;
            string? setting = null, filterBy = null;
            if (body.Statements.Count == 2)
            {
                if (body.Statements[0] is not LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: var value } variable] })
                    return (null, byHand);
                setting = variable.Identifier.ValueText;
                filterBy = value.ToString() switch
                {
                    "request.Context.Initiator.Id" => "Initiator",
                    "request.Context.Actor.Id" => "Actor",
                    var given => ChosenId().Match(given) is { Success: true } chosen ? chosen.Groups[1].Value : null
                };
                if (filterBy is null)
                    return (null, byHand);
            }

            // The query's steps, from Select back to Query<T>(): a Where on the setting, one leaving out the rows removed from use, an order.
            string? table = null, orderBy = null, filterColumn = null;
            bool descending = false, hidesRemoved = false;
            var select = query.Rows.Ancestors().OfType<InvocationExpressionSyntax>().First();
            var at = ((MemberAccessExpressionSyntax)select.Expression).Expression;
            while (table is null && at is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax step } call)
            {
                var name = step.Name.Identifier.ValueText;
                var (row, lambda) = Lambda(call);
                if (step.Name is GenericNameSyntax { TypeArgumentList.Arguments: [var type] } && name == "Query" && call.ArgumentList.Arguments.Count == 0)
                    table = StepCode.LastName(type);
                else if (name == "Where" && filterColumn is null && setting is not null
                    && lambda is BinaryExpressionSyntax equals && equals.IsKind(SyntaxKind.EqualsExpression)
                    && ColumnOf(equals.Left, row) is string column
                    && equals.Right is IdentifierNameSyntax compared && compared.Identifier.ValueText == setting)
                    filterColumn = column;
                else if (name == "Where" && !hidesRemoved && lambda is PrefixUnaryExpressionSyntax negated && negated.IsKind(SyntaxKind.LogicalNotExpression)
                    && ColumnOf(negated.Operand, row) == "IsDeleted")
                    hidesRemoved = true;
                else if (name is "OrderBy" or "OrderByDescending" && orderBy is null && lambda is not null && ColumnOf(lambda, row) is string by)
                    (orderBy, descending) = (by, name == "OrderByDescending");
                else
                    return (null, byHand);
                at = step.Expression;
            }
            if (table is null || (setting is null) != (filterColumn is null))
                return (null, byHand);

            // The rows: r.Column members first, then the related columns (DataCode.RelatedMember), then what else they hold as written
            // (a row button's record).
            var columns = new List<string>();
            var related = new List<(string Name, string Table, string Column, string Shows)>();
            var extras = new List<string>();
            foreach (var member in query.Rows.Initializers)
            {
                if (member.NameEquals is null && related.Count == 0 && extras.Count == 0 && ColumnOf(member.Expression, query.Row) is string column)
                    columns.Add(column);
                else if (extras.Count == 0 && RelatedOf(member, query.Row) is { } one)
                    related.Add(one);
                else
                    extras.Add(member.ToString());
            }

            // What the row buttons fill from the row: each Fill's "Field=From" pairs.
            var filled = method.AttributeLists.SelectMany(l => l.Attributes)
                .Where(a => ButtonCode.Is(a, "RowAction") && ButtonCode.LabelOf(a) is not null)
                .SelectMany(a => FillOf(a).Split(';', StringSplitOptions.RemoveEmptyEntries)
                    .Where(pair => pair.Contains('='))
                    .Select(pair => (Button: ButtonCode.LabelOf(a)!, From: pair[(pair.IndexOf('=') + 1)..].Trim())))
                .ToList();
            return (new ListQuery(ButtonCode.CommandOf(method)!.Value.Name, path, shown, ButtonCode.LineOf(method), table, columns, orderBy, descending,
                filterColumn, filterBy, hidesRemoved, related, extras, filled, body.ToString()), null);
        }

        // A related column as DataCode.RelatedMember writes it - Name = <Query<T>()>.Where(x => x.Id == r.Column).Select(x => x.Shows)
        // .FirstOrDefault() -: its name, T's last name, the row's Id column, the column read; null: another member.
        private static (string Name, string Table, string Column, string Shows)? RelatedOf(AnonymousObjectMemberDeclaratorSyntax member, string row)
        {
            if (member.NameEquals is not { } name
                || member.Expression is not InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0, Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "FirstOrDefault", Expression: InvocationExpressionSyntax select } }
                || select.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Select", Expression: InvocationExpressionSyntax where }
                || where.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Where", Expression: InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0, Expression: MemberAccessExpressionSyntax { Name: GenericNameSyntax { Identifier.ValueText: "Query", TypeArgumentList.Arguments: [var type] } } } })
                return null;
            var (shownRow, shownBody) = Lambda(select);
            var (whereRow, whereBody) = Lambda(where);
            if (shownBody is null || ColumnOf(shownBody, shownRow) is not string shows
                || whereBody is not BinaryExpressionSyntax equals || !equals.IsKind(SyntaxKind.EqualsExpression)
                || ColumnOf(equals.Left, whereRow) != "Id" || ColumnOf(equals.Right, row) is not string column)
                return null;
            return (name.Name.Identifier.ValueText, StepCode.LastName(type), column, shows);
        }

        /// <summary>
        /// The text with body (DataCode.ListBody) over the list's method body - indented as the method's, with the text's line ends -
        /// while the body is still list.Block but for white space. Error (Text null): why not.
        /// </summary>
        public static (string? Text, string? Error) Replace(string text, ListQuery list, string body)
        {
            if (Methods(text, list.Command) is not [{ Body: { } now }] || !DataCode.SameCode(now.ToString(), list.Block))
                return (null, App.Application.Texts.Text.Of("processCode.listChangedMeanwhile", new { list = list.Command, file = list.Shown }));
            var start = now.SpanStart;
            var lineStart = text.LastIndexOf('\n', Math.Max(0, start - 1)) + 1;
            var indent = string.Concat(text[lineStart..start].TakeWhile(c => c is ' ' or '\t'));
            var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            // ListBody's lines without its own indentation; the "{" goes where the old one was, the others under it.
            string Own(string line) => line.StartsWith(BodyIndent, StringComparison.Ordinal) ? line[BodyIndent.Length..] : line.TrimStart();
            var lines = body.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select((line, i) => i == 0 ? Own(line) : indent + Own(line));
            return (text[..start] + string.Join(newline, lines) + text[now.Span.End..], null);
        }

        // The [Command] methods named so (as the page calls it, any case).
        private static List<MethodDeclarationSyntax> Methods(string text, string command) =>
            CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Where(m => ButtonCode.CommandOf(m) is { } c && c.Name.Equals(command, StringComparison.OrdinalIgnoreCase))
                .ToList();

        // A query step's one lambda: its parameter and its expression (Body null: the step has no such lambda).
        private static (string Row, ExpressionSyntax? Body) Lambda(InvocationExpressionSyntax call) =>
            call.ArgumentList.Arguments is [{ Expression: SimpleLambdaExpressionSyntax { ExpressionBody: { } expression } lambda }]
                ? (lambda.Parameter.Identifier.ValueText, expression)
                : ("", null);

        // "r.Column" on the row: the column's name.
        private static string? ColumnOf(ExpressionSyntax expression, string row) =>
            expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: var name }, Name: IdentifierNameSyntax column }
            && name == row
                ? column.Identifier.ValueText
                : null;

        // A button's Fill, as written ("" when it has none).
        private static string FillOf(AttributeSyntax attribute) =>
            attribute.ArgumentList!.Arguments.FirstOrDefault(a => a.NameEquals?.Name.Identifier.ValueText == "Fill")?.Expression is LiteralExpressionSyntax literal
            && literal.IsKind(SyntaxKind.StringLiteralExpression)
                ? literal.Token.ValueText
                : "";

        [GeneratedRegex(@"^request\.Form\.(\w+)\?\.Id$")]
        private static partial Regex ChosenId();
    }
}
