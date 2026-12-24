using App.Application.Features.Designer;
using App.Application.Features.Processes;
using System.Text.RegularExpressions;

namespace App.Application.Features.PageDesigner
{
    /// <summary>
    /// The Dropdown whose chosen record a table's block in a step's Post-work opens ("Write to a table…" → the record chosen in
    /// &lt;Dropdown&gt;, 2026-12-05; owner's decision: a change to a row is a process): its form property's code, and the columns its
    /// choices show a record by - the line after the save names the record saved with them, so the form names a new one too.
    /// </summary>
    public sealed record OpenedBy(string Dropdown, IReadOnlyList<string> Shown)
    {
        /// <summary>The line of the block that opens the record: "var leaveType = LeaveTypeRecord.Open(request.Context, request.Form.LeaveType);".</summary>
        public string OpenLine(string table, string row) => $"var {row} = {DataCode.RecordFile(table)}.Open(request.Context, request.Form.{Dropdown});";

        /// <summary>
        /// The line after the block's save: the Dropdown is set to the record saved, so a new record is named on the page and the
        /// next step opens the same one - "request.Form.LeaveType = new Reference(leaveType.Id, leaveType.Name); // ...".
        /// </summary>
        public string ChosenLine(string row)
        {
            var text = Shown.Count == 0 ? $"{row}.Id.ToString()" : string.Join(" + \" \" + ", Shown.Select(c => $"{row}.{c}"));
            return $"request.Form.{Dropdown} = new Reference({row}.Id, {text}{ChosenLineEnd}";
        }

        /// <summary>How ChosenLine ends, after the text it names the record by (DataCode.IsChosenLine reads it back).</summary>
        public const string ChosenLineEnd = "); // the Dropdown names the record saved (a new one too)";
    }

    /// <summary>
    /// "Write to a table…" → the record chosen in a Dropdown (2026-12-05): the form changes one record of a table - the one chosen
    /// in the Dropdown, or a new one when none is chosen. The shared part is Saves/&lt;Table&gt;Record.cs in its "opened record"
    /// shape (OpenedRecord): Open(context, chosen) and Save(context, row), as this process's row has them; the fields' lines live
    /// in the ticked steps' Post-work (PostWorkBlock with OpenedBy). A table of the process, of another process (2026-12-06) or a shared table.
    /// </summary>
    public static partial class DataCode
    {
        /// <summary>
        /// Saves/&lt;Table&gt;Record.cs for the record chosen in a Dropdown (written once; the developer's after): Open(context,
        /// chosen) - the chosen record as last saved, a new one (a new Id) when none is chosen, and when the chosen one is not in the
        /// table (taken out since, or an Id that never was one) a record with no Id, which Save refuses - so no row is ever made or
        /// changed by such an Id; one record per press of a button, as this process's row (Opened) - and Save(context, row): that
        /// refusal, an update, or a new row after the required columns' checks (as Record's). type: how the code names the table's
        /// class (DataTableInfo.TypeName: another process's or a shared table by its full name). written: the columns a field is written to already
        /// (every other required column has a reminder above its check).
        /// </summary>
        public static string OpenedRecord(ProcessClassNames names, DataModelInfo model, string type, IReadOnlyCollection<string> written)
        {
            var table = model.Type.Name;
            var record = RecordFile(table);
            var row = RowVariable(table);
            var instance = InstanceReference(model);
            var link = instance is null ? "" : $", {instance.Property.Name} = context.InstanceId";
            var checks = new List<string>();
            foreach (var column in Checked(model))
            {
                if (RequiredCheck(row, column) is not string check)
                    continue;
                if (!written.Contains(column.Name))
                    checks.Add(RecordReminder(column.Name));
                checks.Add(check);
            }
            var body = string.Join(Environment.NewLine, checks.Select(l => new string(' ', 12) + l));
            var gone = $"The {Words(table, false).ToLowerInvariant()} chosen is not there any more: choose another one.";
            return $$"""
                using App.Sdk;
                {{RecordUsing}}

                namespace {{names.Namespace}}
                {
                    /// <summary>
                    /// The {{table}} record this process changes: the one chosen in a Dropdown of the form, or a new one when none is chosen.
                    /// A step's Post-work (Steps/On&lt;Step&gt;Exit.cs) opens it, sets the fields chosen for that step and saves it - the page
                    /// designer writes those lines; an action's own code opens the same record and sets what its button changes. Written
                    /// by the page designer; yours to change.
                    /// </summary>
                    public static class {{record}}
                    {
                        /// <summary>
                        /// Opens the record chosen (chosen: the Dropdown's value) as it was last saved, or a new one when none is chosen. A
                        /// press of a button opens it once: the action's code and the step's Post-work get the same record.
                        /// </summary>
                        public static {{type}} Open(IFlowContext context, Reference? chosen) =>
                            {{OpenedCall("context")}} chosen is null
                                ? new {{type}} { Id = Guid.NewGuid(){{link}} } // none chosen: a new record
                                : context.Data.Set<{{type}}>().Find(chosen.Id) ?? new {{type}}()); // not in the table: no Id, Save refuses it

                        // The record each press of a button opened (a press has one context.Data), forgotten when the press ends.
                        private static readonly ConditionalWeakTable<IProcessData, {{type}}> {{OpenedField}} = new();

                        /// <summary>
                        /// Saves the record and answers null. A record chosen that is not in the table is not saved, and a new one only
                        /// with every required column filled: Save answers why and the step returns that answer - the person sees the
                        /// sentence on the page and nothing is saved.
                        /// </summary>
                        public static StepResult? Save(IFlowContext context, {{type}} {{row}})
                        {
                            if ({{row}}.Id == Guid.Empty)
                                return NotSaved("{{gone}}");
                            var rows = context.Data.Set<{{type}}>();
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

                        {{string.Join(Environment.NewLine + new string(' ', 8), NotSavedMember)}}
                    }
                }

                """;
        }

        /// <summary>
        /// Whether a record file (Saves/&lt;Table&gt;Record.cs, its lines) is of the "opened record" shape (OpenedRecord): its Open takes
        /// the record chosen - Open(IFlowContext context, Reference? chosen) - and not only the context (this process's row, Record).
        /// </summary>
        public static bool IsOpenedRecord(IEnumerable<string> recordLines) => recordLines.Any(l => OpenedOpen().IsMatch(l));

        /// <summary>
        /// Whether a line (trimmed) is the line after a block's save that sets the Dropdown to the record saved (OpenedBy.ChosenLine),
        /// whatever text it names the record by: taken out with its block while as the designer writes it.
        /// </summary>
        public static bool IsChosenLine(string line, string dropdown, string row) =>
            line.StartsWith($"request.Form.{dropdown} = new Reference({row}.Id, ", StringComparison.Ordinal)
            && line.EndsWith(OpenedBy.ChosenLineEnd, StringComparison.Ordinal);

        /// <summary>
        /// A Dropdown's choices file read back (2026-12-05) in the shape Picker writes: its names (namespace, process class, form
        /// class, file name), its label, the columns a record shows by and its fills - what Picker would be given to write it again.
        /// Null: the file is not in that shape (its class, form, label or text cannot be read).
        /// </summary>
        public static (ProcessClassNames Names, string Label, IReadOnlyList<string> Shown, IReadOnlyList<(string Column, string FieldCode)> Fills)? PickerParts(
            string text, string fileName)
        {
            var space = Regex.Match(text, @"^namespace\s+([\w.]+)\s*$", RegexOptions.Multiline);
            var owner = Regex.Match(text, @"public sealed partial class (\w+)");
            var form = Regex.Match(text, @"LookupRequest<(\w+)>");
            var label = Regex.Match(text, @"^\s*\[Lookup\(""[^""]+""\)\] // the field's Id: ""(.*)""\r?$", RegexOptions.Multiline);
            if (!space.Success || !owner.Success || !form.Success || !label.Success || ShownBy(text) is not { } shown)
                return null;
            var fills = Regex.Matches(text, @"^\s*\.Fill\(f => f\.(\w+), r\.(\w+)\)", RegexOptions.Multiline)
                .Select(m => (Column: m.Groups[2].Value, FieldCode: m.Groups[1].Value)).ToList();
            return (new ProcessClassNames(space.Groups[1].Value, owner.Groups[1].Value, form.Groups[1].Value, fileName), label.Groups[1].Value, shown, fills);
        }

        /// <summary>
        /// The columns a Dropdown's choices show a record by, read from the reference they make (Picker: "new Reference(r.Id, r.Name)",
        /// several joined by " + \" \" + "); null: written another way.
        /// </summary>
        public static IReadOnlyList<string>? ShownBy(string text) =>
            ShownText().Match(text) is { Success: true } match
                ? match.Groups["text"].Value.Split(" + \" \" + ").Select(part => part["r.".Length..]).ToList()
                : null;

        [GeneratedRegex(@"\bOpen\s*\(\s*(?:App\.Sdk\.)?IFlowContext\s+\w+\s*,\s*(?:App\.Sdk\.)?Reference\?")]
        private static partial Regex OpenedOpen();

        [GeneratedRegex(@"new Reference\(r\.Id, (?<text>r\.\w+(?: \+ "" "" \+ r\.\w+)*)\)")]
        private static partial Regex ShownText();
    }
}
