using App.Application.Features.Designer;
using App.Application.Features.PageDesigner;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using System.Text.RegularExpressions;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// What the Flow designer writes into a process's code, as text (ProcessCodeFileWriter puts it in files). Each thing keeps its
    /// own file and what is clicked opens its code (owner's decision 2026-12-02): a path's condition only decides whether the path
    /// is followed (Paths/GoTo&lt;To&gt;After&lt;From&gt;&lt;Action&gt;.cs); what an action does is the action's own code
    /// (Saves/On&lt;Step&gt;&lt;Action&gt;.cs); what every action of a step shares is the step's Post-work. A condition file is
    /// told apart while it is still a skeleton the designer wrote, in any shape it ever wrote: "Remove condition" deletes only such
    /// a file.
    /// </summary>
    public static class FlowCode
    {
        /// <summary>The condition skeleton of a path: "true = follow this path", and where what the action does goes instead.</summary>
        public static string Condition(ProcessClassNames names, Guid pathId, string from, string? action, string to) =>
            ConditionText(names.Namespace, names.ClassName, names.FormName, names.FileName, pathId.ToString(), from, action, to);

        private static string ConditionText(string space, string owner, string form, string method, string id, string from, string? action, string to) =>
            $$"""
                using App.Sdk;

                namespace {{space}}
                {
                    public sealed partial class {{owner}}
                    {
                        /// <summary>Return true to follow the path "{{from}}" --{{action ?? "automatic"}}--> "{{to}}"; every path that returns true is followed.</summary>
                        [Transition("{{id}}")] // the path's Id
                        public bool {{method}}(TransitionRequest<{{form}}> request)
                        {
                            {{OnlyDecides(action)}}
                            // Decide from request.Form (the fields) and request.Context (who started, who acts).
                            return true;
                        }
                    }
                }

                """;

        // The one line that names the right place: a condition only decides; what the action does is the action's own code.
        private static string OnlyDecides(string? action) =>
            "// Only decide here: true = follow this path." + (action is null ? "" : $" What \"{action}\" does goes in the action's code (click the action).");

        /// <summary>
        /// Whether a condition file's text is still a skeleton the designer wrote for this path, and holds nothing else: today's
        /// (Condition), the one of 2026-12-01 (before the "Only decide here" line) or the first one (until 2026-12-01: "TODO: decide
        /// from request.Form ..."). The names in it - the process's, the method's, the steps' and the action's - may be any (a step
        /// renamed since); the path's Id must be this one. Blank lines, indentation, line ends and a byte order mark do not count.
        /// </summary>
        public static bool IsUntouchedCondition(string text, Guid pathId)
        {
            var lines = Meaningful(text);
            return Shapes.Any(shape => shape.Count == lines.Count
                && shape.Zip(lines).All(pair => Regex.IsMatch(pair.Second, LinePattern(pair.First, pathId), RegexOptions.CultureInvariant)));
        }

        // Each shape's lines, the names in them marked (Mark).
        private static readonly IReadOnlyList<IReadOnlyList<string>> Shapes =
        [
            Meaningful(ConditionText(Mark("NS"), Mark("CLASS"), Mark("FORM"), Mark("METHOD"), Mark("ID"), Mark("TEXT"), Mark("TEXT"), Mark("TEXT"))),
            Meaningful(ConditionText(Mark("NS"), Mark("CLASS"), Mark("FORM"), Mark("METHOD"), Mark("ID"), Mark("TEXT"), null, Mark("TEXT"))),
            // 2026-12-01, the plain one before the "Only decide here" line.
            Meaningful($$"""
                using App.Sdk;
                namespace {{Mark("NS")}}
                {
                public sealed partial class {{Mark("CLASS")}}
                {
                /// <summary>Return true to follow the path "{{Mark("TEXT")}}" --{{Mark("TEXT")}}--> "{{Mark("TEXT")}}"; every path that returns true is followed.</summary>
                [Transition("{{Mark("ID")}}")] // the path's Id
                public bool {{Mark("METHOD")}}(TransitionRequest<{{Mark("FORM")}}> request)
                {
                // Decide from request.Form (the fields) and request.Context (who started, who acts).
                return true;
                }
                }
                }
                """),
            // The first one, until 2026-12-01.
            Meaningful($$"""
                using App.Sdk;
                namespace {{Mark("NS")}}
                {
                public sealed partial class {{Mark("CLASS")}}
                {
                /// <summary>"{{Mark("TEXT")}}" --{{Mark("TEXT")}}--> "{{Mark("TEXT")}}". Return true to follow this path.</summary>
                [Transition("{{Mark("ID")}}")] // this path's Id (TemplateWorkflowTransitions.Id): "{{Mark("TEXT")}}" --{{Mark("TEXT")}}--> "{{Mark("TEXT")}}"; the method's name does not bind it
                public bool {{Mark("METHOD")}}(TransitionRequest<{{Mark("FORM")}}> request)
                {
                // TODO: decide from request.Form (the process fields) and request.Context
                // (who started it, who acts, the organization). Every path that returns true is followed.
                return true;
                }
                }
                }
                """)
        ];

        // A name in a shape's line: a sign no code has (Regex.Escape leaves it as it is).
        private static string Mark(string name) => $"§{name}§";

        private static string LinePattern(string line, Guid pathId) =>
            "^" + Regex.Escape(line)
                .Replace(Mark("NS"), @"[\w.]+", StringComparison.Ordinal)
                .Replace(Mark("CLASS"), @"\w+", StringComparison.Ordinal)
                .Replace(Mark("FORM"), @"\w+", StringComparison.Ordinal)
                .Replace(Mark("METHOD"), @"\w+", StringComparison.Ordinal)
                .Replace(Mark("ID"), $"(?i:{Regex.Escape(pathId.ToString())})", StringComparison.Ordinal)
                .Replace(Mark("TEXT"), ".*", StringComparison.Ordinal) + "$";

        private static List<string> Meaningful(string text) =>
            text.TrimStart('﻿').Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

        /// <summary>
        /// This process's row an action's code writes (Action): the table whose record file (Saves/&lt;Table&gt;Record.cs) it opens,
        /// whether that file is of the first shape (its Save answers the sentence: DataCode.SavesASentence), a yes/no column of the
        /// table for the hint (null: a neutral hint), and the step's Post-work file from the process's folder when it saves the row
        /// (StepCode.SavesRow; the record file then shares the row in a press) - null: no Post-work of the step saves it, the
        /// action's code does. Grid (SDK 1.18): the table's rows are a grid's (Saves/&lt;Table&gt;Rows.cs) - the code sets
        /// something on every grid row's table row, and the step's Post-work (PostWork, always given then) saves them. OpenedBy
        /// (2026-12-05): the record file opens the record chosen in this Dropdown (its code) - the code opens it the same way.
        /// </summary>
        public sealed record ActionRow(string Table, bool SavesASentence, string? FlagColumn, string? PostWork = null, string? Grid = null, string? OpenedBy = null);

        /// <summary>
        /// An action's own code skeleton ([Action], Saves/On&lt;Step&gt;&lt;Action&gt;.cs): what taking the action does. With row,
        /// it comes ready to write this process's row of that table - opened, an empty line for the developer's own line under a
        /// hint, and where the step's Post-work saves the row (owner's decision 2026-12-02: one row per press, saved once at the
        /// end) a line saying so (DataCode.PostWorkSaves) - the action only sets what its button changes; else the row saved here,
        /// the action refused with Save's sentence when it cannot be (DataCode.ActionSaveLine, in the record file's shape). Without,
        /// the plain skeleton with its how-to.
        /// </summary>
        public static string Action(ProcessClassNames names, Guid actionId, string step, string action, ActionRow? row)
        {
            var body = row is null
                ? """
                    // request.Form holds the fields; what you set on it is saved.
                    // To write this process's row of a table (Saves/<Table>Record.cs):
                    //     var row = <Table>Record.Open(request.Context);
                    //     row.<Column> = ...;
                    //     if (<Table>Record.Save(request.Context, row) is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);
                    // Where the step's Post-work saves the row (its block for the table), leave the save to it: it saves the same row after.
                    // To stop the action, return ActionResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
                    """
                : ReadyBody(row);
            var lines = string.Join(Environment.NewLine, body.Split('\n').Select(l => l.TrimEnd('\r')).Select(l => l.Length == 0 ? "" : new string(' ', 12) + l));
            return $$"""
                using App.Sdk;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                        /// <summary>Runs when "{{action}}" is taken on "{{step}}", before the step's Post-work.</summary>
                        [Action("{{actionId}}")] // the action's Id: "{{step}}" -> "{{action}}"
                        public ActionResult {{names.FileName}}(ActionRequest<{{names.FormName}}> request)
                        {
                {{lines}}
                            return ActionResult.Continue();
                        }
                    }
                }

                """;
        }

        // The body that writes this process's row: the row opened, the developer's line under its hint, then the line saying the
        // step's Post-work saves it - or, where none does, the row saved here.
        private static string ReadyBody(ActionRow row)
        {
            var name = DataCode.RowVariable(row.Table);
            var hint = row.FlagColumn is string flag ? $"// e.g. {name}.{flag} = true;" : "// Set its columns here.";
            if (row.Grid is string grid)
            {
                // A grid's rows: the same on every row - the step's Post-work saves them after this code (one press, one set of rows).
                var gridRow = DataCode.GridRowVariable(name);
                return string.Join("\n",
                    "// request.Form holds the fields; what you set on it is saved.",
                    DataCode.ForeachLine(gridRow, grid),
                    "{",
                    "    " + DataCode.RowsOpenLine(row.Table, name, gridRow),
                    "    " + (row.FlagColumn is null ? "// Set its columns here." : hint),
                    "}",
                    "",
                    DataCode.PostWorkSavesRows(row.Table, row.PostWork ?? "Steps/"),
                    "// To stop the action, return ActionResult.Reject(\"your sentence\"): the person sees the sentence and nothing is saved.");
            }
            return string.Join("\n",
                "// request.Form holds the fields; what you set on it is saved.",
                row.OpenedBy is string dropdown ? new OpenedBy(dropdown, []).OpenLine(row.Table, name) : DataCode.OpenLine(row.Table, name),
                hint,
                "",
                row.PostWork is string postWork ? DataCode.PostWorkSaves(row.Table, postWork) : DataCode.ActionSaveLine(row.Table, name, row.SavesASentence),
                "// To stop the action, return ActionResult.Reject(\"your sentence\"): the person sees the sentence and nothing is saved.");
        }

        /// <summary>
        /// The line the ready code had until 2026-12-02 between its first comment and the open line, when the action's own save ran
        /// before the Post-work that makes the row; it goes where the save is left to the Post-work (SavedByPostWork).
        /// </summary>
        public const string RowNotThereYet = "// Runs before the step's Post-work: where a Post-work first makes the row, the row is not there yet.";

        /// <summary>
        /// An action's code once the step's Post-work saves this process's row of the table (StepCode.SavesRow; owner's decision
        /// 2026-12-02: one row per press, the action sets what its button changes, the Post-work saves it once, at the end): in each
        /// [Action("&lt;id&gt;")] method of these actions, the save line as the designer wrote it (DataCode.ActionSaveLine, either
        /// shape) becomes DataCode.PostWorkSaves, at its indentation, and the old line RowNotThereYet goes. A save the developer
        /// changed, and everything else, stays as it is, line ends included. Only with a record file that shares the row in a press
        /// (DataCode.SharesTheRow): otherwise the Post-work would save another copy. postWork: its file from the process's folder.
        /// Null: no such save line (or code that does not parse).
        /// </summary>
        public static string? SavedByPostWork(string text, IReadOnlyCollection<Guid> actions, string table, string postWork)
        {
            var tree = CSharpSyntaxTree.ParseText(text);
            var root = tree.GetRoot();
            if (root.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
                return null;
            var row = DataCode.RowVariable(table);
            string[] saves = [DataCode.ActionSaveLine(table, row), DataCode.ActionSaveLine(table, row, savesASentence: true)];
            var source = tree.GetText();
            var lines = source.Lines;
            var instead = new Dictionary<int, string?>(); // a line → its text (null: it goes)
            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (ActionOf(method) is not Guid id || !actions.Contains(id) || method.Body is not { } body)
                    continue;
                var first = lines.GetLineFromPosition(body.OpenBraceToken.SpanStart).LineNumber + 1;
                var last = lines.GetLineFromPosition(body.CloseBraceToken.SpanStart).LineNumber - 1;
                var inside = Enumerable.Range(first, Math.Max(0, last - first + 1)).ToList();
                var saved = inside.Where(i => saves.Contains(lines[i].ToString().Trim())).ToList();
                if (saved.Count == 0)
                    continue;
                foreach (var i in saved)
                    instead[i] = DataCode.PostWorkSaves(table, postWork);
                foreach (var i in inside.Where(i => lines[i].ToString().Trim() == RowNotThereYet))
                    instead[i] = null;
            }
            if (instead.Count == 0)
                return null;
            var written = new StringBuilder();
            foreach (var line in lines)
            {
                if (!instead.TryGetValue(line.LineNumber, out var with))
                    written.Append(source.ToString(line.SpanIncludingLineBreak));
                else if (with is not null)
                {
                    var own = line.ToString();
                    written.Append(own[..(own.Length - own.TrimStart().Length)]).Append(with)
                        .Append(source.ToString(TextSpan.FromBounds(line.End, line.EndIncludingLineBreak)));
                }
            }
            return written.ToString();
        }

        // The action an [Action("<guid>")] method binds (the way the designer writes it and finds it); null: another method.
        private static Guid? ActionOf(MethodDeclarationSyntax method)
        {
            foreach (var attribute in method.AttributeLists.SelectMany(l => l.Attributes))
                if (StepCode.LastName(attribute.Name) is "Action" or "ActionAttribute"
                    && attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression is LiteralExpressionSyntax literal
                    && Guid.TryParse(literal.Token.ValueText, out var id))
                    return id;
            return null;
        }

        /// <summary>
        /// The first yes/no column of a table's class (by its name, in its file's text) for the action code's hint - not the delete
        /// flag (IsDeleted, IsActive); null: it has none, or the text does not hold the class.
        /// </summary>
        public static string? FlagColumn(string classText, string table) =>
            CSharpSyntaxTree.ParseText(classText).GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
                .FirstOrDefault(c => c.Identifier.ValueText == table)?.Members.OfType<PropertyDeclarationSyntax>()
                .FirstOrDefault(p => (p.Type is NullableTypeSyntax nullable ? nullable.ElementType : p.Type) is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.BoolKeyword }
                    && p.Identifier.ValueText is not ("IsDeleted" or "IsActive"))
                ?.Identifier.ValueText;
    }
}
