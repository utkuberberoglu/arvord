using App.Application.Features.Designer;
using App.Application.Features.Processes;
using System.Reflection;
using System.Text.RegularExpressions;

namespace App.Application.Features.PageDesigner
{
    /// <summary>
    /// A grid's rows written to one of this process's tables (SDK 1.18, plan "Many rows from one form" phase 2; docs
    /// writing-to-a-table.md "A grid's rows"): one table row per grid row, the table row's Id being the grid row's Id (RowId) -
    /// no extra column. The shared part is Saves/&lt;Table&gt;Rows.cs (Rows: Open, Save, RemoveGone), written once; each ticked
    /// step's Post-work holds the loop (RowsBlock): for each grid row, open its table row, one line per column written on that
    /// step, the table's marker, save - then the rows whose grid row is gone are removed. The table holds "whose rows these are"
    /// in its reference to WorkflowInstance (InstanceReference); a step writes only what it is ticked for, an action's own code
    /// opens the same rows and leaves the saving to the step's Post-work.
    /// </summary>
    public static partial class DataCode
    {
        /// <summary>The name of a grid row class's [RowId] property the designer writes (FormCode.RowIdMember) and the loop reads.</summary>
        public const string RowIdProperty = "RowId";

        /// <summary>The name the loop gives the grid row's number, for the sentence of a row that cannot be saved.</summary>
        public const string NumberName = "number";

        private const string RowsSuffix = "Rows";

        /// <summary>The file in Saves/ - and the static class in it - that opens, saves and removes this process's rows of a table written from a grid.</summary>
        public static string RowsFile(string table) => table + RowsSuffix;

        /// <summary>
        /// The table whose rows file (Rows) a Saves/ file is - by its name without ".cs" and its lines: "LeaveRows" holding the static
        /// class LeaveRows and its Save and RemoveGone; null: another file.
        /// </summary>
        public static string? RowsTableOf(string name, IEnumerable<string> lines)
        {
            if (!name.EndsWith(RowsSuffix, StringComparison.Ordinal) || name.Length == RowsSuffix.Length)
                return null;
            var text = lines.ToList();
            return text.Any(l => l.Contains($"static class {name}", StringComparison.Ordinal)) && text.Any(l => l.Contains(" RemoveGone(IFlowContext ", StringComparison.Ordinal))
                ? name[..^RowsSuffix.Length]
                : null;
        }

        /// <summary>
        /// What a grid column's line is read as (PostWorkWrite.Field): "&lt;Grid&gt;.&lt;Column&gt;" - as a row button's Fill names a
        /// table's column -, never a top-level field's code (which has no "."). The grid itself is its code, on the table's Id.
        /// </summary>
        public static string GridColumn(string grid, string column) => $"{grid}.{column}";

        /// <summary>The grid and the column of a PostWorkWrite.Field that is a grid column's (GridColumn); null: a top-level field's.</summary>
        public static (string Grid, string Column)? GridColumnOf(string? field) =>
            field?.IndexOf('.') is int dot and > 0 ? (field[..dot], field[(dot + 1)..]) : null;

        /// <summary>The name the loop gives the grid row: "row" - "gridRow" when the table's row is named "row" (a table "Row").</summary>
        public static string GridRowVariable(string row) => row == "row" ? "gridRow" : "row";

        // A table's row name in its rows file: RowVariable, but never a name the file's own code has.
        private static string RowsRowName(string table) =>
            RowVariable(table) is var name && name is "rowId" or "number" or "kept" or "gone" or "sentence" or "r" ? name + "Row" : RowVariable(table);

        /// <summary>
        /// The shared part of writing a grid's rows to a table, Saves/&lt;Table&gt;Rows.cs (written once; the developer's after):
        /// Open(context, rowId) - the grid row's table row as last saved, or a new one with that Id and the process column set;
        /// this process's rows read once per press of a button and shared within it (Opened, as &lt;Table&gt;Record.Open shares its
        /// row: the action's code and the step's Post-work get the same rows, nothing outlives the press or reaches another
        /// process) -, Save(context, row, number) - updated, or a new row only with every required column filled (the sentence
        /// names the grid and the row: "Leaves, row 2: Leave start must be filled.") - and RemoveGone(context, gridRows) - this
        /// process's rows whose grid row is gone: a table with a yes/no IsDeleted column gets it set, another a delete; DataSet
        /// refuses a row another points to, naming it. written: the columns a grid column is written to already (every other
        /// required column has a reminder above its check). The table holds its process in instance (InstanceReference).
        /// </summary>
        public static string Rows(ProcessClassNames names, DataModelInfo model, DataReference instance, string gridLabel, string grid,
            IReadOnlyCollection<string> written)
        {
            var table = model.Type.Name;
            var rows = RowsFile(table);
            var row = RowsRowName(table);
            var checks = new List<string>();
            foreach (var column in Checked(model))
            {
                if (RequiredCheck(column.Name, column.Type, row, number: NumberName) is not string check)
                    continue;
                if (!written.Contains(column.Name))
                    checks.Add(RowsReminder(column.Name));
                checks.Add(check);
            }
            var body = string.Join(Environment.NewLine, checks.Select(l => new string(' ', 12) + l));
            var deleted = model.Schema.Any(c => c.Name == "IsDeleted" && c.Type == typeof(bool));
            var remove = deleted
                ? $$"""
                            foreach (var gone in rows.Values.Where(r => !kept.Contains(r.Id) && !r.IsDeleted).ToList())
                            {
                                gone.IsDeleted = true; // kept in the table, marked deleted
                                context.Data.Set<{{table}}>().Update(gone);
                            }
                """
                : $$"""
                            foreach (var gone in rows.Values.Where(r => !kept.Contains(r.Id)).ToList())
                            {
                                context.Data.Set<{{table}}>().Remove(gone.Id); // deleted from the table - refused while another row points to it
                                rows.Remove(gone.Id);
                            }
                """;
            var label = Xml(gridLabel);
            return $$"""
                using App.Sdk;
                {{RecordUsing}}

                namespace {{names.Namespace}}
                {
                    /// <summary>
                    /// This process's {{table}} rows: one per row of the grid "{{label}}" ({{GridMark(grid)}}) - a row's Id is its grid row's Id ({{RowIdProperty}}). A
                    /// step's Post-work (Steps/On&lt;Step&gt;Exit.cs) opens each grid row's row, sets the columns chosen for that step and saves it,
                    /// then takes out the rows whose grid row is gone - the page designer writes those lines; an action's own code opens the same
                    /// rows and sets what its button changes. Written by the page designer; yours to change.
                    /// </summary>
                    public static class {{rows}}
                    {
                        /// <summary>
                        /// Opens the row of a grid row: as it was last saved, or a new one while it has none. A press of a button reads this
                        /// process's rows once: the action's code and the step's Post-work get the same rows, so what the action sets is saved
                        /// with the step's columns.
                        /// </summary>
                        public static {{table}} Open(IFlowContext context, Guid rowId)
                        {
                            var rows = Read(context);
                            if (!rows.TryGetValue(rowId, out var {{row}}))
                                rows[rowId] = {{row}} = new {{table}} { Id = rowId, {{instance.Property.Name}} = context.InstanceId };
                            return {{row}};
                        }

                        /// <summary>
                        /// Saves the row and answers null. A new row is saved only with every required column filled: when one is empty,
                        /// Save answers why, with the grid row's number, and the step returns that answer - the person sees the sentence on
                        /// the page and nothing is saved.
                        /// </summary>
                        public static StepResult? Save(IFlowContext context, {{table}} {{row}}, int {{NumberName}})
                        {
                            var rows = context.Data.Set<{{table}}>();
                            if (rows.Find({{row}}.Id) is not null)
                            {
                                rows.Update({{row}}); // saved before: updated
                                return null;
                            }
                            // A new row: a required column left empty (0001-01-01, an empty Guid, 0, "") is not saved.
                            // Where 0 is a real value, change its line.
                {{body}}
                            rows.Add({{row}});
                            return null;
                        }

                        /// <summary>
                        /// Takes out this process's rows whose grid row was taken out of "{{label}}" ({{(deleted ? "marked deleted" : "deleted from the table")}}); rowIds: the
                        /// Ids of the grid's rows now. To keep them, change the lines below - or take this call out of the step's Post-work.
                        /// </summary>
                        public static void RemoveGone(IFlowContext context, IEnumerable<Guid>? rowIds)
                        {
                            var kept = (rowIds ?? []).ToHashSet();
                            var rows = Read(context);
                {{remove}}
                        }

                        // This process's rows each press of a button read (a press has one context.Data), forgotten when the press ends.
                        private static readonly ConditionalWeakTable<IProcessData, Dictionary<Guid, {{table}}>> {{OpenedField}} = new();

                        private static Dictionary<Guid, {{table}}> Read(IFlowContext context) =>
                            {{OpenedField}}.GetValue(context.Data, _ => context.Data.Query<{{table}}>()
                                .Where(r => r.{{instance.Property.Name}} == context.InstanceId)
                                .ToDictionary(r => r.Id));

                        // Why the row is not saved: the person sees this sentence on the page, and nothing is saved.
                        private static StepResult {{NotSavedMethod}}(int {{NumberName}}, string sentence) => StepResult.Reject($"{{Interpolated(gridLabel)}}, row {{{NumberName}}}: {sentence}");
                    }
                }

                """;
        }

        // Text in a summary (XML).
        private static string Xml(string text) => text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);

        // Text inside a C# interpolated string literal.
        private static string Interpolated(string text) =>
            text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)
                .Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal).ReplaceLineEndings(" ");

        /// <summary>
        /// The reminder a rows file (Rows) has above the check of a NOT NULL column no grid column is written to yet; it goes when
        /// one is.
        /// </summary>
        public static string RowsReminder(string column) =>
            $"// {column}: no column of the grid is written to it yet - set it in the loop of the step's Post-work that makes the rows.";

        /// <summary>The comment above a grid's loop in a step's Post-work (RowsBlock): what it does, in plain words.</summary>
        public static string RowsComment(string gridLabel, string table) =>
            $"// Saves each row of \"{gridLabel.ReplaceLineEndings(" ")}\" to the {table} table and takes out the rows taken out of it (Saves/{RowsFile(table)}.cs).";

        /// <summary>Whether a line (trimmed) is the comment of the table's loop (RowsComment), whatever the grid's label is now.</summary>
        public static bool IsRowsComment(string line, string table) =>
            line.StartsWith("// Saves each row of \"", StringComparison.Ordinal) && line.EndsWith($"(Saves/{RowsFile(table)}.cs).", StringComparison.Ordinal);

        /// <summary>The line before a grid's loop that counts its rows (RowsBlock).</summary>
        public static string CounterLine(string number) => $"var {number} = 0;";

        /// <summary>The first line in a grid's loop: the row's number.</summary>
        public static string CountLine(string number) => $"{number}++;";

        /// <summary>The loop over a grid's rows (RowsBlock): "foreach (var row in request.Form.Leaves ?? [])".</summary>
        public static string ForeachLine(string gridRow, string grid) => $"foreach (var {gridRow} in request.Form.{grid} ?? [])";

        /// <summary>The line in a grid's loop that opens the grid row's table row.</summary>
        public static string RowsOpenLine(string table, string row, string gridRow) =>
            $"var {row} = {RowsFile(table)}.Open(request.Context, {gridRow}.{RowIdProperty});";

        /// <summary>The line in a grid's loop that saves the row; when it cannot be (a new row with a required column empty), the step returns Save's answer.</summary>
        public static string RowsSaveLine(string table, string row, string number, string notSaved = NotSavedName) =>
            $"if ({RowsFile(table)}.Save(request.Context, {row}, {number}) is StepResult {notSaved}) return {notSaved};";

        /// <summary>The line after a grid's loop: this process's rows whose grid row is gone are taken out.</summary>
        public static string RemoveGoneLine(string table, string grid, string gridRow) =>
            $"{RowsFile(table)}.RemoveGone(request.Context, request.Form.{grid}?.Select({gridRow} => {gridRow}.{RowIdProperty}));";

        // How a rows file names the grid it was written for (in its summary; RowsGridOf reads it back).
        private static string GridMark(string grid) => $"request.Form.{grid}";

        /// <summary>
        /// What a step's Post-work holds for a grid's rows written to a table: what it does (RowsComment), the counter, the loop -
        /// the number, the table row opened (RowsOpenLine), one line per column written on this step (RowsLine), the table's
        /// marker the next column goes above (PostWorkMarker), the row saved (RowsSaveLine) - and RemoveGone after it. Lines
        /// without the block's own indentation (those in the loop have their four spaces).
        /// </summary>
        public static IReadOnlyList<string> RowsBlock(string table, string gridLabel, string grid, string row, string gridRow, string number,
            IReadOnlyList<string> lines, string notSaved = NotSavedName) =>
        [
            RowsComment(gridLabel, table),
            CounterLine(number),
            ForeachLine(gridRow, grid),
            "{",
            "    " + CountLine(number),
            "    " + RowsOpenLine(table, row, gridRow),
            .. lines.Select(l => "    " + l),
            "    " + PostWorkMarker(table),
            "    " + RowsSaveLine(table, row, number, notSaved),
            "}",
            RemoveGoneLine(table, grid, gridRow)
        ];

        /// <summary>A grid column's line in the loop (RowsBlock): the column gets the cell - "leave.StartDate = row.Start ?? leave.StartDate;" (PostWorkLine's shapes).</summary>
        public static string RowsLine(string columnCode, string fieldType, PropertyInfo column, string row, string gridRow) =>
            SaveLine(columnCode, fieldType, column, update: true, form: gridRow, row: row);

        /// <summary>A grid column's line for a column of this name, C# type and NULL - as it is, or as "Edit table" makes it.</summary>
        public static string RowsLine(string columnCode, string fieldType, string column, Type columnType, bool nullable, string row, string gridRow) =>
            SaveLine(columnCode, fieldType, column, columnType, nullable, update: true, form: gridRow, row: row);

        /// <summary>
        /// The column and the grid column of a line of a grid's loop as the designer writes it (RowsLine, with the loop's names);
        /// null: another line - the developer's.
        /// </summary>
        public static (string Column, string Field)? GridBindingOf(string line, string row, string gridRow) =>
            GridSetLine().Match(line) is { Success: true } match && match.Groups["row"].Value == row && match.Groups["form"].Value == gridRow
                ? (match.Groups["column"].Value, match.Groups["field"].Value)
                : null;

        /// <summary>The name of the grid row a line of a grid's loop reads its cell from (RowsLine's shape); null: not such a line.</summary>
        public static string? GridRowOf(string line) => GridSetLine().Match(line) is { Success: true } match ? match.Groups["form"].Value : null;

        /// <summary>
        /// The line an action's own code has after its loop over a grid's rows (FlowCode.Action): the step's Post-work saves them, with
        /// the step's columns - an action's code never saves a grid's rows itself (the designer gives the step's Post-work the loop).
        /// </summary>
        public static string PostWorkSavesRows(string table, string postWork) =>
            $"// The step's Post-work ({postWork}) saves the {table} rows after this code, with the step's columns.";

        /// <summary>
        /// The grid (its code) a rows file (its lines) was written for: the one its summary names ("(request.Form.Leaves)" →
        /// Leaves); null: not found.
        /// </summary>
        public static string? RowsGridOf(IEnumerable<string> lines) =>
            lines.Select(l => RowsGridPattern().Match(l)).FirstOrDefault(m => m.Success)?.Groups[1].Value;

        [GeneratedRegex(@"^(?<row>\w+)\.(?<column>\w+) = (?:\(\w+\?\))?(?<form>\w+)\.(?<field>\w+)(?:\?\.Id)?(?: \?\? \k<row>\.\k<column>)?;$")]
        private static partial Regex GridSetLine();

        [GeneratedRegex(@"\(request\.Form\.(\w+)\)")]
        private static partial Regex RowsGridPattern();
    }
}
