using App.Application.Features.Engine;
using App.Domain.Entities;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// A process's form class is one file, &lt;Process&gt;FormData.cs (user decision 2026-12-01; until then the fields were a
    /// second part of the class, &lt;Process&gt;FormData.g.cs). The page designer owns one block inside the class, from the line
    /// "// bpm:form-fields begin" to the line "// bpm:form-fields end": a [Field] property per field, a table's list of rows
    /// and its row class nested in the form class as before. It rewrites only that block; everything outside it - the
    /// developer's members, usings, comments, line ends - stays as it was (the idea of page.css's designer block). The class
    /// and the two lines are found by the C# parser, not by searching text, so a comment, a string or another class never
    /// misleads it; a file it cannot read safely is refused, never written.
    /// </summary>
    public static class FormCode
    {
        /// <summary>The block's first line (the words after it are free).</summary>
        public const string Begin = "// bpm:form-fields begin";

        /// <summary>The block's last line.</summary>
        public const string End = "// bpm:form-fields end";

        private const string Marker = "bpm:form-fields";
        private const string BeginLine = Begin + " - rewritten by the page designer when the fields change; your own members go outside this block";

        /// <summary>
        /// What the block holds for these fields (the live ones), one level in from the class - a row class's own members one
        /// more - lines apart by "\n": each top-level field in its order as a [Field] property; a record-picking field also its
        /// key; a table a list of its row class and that class, whose properties are its columns. rowIds: the grids (their
        /// codes) whose rows carry an Id (SDK 1.18) - their row class starts with the [RowId] property (RowIdMember); the
        /// designer adds a grid to it when the grid is written to a table, and keeps it (RowIdGrids reads it back).
        /// </summary>
        public static string Members(IEnumerable<TemplateWorkflowField> fields, IReadOnlySet<string>? rowIds = null)
        {
            // A field's code is its property name as stored (made a valid, unique identifier when the field was added), so
            // request.Form.X, <bpm-field name="X"> and the database say the same. Only live fields: a deleted one leaves the
            // class (user decision 2026-10-01; code that still uses it shows a build error at that line). Its stored values
            // stay in FormData by GUID.
            var active = fields.Where(f => !f.Isdeleted).ToList();
            var lines = new List<string>();
            foreach (var field in active.Where(f => f.Parentfieldid is null).OrderBy(f => f.Sortorder))
            {
                if (lines.Count > 0)
                    lines.Add("");
                var name = field.Code;
                if (field.Datatype == FieldDataTypes.Table)
                {
                    // A table: a row class whose properties are the columns, and a list of rows.
                    var row = $"{name}Row";
                    lines.Add($"/// <summary>\"{field.Label}\" (Table): one {row} per row.</summary>");
                    lines.Add($"[Field(\"{field.Id}\")]");
                    lines.Add($"public List<{row}>? {name} {{ get; set; }}");
                    lines.Add("");
                    lines.Add($"/// <summary>A row of \"{field.Label}\".</summary>");
                    lines.Add($"public sealed class {row}");
                    lines.Add("{");
                    var first = true;
                    if (rowIds?.Contains(name) == true)
                    {
                        lines.AddRange(RowIdMember.Select(line => "    " + line));
                        first = false;
                    }
                    var columns = active.Where(c => c.Parentfieldid == field.Id).OrderBy(c => c.Sortorder).ToList();
                    foreach (var column in columns)
                    {
                        if (!first)
                            lines.Add("");
                        first = false;
                        lines.AddRange(Property(column).Concat(IdOf(column, columns)).Select(line => "    " + line));
                    }
                    lines.Add("}");
                    continue;
                }
                lines.AddRange(Property(field));
                lines.AddRange(IdOf(field, active.Where(f => f.Parentfieldid is null)));
            }
            return string.Join("\n", lines);
        }

        /// <summary>
        /// The first member of the row class of a grid whose rows carry an Id (SDK 1.18; Members' rowIds), line by line: the
        /// [RowId] property the product keeps from step to step, and the Id of a table row written from the row.
        /// </summary>
        public static readonly IReadOnlyList<string> RowIdMember =
        [
            "/// <summary>The row's Id: kept from step to step; the table row written from this row has the same Id.</summary>",
            "[RowId]",
            $"public Guid {App.Application.Features.PageDesigner.DataCode.RowIdProperty} {{ get; set; }}"
        ];

        /// <summary>
        /// The grids (their properties' names) whose row class in the form class has a [RowId] property, as the file is now - the
        /// designer keeps them when it writes the block again (Members' rowIds). Empty: none, or a file that does not parse.
        /// </summary>
        public static IReadOnlySet<string> RowIdGrids(string text, string formName)
        {
            var root = CSharpSyntaxTree.ParseText(text).GetRoot();
            var found = new HashSet<string>();
            if (root.DescendantNodes().OfType<ClassDeclarationSyntax>().FirstOrDefault(c => c.Identifier.ValueText == formName) is not { } form)
                return found;
            var keyed = form.Members.OfType<ClassDeclarationSyntax>()
                .Where(row => row.Members.OfType<PropertyDeclarationSyntax>().Any(p => p.AttributeLists.SelectMany(l => l.Attributes)
                    .Any(a => StepCode.LastName(a.Name) is "RowId" or "RowIdAttribute")))
                .Select(row => row.Identifier.ValueText)
                .ToHashSet();
            foreach (var property in form.Members.OfType<PropertyDeclarationSyntax>())
                if ((property.Type is NullableTypeSyntax nullable ? nullable.ElementType : property.Type) is GenericNameSyntax { Identifier.ValueText: "List" } list
                    && list.TypeArgumentList.Arguments is [var row] && keyed.Contains(StepCode.LastName(row)))
                    found.Add(property.Identifier.ValueText);
            return found;
        }

        // A record-picking field - a Dropdown, a person piece, a grid's Dropdown column (2026-12-04) - also shows the chosen record's
        // Id on its own; it reads the value above (nothing stored twice). Left out when a field beside it (siblings: the top-level
        // fields, or the grid's columns) already has that name.
        private static string[] IdOf(TemplateWorkflowField field, IEnumerable<TemplateWorkflowField> siblings) =>
            field.Datatype != FieldDataTypes.Reference || siblings.Any(f => f.Code == field.Code + "Id")
                ? []
                : [$"/// <summary>\"{field.Label}\": the chosen record's Id.</summary>", $"public Guid? {field.Code}Id => {field.Code}?.Id;"];

        // Every property is nullable (a field added later has no value in older processes); its C# type is FieldDataTypes'.
        private static string[] Property(TemplateWorkflowField field) =>
        [
            $"/// <summary>\"{field.Label}\" ({field.Datatype}).</summary>",
            $"[Field(\"{field.Id}\")]",
            $"public {FieldDataTypes.ClrType(field.Datatype)}? {field.Code} {{ get; set; }}"
        ];

        /// <summary>A new form file: the class with an empty block (<see cref="Write"/> fills it).</summary>
        public static string NewFile(string space, string formName, string processName) => $$"""
            using App.Sdk;

            namespace {{space}}
            {
                /// <summary>The fields of the "{{processName.ReplaceLineEndings(" ")}}" process: request.Form in its code.</summary>
                public sealed class {{formName}}
                {
                    {{BeginLine}}
                    {{End}}
                }
            }

            """;

        /// <summary>
        /// The file's text with the class's block holding members (<see cref="Members"/>). A class without the two lines gets
        /// them at the top of its body; one with them gets what is between them replaced, at the begin line's indentation.
        /// Nothing else changes, but for "using App.Sdk;" added once when the file has none and the block holds members (its
        /// attributes and types are App.Sdk's). The file's line ends are kept. Error (and no text): the file does not parse,
        /// the class is not in it once, or its lines are not one begin and one end among the class's members.
        /// </summary>
        public static (string? Text, string? Error) Write(string text, string formName, string members)
        {
            var root = (CompilationUnitSyntax)CSharpSyntaxTree.ParseText(text).GetRoot();
            if (root.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } broken)
                return (null, App.Application.Texts.Text.Of("processCode.formDoesNotParse", new { line = broken.Location.GetLineSpan().StartLinePosition.Line + 1, message = broken.GetMessage() }));
            var found = root.DescendantNodes().OfType<ClassDeclarationSyntax>().Where(c => c.Identifier.Text == formName).ToList();
            if (found.Count != 1)
                return (null, found.Count == 0 ? App.Application.Texts.Text.Of("processCode.classNotInFile", new { name = formName }) : App.Application.Texts.Text.Of("processCode.classesNamed", new { count = found.Count, name = formName }));
            var type = found[0];
            var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

            var markers = root.DescendantTrivia()
                .Where(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia))
                .Select(t => (Trivia: t, Word: WordOf(t)))
                .Where(m => m.Word is not null)
                .ToList();
            int from, to;
            string block;
            if (markers.Count == 0)
            {
                // The first time: at the top of the class's body, at its members' indentation.
                var open = type.OpenBraceToken;
                var classIndent = IndentAt(text, open.SpanStart);
                var indent = type.Members.FirstOrDefault() is { } first && OnItsOwnLine(text, first.SpanStart)
                    ? text[LineStart(text, first.SpanStart)..first.SpanStart]
                    : classIndent + (classIndent.Contains('\t') ? "\t" : "    ");
                block = Block(indent, members, newLine);
                if (open.TrailingTrivia.Any(t => t.IsKind(SyntaxKind.EndOfLineTrivia)))
                    from = to = open.FullSpan.End; // the line after the brace
                else
                {
                    // Something follows the brace on its line (a class on one line): the block goes on lines of its own after
                    // the brace, and the rest of that line comes after it.
                    from = to = open.Span.End;
                    block = newLine + block + classIndent;
                }
            }
            else if (markers is [var begin, var end] && begin.Word == "begin" && end.Word == "end"
                && IsMemberLine(text, type, begin.Trivia) && IsMemberLine(text, type, end.Trivia))
            {
                from = LineStart(text, begin.Trivia.SpanStart);
                var lineEnd = text.IndexOf('\n', end.Trivia.Span.End);
                to = lineEnd < 0 ? text.Length : lineEnd + 1;
                block = Block(text[from..begin.Trivia.SpanStart], members, newLine);
            }
            else
                return (null, App.Application.Texts.Text.Of("processCode.formMarkers", new { name = formName, begin = Begin, end = End }));

            var written = text[..from] + block + text[to..];
            if (members.Length == 0 || UsesSdk(root, type))
                return (written, null);
            // Above the class, so the block's place is not moved by it.
            var (at, line) = SdkUsing(root, text, newLine);
            return (written.Insert(at, line), null);
        }

        // The block's lines: the begin line, the members (an empty line stays empty), the end line - each ending the file's way.
        private static string Block(string indent, string members, string newLine)
        {
            var block = new StringBuilder().Append(indent).Append(BeginLine).Append(newLine);
            if (members.Length > 0)
                foreach (var line in members.Split('\n'))
                    block.Append(line.Length == 0 ? "" : indent + line).Append(newLine);
            return block.Append(indent).Append(End).Append(newLine).ToString();
        }

        // "begin" or "end" for a block line ("// bpm:form-fields begin - ..."), null for any other comment.
        private static string? WordOf(SyntaxTrivia comment)
        {
            var words = comment.ToString()[2..].TrimStart();
            if (!words.StartsWith(Marker, StringComparison.Ordinal))
                return null;
            var word = new string(words[Marker.Length..].TrimStart().TakeWhile(char.IsLetter).ToArray());
            return word is "begin" or "end" ? word : null;
        }

        // A block line stands among the class's own members: on a line of its own, before one of them or before the class's
        // closing brace - never inside a member, a row class or another class.
        private static bool IsMemberLine(string text, ClassDeclarationSyntax type, SyntaxTrivia line) =>
            line.Token.LeadingTrivia.Contains(line)
            && (line.Token == type.CloseBraceToken || type.Members.Any(m => m.GetFirstToken() == line.Token))
            && OnItsOwnLine(text, line.SpanStart);

        private static bool UsesSdk(CompilationUnitSyntax root, ClassDeclarationSyntax type) =>
            root.Usings.Concat(type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().SelectMany(n => n.Usings))
                .Any(u => u.Alias is null && u.StaticKeyword.IsKind(SyntaxKind.None)
                    && u.NamespaceOrType.ToString().Replace("global::", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal) == "App.Sdk");

        // Where "using App.Sdk;" goes: under the file's last using, else above its first declaration (after the comments that
        // head it).
        private static (int At, string Line) SdkUsing(CompilationUnitSyntax root, string text, string newLine)
        {
            const string sdk = "using App.Sdk;";
            if (root.Usings.LastOrDefault() is { } last)
            {
                var at = last.FullSpan.End;
                return (at, (text[..at].EndsWith('\n') ? "" : newLine) + sdk + newLine);
            }
            var first = root.AttributeLists.Cast<SyntaxNode>().Concat(root.Members).Concat(root.Externs).OrderBy(n => n.SpanStart).First();
            return first is ExternAliasDirectiveSyntax
                ? (root.Externs.Last().FullSpan.End, sdk + newLine)
                : (LineStart(text, first.SpanStart), sdk + newLine + newLine);
        }

        private static int LineStart(string text, int position) =>
            position == 0 ? 0 : text.LastIndexOf('\n', position - 1) + 1;

        private static bool OnItsOwnLine(string text, int position) =>
            string.IsNullOrWhiteSpace(text[LineStart(text, position)..position]);

        // The white space a line starts with.
        private static string IndentAt(string text, int position)
        {
            var start = LineStart(text, position);
            return new string(text[start..position].TakeWhile(c => c is ' ' or '\t').ToArray());
        }
    }
}
