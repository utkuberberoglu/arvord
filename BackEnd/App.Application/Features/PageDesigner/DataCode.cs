using App.Application.Texts;
using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.Processes;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace App.Application.Features.PageDesigner
{
    /// <summary>
    /// The C# the page designer writes when a table is dropped on a page: a [Lookup] for a record-picking
    /// field, a [Command] for a list. Plain text, written once (IProcessCodeWriter.WriteProcessFile); the
    /// file is then the process developer's to change. The record's Id always comes along.
    /// </summary>
    public static partial class DataCode
    {
        /// <summary>
        /// How many choices a record-picking field's list shows at most (Picker): the first that match what is typed, so the
        /// query stays small however big the table is (the product passes the list on as it is).
        /// </summary>
        public const int ChoicesShown = 50;

        /// <summary>
        /// A record-picking field's choices: searched by its text columns, filling other fields - a table's deleted rows left
        /// out (HasDeletedFlag), at most ChoicesShown of them - and its read-only value (ValueMethod). grid: the field is a
        /// column of that grid instead (a Dropdown column, 2026-12-04; its label): its choices in each row and no read-only value,
        /// since a column has no step modes and the product would never ask for one.
        /// </summary>
        public static string Picker(ProcessClassNames names, DataTableInfo table, Guid fieldId, string fieldLabel,
            IReadOnlyList<string> textColumns, IReadOnlyList<(string Column, string FieldCode)> fills, string? grid = null, bool opens = false)
        {
            // opens (2026-12-05): the Dropdown opens the record a form changes ("Write to a table…" → the record chosen in it) - every
            // record can be chosen, those removed from use too, after the others and marked as the package's lists mark them; and no
            // read-only value (its first row would stand on a finished "new record" page).
            var removed = opens && table.HasDeletedFlag;
            var text = string.Join(" + \" \" + ", textColumns.Select(c => $"r.{c}"));
            var searched = textColumns.Count > 1 ? $"({text})" : text;
            var selected = new[] { "Id" }.Concat(textColumns).Concat(fills.Select(f => f.Column)).Concat(removed ? new[] { "IsDeleted" } : Array.Empty<string>()).Distinct().Select(c => $"r.{c}");
            var order = (removed ? ".OrderBy(r => r.IsDeleted)" : "")
                + string.Join("", textColumns.Select((c, i) => i == 0 && !removed ? $".OrderBy(r => r.{c})" : $".ThenBy(r => r.{c})"));
            var fillCalls = string.Concat(fills.Select(f => $"\n                    .Fill(f => f.{f.FieldCode}, r.{f.Column})"));
            var whose = grid is null ? $"\"{fieldLabel}\"" : $"\"{fieldLabel}\" in each row of \"{grid}\"";
            var binds = grid is null ? $"the field's Id: \"{fieldLabel}\"" : $"the column's Id: \"{fieldLabel}\" in \"{grid}\"";
            var value = grid is null && !opens ? "\n\n" + ValueMethod(names, table, fieldId, fieldLabel, names.FileName + "Value", textColumns) : "";
            var what = !opens ? "." : removed ? " - the record the form changes; those removed from use come last, marked." : " - the record the form changes.";
            var marked = removed ? ", r.IsDeleted ? \"Removed from use\" : null" : "";
            return $$"""
                using App.Sdk;
                using App.Sdk.Tables;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                        /// <summary>
                        /// The choices of {{whose}}: {{table.Name}} rows, searched as the person types{{what}}
                        /// {{Yours}}
                        /// </summary>
                        [Lookup("{{fieldId}}")] // {{binds}}
                        public IEnumerable<LookupItem<{{names.FormName}}>> {{names.FileName}}Choices(LookupRequest<{{names.FormName}}> request)
                        {
                            var typed = request.Query;
                            return {{table.Query}}{{(opens ? "" : NotDeleted(table))}}
                                .Where(r => {{searched}}.Contains(typed))
                                {{order}}
                                .Take({{ChoicesShown}}) // the first {{ChoicesShown}} that match what is typed
                                .Select(r => new { {{string.Join(", ", selected)}} })
                                .ToList()
                                .Select(r => new LookupItem<{{names.FormName}}>(new Reference(r.Id, {{text}}), {{text}}{{marked}}){{fillCalls}});
                        }{{value}}
                    }
                }

                """;
        }

        // The last line of the summary of a file the page designer writes once (Fields/, Commands/, Saves/).
        private const string Yours = "Written by the page designer; yours to change.";

        // A choice list's and a read-only value's line that leaves a table's deleted rows out (none when it has no such flag).
        private static string NotDeleted(DataTableInfo table) => table.HasDeletedFlag ? HideRemoved : "";

        // The query step that leaves out the rows removed from use (a yes/no IsDeleted).
        private const string HideRemoved = "\n                .Where(r => !r.IsDeleted)";

        // The summary's word on a Saves/ file's marker (never the marker's own text: the next field goes above the first line
        // holding that).
        private const string NextField = "The designer adds the next field above bpm:fields.";

        // Where a [FieldDefault] writes its value: while the field is read-only and empty, or (Refresh) on every such step.
        private static string WhenWritten(bool refresh) => refresh ? "on every step where it is read-only" : "where it is read-only and still empty";

        /// <summary>
        /// One value of a column for a field ("Read from a table"): the row chosen by the filter (or the
        /// first one), read in SQL, written on the server where the field is read-only and empty
        /// (refresh: again on every step). clr: the field's C# type.
        /// </summary>
        public static string ColumnValue(ProcessClassNames names, DataTableInfo table, Guid fieldId, string fieldLabel, string column,
            string clr, string? filterColumn, string? filterBy, bool refresh)
        {
            var (setup, where) = Filter(filterColumn, filterBy);
            return $$"""
                using App.Sdk;
                using App.Sdk.Tables;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                        /// <summary>
                        /// "{{fieldLabel}}" {{WhenWritten(refresh)}}: {{table.Name}}.{{column}} of one row.
                        /// {{Yours}}
                        /// </summary>
                        [FieldDefault("{{fieldId}}"{{(refresh ? ", Refresh = true" : "")}})] // the field's Id: "{{fieldLabel}}"
                        public {{clr}}? {{names.FileName}}Value(PageRequest<{{names.FormName}}> request)
                        {
                            {{setup}}return {{table.Query}}{{where}}
                                .Select(r => ({{clr}}?)r.{{column}})
                                .FirstOrDefault();
                        }
                    }
                }

                """;
        }

        /// <summary>
        /// One value of a person for a field ("Read from a table" → a person): the person from the core's
        /// ready view (DataCatalog.People.Expression: who started, who acts, the manager of who started, the
        /// person chosen in a field) and what of them (Name, Email, Position, Department; other columns are
        /// read from the User table by Id). No query to write: the core keeps what "the person" means.
        /// </summary>
        public static string PersonValue(ProcessClassNames names, string who, Guid fieldId, string fieldLabel, DataColumnInfo column, string clr, bool refresh)
        {
            if (column.Name == DataCatalog.People.Itself)
                return PersonPiece(names, who, fieldId, fieldLabel);
            var reference = clr == "Reference";
            var value = column.Name switch
            {
                "Name" => "person?.Name",
                "Email" => "person?.Email",
                "Position" => reference ? "person?.PositionId is Guid id ? new Reference(id, person.PositionName ?? \"\") : null" : "person?.PositionName",
                "Department" => reference ? "person?.DepartmentId is Guid id ? new Reference(id, person.DepartmentName ?? \"\") : null" : "person?.DepartmentName",
                _ => $"person is null ? null : request.Context.Query<User>().Where(r => r.Id == person.Id).Select(r => ({clr}?)r.{column.Name}).FirstOrDefault()"
            };
            return $$"""
                using App.Sdk;
                using App.Sdk.Tables;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                        /// <summary>
                        /// "{{fieldLabel}}" {{WhenWritten(refresh)}}: the {{column.Name}} of {{DataCatalog.People.Describe(who)}}.
                        /// {{Yours}}
                        /// </summary>
                        [FieldDefault("{{fieldId}}"{{(refresh ? ", Refresh = true" : "")}})] // the field's Id: "{{fieldLabel}}"
                        public {{clr}}? {{names.FileName}}Value(PageRequest<{{names.FormName}}> request)
                        {
                            var person = {{DataCatalog.People.Expression(who)}};
                            return {{value}};
                        }
                    }
                }

                """;
        }

        /// <summary>
        /// A person piece's value (the Add list's Started by / Acting person, owner's request 2026-12-02; PersonValue with the
        /// column DataCatalog.People.Itself): the person as a Reference - their name shown, their Id kept, so the field is written
        /// to a column that points to User as a Dropdown of people is. Started by (Initiator): written once, where the field is
        /// read-only and still empty - the start - so every step shows the same person. Acting person (Actor): written again on
        /// every step (Refresh); while the step is open the page shows whoever opens it, and what its action saves is who took
        /// it. A timer, a schedule or sub-processes act too and are no person (their Id is not a User's): the organization finds
        /// nobody, the answer is null and the field keeps the person it had - never an Id a User column would refuse.
        /// </summary>
        public static string PersonPiece(ProcessClassNames names, string who, Guid fieldId, string fieldLabel)
        {
            var actor = who == DataCatalog.People.Actor;
            // Lines of the summary (at the class member's "///") and of the body (at the method's statements), as written.
            var summary = actor
                ? $"\"{fieldLabel}\": the person acting on the step - their name shows on the page, their Id is kept in the form. Written"
                    + "\n        /// again on every step: while the step is open the page shows whoever opens it; its action saves who took it."
                : $"\"{fieldLabel}\": the person who started the process - their name shows on the page, their Id is kept in the form."
                    + "\n        /// Written once, at the start (where the field is read-only and still empty): every step shows the same person.";
            var body = actor
                ? "var person = request.Context.Organization.FindPerson(request.Context.Actor.Id); // nobody when a timer, a schedule or sub-processes act"
                    + "\n            return person is null ? null : new Reference(person.Id, person.Name); // nobody: the field keeps the person it had"
                : "var person = request.Context.Initiator;"
                    + "\n            return new Reference(person.Id, person.Name);";
            return $$"""
                using App.Sdk;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                        /// <summary>
                        /// {{summary}}
                        /// {{Yours}}
                        /// </summary>
                        [FieldDefault("{{fieldId}}"{{(actor ? ", Refresh = true" : "")}})] // the field's Id: "{{fieldLabel}}"
                        public Reference? {{names.FileName}}Value(PageRequest<{{names.FormName}}> request)
                        {
                            {{body}}
                        }
                    }
                }

                """;
        }

        /// <summary>The line the page designer adds above when one more field is saved into the same row.</summary>
        public const string SaveMarker = "// bpm:fields";

        /// <summary>
        /// The file in Saves/ a "Write to a table" goes to (its method has the same name): one per table, action and row -
        /// Save&lt;Table&gt;On&lt;Action&gt; (a new row), Update&lt;Table&gt;On&lt;Action&gt; (the row the field reads),
        /// Update&lt;Table&gt;OfProcessOn&lt;Action&gt; (this process's row). The action's name as it always was (not cut
        /// like a field's code): a file written before is found again, and the next field goes into it.
        /// </summary>
        public static string SaveFile(string table, string actionName, bool updateReadRow, bool updateProcessRow)
        {
            var action = CodeNames.Identifier(actionName, "Field");
            return updateProcessRow ? "Update" + table + "OfProcessOn" + action : (updateReadRow ? "Update" : "Save") + table + "On" + action;
        }

        /// <summary>
        /// The column of a process table that holds the process a row belongs to: its relation to the product table
        /// WorkflowInstance ([References(typeof(App.Sdk.Tables.WorkflowInstance))], the first one); null: it has none. A new
        /// row is linked to its process through it (SaveNew), and "This process's row" is found by it (SaveProcessRow).
        /// </summary>
        public static DataReference? InstanceReference(DataModelInfo model) =>
            model.References.FirstOrDefault(r => r.Target == typeof(App.Sdk.Tables.WorkflowInstance));

        /// <summary>
        /// Why "This process's row" cannot be written to the table, saying what to add (the property line "Edit table…" writes
        /// for a Reference to WorkflowInstance); null: it can. The page designer refuses with it and shows it on the choice.
        /// </summary>
        public static string? ProcessRowProblem(DataModelInfo model)
        {
            if (InstanceReference(model) is not null)
                return null;
            var instance = typeof(App.Sdk.Tables.WorkflowInstance);
            var line = TableCode.Property(new TableColumnRequest(instance.Name + "Id", "Reference", false, null, instance.Name), _ => instance.FullName!);
            return Text.Of("pageDesigner.noProcessColumn", new { table = model.Type.Name, target = instance.Name, line });
        }

        /// <summary>
        /// "Write to a table" on an action: a new row of the process's table (linked to the request when
        /// the table has a reference to WorkflowInstance) with the fields written to it. One file per table
        /// and action; the next field goes in as one more line (SaveLine) above the marker.
        /// </summary>
        public static string SaveNew(ProcessClassNames names, DataModelInfo model, Guid actionId, string actionName, string firstLine)
        {
            var request = InstanceReference(model);
            var mapped = firstLine.Split(' ')[0];
            // The new row: linked to this process, the field's value, a reminder for each required column
            // nothing fills yet (it cannot be left empty), then the marker the next field goes above.
            var lines = new List<string>();
            if (request is not null && request.Property.Name != mapped)
                lines.Add($"{request.Property.Name} = request.Context.InstanceId, // this process");
            lines.Add(firstLine);
            lines.AddRange(model.Schema
                .Where(c => !c.IsNullable && c.Name != mapped && c.Name != request?.Property.Name)
                .Select(c => $"// {c.Name} = ...,  (required)"));
            lines.Add(SaveMarker);
            var body = string.Join(Environment.NewLine, lines.Select(l => new string(' ', 16) + l));
            return $$"""
                using App.Sdk;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                        /// <summary>
                        /// On "{{actionName}}": adds a {{model.Type.Name}} row with the fields written to it. {{NextField}}
                        /// {{Yours}}
                        /// </summary>
                        [Action("{{actionId}}")] // the action's Id: "{{actionName}}"
                        public ActionResult {{names.FileName}}(ActionRequest<{{names.FormName}}> request)
                        {
                            request.Context.Data.Set<{{model.Type.Name}}>().Add(new {{model.Type.Name}}
                            {
                {{body}}
                            });
                            return ActionResult.Continue();
                        }
                    }
                }

                """;
        }

        /// <summary>
        /// "Write to a table" into the row that was read: on the action, the same row (found as the read
        /// finds it) gets the field's value. One file per table and action, one more line per field.
        /// </summary>
        public static string SaveUpdate(ProcessClassNames names, DataTableInfo table, Guid actionId, string actionName,
            string? filterColumn, string? filterBy, string firstLine)
        {
            var (setup, where) = Filter(filterColumn, filterBy);
            return $$"""
                using App.Sdk;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                        /// <summary>
                        /// On "{{actionName}}": writes the fields to the {{table.Name}} row the page reads. {{NextField}}
                        /// {{Yours}}
                        /// </summary>
                        [Action("{{actionId}}")] // the action's Id: "{{actionName}}"
                        public ActionResult {{names.FileName}}(ActionRequest<{{names.FormName}}> request)
                        {
                            {{setup}}var id = {{table.Query}}{{where}}
                                .Select(r => r.Id)
                                .FirstOrDefault();
                            var row = request.Context.Data.Set<{{table.Name}}>().Find(id);
                            if (row is null)
                                return ActionResult.Continue();
                            {{firstLine}}
                            {{SaveMarker}}
                            request.Context.Data.Set<{{table.Name}}>().Update(row);
                            return ActionResult.Continue();
                        }
                    }
                }

                """;
        }

        /// <summary>
        /// "Write to a table" into this process's row: on the action, the row of the table whose instance column (its
        /// reference to WorkflowInstance, InstanceReference) is this process gets the field's value - nothing when the process
        /// has not written one yet. One file per table and action, one more line per field. What is written, and on which
        /// action, is the process developer's: the product only writes this starting code (user decision 2026-11-28).
        /// </summary>
        public static string SaveProcessRow(ProcessClassNames names, DataTableInfo table, DataReference instance, Guid actionId, string actionName,
            string firstLine) =>
            $$"""
                using App.Sdk;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                        /// <summary>
                        /// On "{{actionName}}": writes the fields to this process's {{table.Name}} row (found by {{instance.Property.Name}}). {{NextField}}
                        /// {{Yours}}
                        /// </summary>
                        [Action("{{actionId}}")] // the action's Id: "{{actionName}}"
                        public ActionResult {{names.FileName}}(ActionRequest<{{names.FormName}}> request)
                        {
                            var process = request.Context.InstanceId;
                            var id = {{table.Query}}
                                .Where(r => r.{{instance.Property.Name}} == process)
                                .Select(r => r.Id)
                                .FirstOrDefault(); // the first, if it wrote more than one
                            var row = request.Context.Data.Set<{{table.Name}}>().Find(id);
                            if (row is null)
                                return ActionResult.Continue(); // this process has not written its row yet
                            {{firstLine}}
                            {{SaveMarker}}
                            request.Context.Data.Set<{{table.Name}}>().Update(row);
                            return ActionResult.Continue();
                        }
                    }
                }

                """;

        /// <summary>
        /// The file in Saves/ - and the static class in it - that opens and saves this process's row of a table (owner's
        /// decision 2026-12-01): one per table, &lt;Table&gt;Record (Record).
        /// </summary>
        public static string RecordFile(string table) => table + RecordSuffix;

        private const string RecordSuffix = "Record";

        /// <summary>
        /// The table whose record file (Record) a Saves/ file is - by its name without ".cs" and its lines: "LeaveRecord" holding the
        /// static class LeaveRecord and its Save, either shape; null: another file (an action's code, a row written on one action).
        /// </summary>
        public static string? RecordTableOf(string name, IEnumerable<string> lines)
        {
            if (!name.EndsWith(RecordSuffix, StringComparison.Ordinal) || name.Length == RecordSuffix.Length)
                return null;
            var text = lines.ToList();
            return text.Any(l => l.Contains($"static class {name}", StringComparison.Ordinal)) && text.Any(l => l.Contains(" Save(IFlowContext ", StringComparison.Ordinal))
                ? name[..^RecordSuffix.Length]
                : null;
        }

        /// <summary>
        /// "Write to a table" → "This process's row" (owner's decisions 2026-12-01; made plain the same day: "a lazy developer must
        /// understand it too"): the shared part of writing the process's one row of a table, in one place - the static class
        /// &lt;Table&gt;Record (RecordFile) with Open (the row whose Id is the process's Id, so no column holds the process, as last
        /// saved, or a new one; a table with a reference to WorkflowInstance gets it on the new row too) and Save (updated when it
        /// is saved already; added when it is new - then every required column must have a value: one check per NOT NULL column
        /// answers NotSaved("X must be filled."), the StepResult the step's block returns, so the person sees the sentence and
        /// nothing is saved; null when saved). The word the SDK refuses with stays inside the record file, in NotSaved. What each
        /// step writes is in that step's Post-work (PostWorkBlock), not here. written: the columns a field or a ready value is
        /// written to already - every other required column has a reminder (RecordReminder) above its check, which goes when one is.
        /// One row per press of a button (owner's decision 2026-12-02): Open keeps the row it opened by the call's context.Data -
        /// one per engine call, gone with it (OpenedMember) - so the action's own code and the step's Post-work set the same row
        /// and the Post-work's Save, after everything ran, is the one that checks it; nothing outlives the press or reaches
        /// another process (another call has another context.Data). No SDK change.
        /// The rest is the developer's: the product never copies by itself - this visible code, called from the Post-work, does.
        /// </summary>
        public static string Record(ProcessClassNames names, DataModelInfo model, IReadOnlyCollection<string> written)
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
            return $$"""
                using App.Sdk;
                {{RecordUsing}}

                namespace {{names.Namespace}}
                {
                    /// <summary>
                    /// This process's {{table}} row: the row whose Id is the process's Id. A step's Post-work (Steps/On&lt;Step&gt;Exit.cs)
                    /// opens it, sets the fields chosen for that step and saves it - the page designer writes those lines; an action's own
                    /// code opens the same row and sets what its button changes. Written by the page designer; yours to change.
                    /// </summary>
                    public static class {{record}}
                    {
                        {{Members(OpenSummary)}}
                        public static {{table}} Open(IFlowContext context) =>
                            {{OpenedCall("context")}}
                                context.Data.Set<{{table}}>().Find(context.InstanceId) ?? new {{table}} { Id = context.InstanceId{{link}} });

                        {{Members(OpenedMember(table))}}

                        {{Members(SaveSummary)}}
                        public static StepResult? Save(IFlowContext context, {{table}} {{row}})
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

                        {{Members(NotSavedMember)}}
                    }
                }

                """;

            // Lines at a member's indentation in the class (the first one's is the template's).
            static string Members(IReadOnlyList<string> lines) => string.Join(Environment.NewLine + new string(' ', 8), lines);
        }

        /// <summary>
        /// The summary above a record file's Save (Record), line by line: Save answers null, or the answer the step returns when a
        /// new row cannot be saved. A record file of the first shape gets it in place of its own (RecordCode.Upgrade).
        /// </summary>
        public static readonly IReadOnlyList<string> SaveSummary =
        [
            "/// <summary>",
            "/// Saves the row and answers null. A new row is saved only with every required column filled: when one is",
            "/// empty, Save answers why and the step returns that answer - the person sees the sentence on the page and",
            "/// nothing is saved.",
            "/// </summary>"
        ];

        /// <summary>
        /// What the summary above Save said in the first shape (2026-12-01, before the code was made plain: Save answered the
        /// sentence) and no longer says: a summary with these words is the designer's of then, replaced when the file is brought
        /// to the present shape (RecordCode.Upgrade); any other is the developer's and stays.
        /// </summary>
        public const string FirstSaveSummaryWords = "Answers why it cannot be saved";

        /// <summary>The using a record file's row of a press needs (ConditionalWeakTable; Record, RecordCode.Share).</summary>
        public const string RecordUsing = "using System.Runtime.CompilerServices;";

        /// <summary>
        /// The summary above a record file's Open (Record), line by line: a press of a button opens the row once. A record file
        /// written before 2026-12-02 gets it in place of the designer's summary of then (FirstOpenSummaryWords; RecordCode.Share).
        /// </summary>
        public static readonly IReadOnlyList<string> OpenSummary =
        [
            "/// <summary>",
            "/// Opens the row: as it was last saved, or a new one while this process has none. A press of a button opens it once:",
            "/// the action's code and the step's Post-work get the same row, so what the action sets is saved with the step's fields.",
            "/// </summary>"
        ];

        /// <summary>
        /// Words of every summary the designer wrote above Open before the row was shared within a press: such a summary is
        /// replaced by OpenSummary when the file is brought to share it (RecordCode.Share); any other is the developer's and stays.
        /// </summary>
        public const string FirstOpenSummaryWords = "while this process has none";

        /// <summary>The name of the record file's field that keeps the row each press opened (OpenedMember).</summary>
        public const string OpenedField = "Opened";

        /// <summary>The start of Open's expression (Record): the row this press opened, by the call's context.Data - else what follows.</summary>
        public static string OpenedCall(string context) => $"{OpenedField}.GetValue({context}.Data, _ =>";

        /// <summary>
        /// The record file's member after Open (Record), with its comment: the row each press opened, kept by the call's
        /// context.Data - one object per engine call, which its [Action]s, its [StepExit] and its paths all get - and so gone with
        /// the call; another call (the next press, another process, a page rule, a command) has another and reads the row again.
        /// </summary>
        public static IReadOnlyList<string> OpenedMember(string table) =>
        [
            "// The row each press of a button opened (a press has one context.Data), forgotten when the press ends.",
            $"private static readonly ConditionalWeakTable<IProcessData, {table}> {OpenedField} = new();"
        ];

        /// <summary>
        /// Whether a record file (its lines) shares its row within a press (OpenedMember) - written so since 2026-12-02; an
        /// earlier one is brought to it by RecordCode.Share (IProcessCodeWriter.UpgradeRecord).
        /// </summary>
        public static bool SharesTheRow(IEnumerable<string> recordLines) => recordLines.Any(l => SharedRow().IsMatch(l));

        /// <summary>
        /// Whether a record file (its lines) is of the present shape: its Save answers a StepResult (not SavesASentence) and it
        /// shares its row within a press (SharesTheRow). Otherwise IProcessCodeWriter.UpgradeRecord brings it there.
        /// </summary>
        public static bool IsPresentRecord(IReadOnlyCollection<string> recordLines) => !SavesASentence(recordLines) && SharesTheRow(recordLines);

        /// <summary>The name of the record file's one member that refuses (NotSavedMember): every check answers through it.</summary>
        public const string NotSavedMethod = "NotSaved";

        /// <summary>
        /// The record file's last member (Record), with its comment: the one line that says the SDK's word for a refusal. A record
        /// file of the first shape gets it after its Save (RecordCode.Upgrade).
        /// </summary>
        public static readonly IReadOnlyList<string> NotSavedMember =
        [
            "// Why the row is not saved: the person sees this sentence on the page, and nothing is saved.",
            $"private static StepResult {NotSavedMethod}(string sentence) => StepResult.Reject(sentence);"
        ];

        /// <summary>
        /// The reminder a record file (Record) has above the check of a NOT NULL column no field is written to yet; it goes when a
        /// field is written to the column on a step.
        /// </summary>
        public static string RecordReminder(string column) =>
            $"// {column}: no field is written to it yet - set it in the Post-work of the step that makes the row.";

        /// <summary>
        /// The check Save makes on a new row for a required column of the model (Record) - also the line added to a record file
        /// written before the column was written on any step (owner's rule 2026-12-01: a required column bound later gets its
        /// check; IProcessCodeWriter.AddRecordCheck): "if (leave.EmployeeId == default) return NotSaved("Employee must be
        /// filled.");". row: the name Save gives the row. savesASentence: the record file is of the first shape - its Save answers
        /// the sentence itself ("return "Employee must be filled.";"). Null: the column gets no check - it allows NULL, it is a
        /// yes/no or an enum, it holds the process (Open fills it) or it is a time the product fills.
        /// </summary>
        public static string? RequiredCheck(DataModelInfo model, string column, string row, bool savesASentence = false) =>
            Checked(model).FirstOrDefault(c => c.Name == column) is { } stored ? RequiredCheck(row, stored, savesASentence) : null;

        // The NOT NULL columns Save checks on a new row (Record): not the reference to the process (Open fills it), nor the times
        // the product fills.
        private static IEnumerable<DataColumn> Checked(DataModelInfo model)
        {
            var instance = InstanceReference(model);
            return model.Schema.Where(c => !c.IsNullable && c.Name != instance?.Property.Name && c.Name is not ("CreatedAt" or "UpdatedAt"));
        }

        private static string? RequiredCheck(string row, DataColumn column, bool savesASentence = false) =>
            RequiredCheck(column.Name, column.Type, row, savesASentence);

        /// <summary>
        /// A new row's check of one required column of this name and C# type (without Nullable&lt;&gt;; Record): text must not be
        /// empty, a moment, an Id or a number not its default (what an empty field leaves). A yes/no's false and an enum's first
        /// name are values: no check (null). Also the check "Edit table" writes, renames or takes out (a column made required,
        /// renamed, made optional or removed). number: a rows file's (Rows) - its NotSaved names the grid row too.
        /// </summary>
        public static string? RequiredCheck(string column, Type type, string row, bool savesASentence = false, string? number = null)
        {
            var reference = type == typeof(Guid);
            var words = $"\"{Words(column, reference)} must be filled.\"";
            var sentence = savesASentence ? $"return {words};" : number is null ? $"return {NotSavedMethod}({words});" : $"return {NotSavedMethod}({number}, {words});";
            if (type == typeof(string))
                return $"if (string.IsNullOrEmpty({row}.{column})) {sentence}";
            return type == typeof(Guid) || type == typeof(DateTime) || type == typeof(int) || type == typeof(long)
                || type == typeof(decimal) || type == typeof(double)
                ? $"if ({row}.{column} == default) {sentence}"
                : null;
        }

        /// <summary>
        /// Whether Save checks a column of the model on a new row (Record): a NOT NULL one that is not the reference to the process
        /// (Open fills it) nor a time the product fills. nullable: the column's, as it is or will be ("Edit table").
        /// </summary>
        public static bool IsChecked(DataModelInfo model, string column, bool nullable) =>
            !nullable && column != InstanceReference(model)?.Property.Name && column is not ("CreatedAt" or "UpdatedAt");

        /// <summary>A column's name as a field's label: "LeaveStartDate" -> "Leave start date" (the record process's fields, 2026-12-06).</summary>
        public static string Label(string column) => Words(column, false);

        // A column's name as words for a person: "LeaveStartDate" -> "Leave start date"; an Id column without its "Id" ("LeaveTypeId"
        // -> "Leave type").
        private static string Words(string column, bool reference)
        {
            var name = reference && column.Length > 2 && column.EndsWith("Id", StringComparison.Ordinal) ? column[..^2] : column;
            var words = WordStart().Split(name).Where(w => w.Length > 0).ToList();
            return string.Join(" ", words.Select((w, i) => i == 0 || (w.Length > 1 && w.All(char.IsUpper)) ? w : w.ToLowerInvariant()));
        }

        /// <summary>The start of the line in a step's Post-work that a field written to a table on that step goes above (PostWorkMarker).</summary>
        public const string PostWorkMarkerStart = "// bpm:fields ";

        /// <summary>
        /// The line in a step's Post-work above which the page designer adds a field written to the table on that step (one per
        /// table in the step's code; not the "// bpm:fields" line of a Saves/ file, SaveMarker).
        /// </summary>
        public static string PostWorkMarker(string table) => PostWorkMarkerStart + table;

        /// <summary>The table a Post-work marker line (trimmed) names; null: the line is not one.</summary>
        public static string? PostWorkTable(string line) =>
            line.StartsWith(PostWorkMarkerStart, StringComparison.Ordinal) && line[PostWorkMarkerStart.Length..] is var table
                && table.Length > 0 && table.All(c => char.IsLetterOrDigit(c) || c == '_') && !char.IsDigit(table[0])
                ? table
                : null;

        /// <summary>
        /// The name a step's Post-work gives this process's row of a table: the table's name with a small first letter (leave);
        /// with "Row" after it when that is a C# keyword or a name the code around it already has (eventRow, requestRow).
        /// </summary>
        public static string RowVariable(string table)
        {
            var name = char.ToLowerInvariant(table[0]) + table[1..];
            return Keywords.Contains(name) || name is "request" or "context" or "rows" ? name + "Row" : name;
        }

        /// <summary>The first line of a table's block in a step's Post-work (PostWorkBlock): what the block does, in plain words.</summary>
        public static string PostWorkComment(string table) => $"// Saves this step's fields to the {table} table (Saves/{RecordFile(table)}.cs).";

        /// <summary>The line of a table's block in a step's Post-work (PostWorkBlock) that opens this process's row.</summary>
        public static string OpenLine(string table, string row) => $"var {row} = {RecordFile(table)}.Open(request.Context);";

        /// <summary>
        /// The line that opened the row in the blocks the designer wrote first (2026-12-01, before the block was made plain): still
        /// read - any declaration of &lt;Table&gt;Record.Open is - and taken out with its block while it is as written.
        /// </summary>
        public static string FirstOpenLine(string table, string row) => OpenLine(table, row) + $" // this process's {table} row (Saves/{RecordFile(table)}.cs)";

        /// <summary>The name a block's save line gives Save's answer (SaveLines): notSaved, notSaved2... when the method has it already.</summary>
        public const string NotSavedName = "notSaved";

        /// <summary>
        /// The last line(s) of a table's block in a step's Post-work (PostWorkBlock): the row saved; when it cannot be (a new row
        /// with a required column empty) the step returns Save's answer and the person sees its sentence. savesASentence: the
        /// table's record file is of the first shape (SavesASentence: its Save answers the sentence) - then the two lines written
        /// for it then, so the block and the record compile together. notSaved: the answer's name, one the method has no other
        /// use of (StepCode).
        /// </summary>
        public static IReadOnlyList<string> SaveLines(string table, string row, bool savesASentence = false, string notSaved = NotSavedName) =>
            savesASentence
                ? [$"if ({RecordFile(table)}.Save(request.Context, {row}) is string {row}Problem)", $"    return StepResult.Reject({row}Problem);"]
                : [$"if ({RecordFile(table)}.Save(request.Context, {row}) is StepResult {notSaved}) return {notSaved};"];

        /// <summary>
        /// The line an action's own code saves this process's row of a table with (the Flow designer's skeleton, FlowCode.Action, on
        /// a step whose Post-work does not save the row): when it cannot be saved the action is refused with Save's sentence - the
        /// person sees it and nothing is saved. savesASentence: the table's record file is of the first shape (SavesASentence: its
        /// Save answers the sentence itself).
        /// </summary>
        public static string ActionSaveLine(string table, string row, bool savesASentence = false) =>
            savesASentence
                ? $"if ({RecordFile(table)}.Save(request.Context, {row}) is string {NotSavedName}) return ActionResult.Reject({NotSavedName});"
                : $"if ({RecordFile(table)}.Save(request.Context, {row}) is StepResult {NotSavedName}) return ActionResult.Reject({NotSavedName}.Message!);";

        /// <summary>
        /// The line an action's own code has in place of its save (ActionSaveLine) where the step's Post-work saves the row (its
        /// block for the table, PostWorkBlock): the two share the row in one press (Record), and the Post-work saves it after the
        /// action's code, with the step's fields - the "must be filled" checks run then, once. postWork: the Post-work's file
        /// from the process's folder ("Steps/OnStartExit.cs").
        /// </summary>
        public static string PostWorkSaves(string table, string postWork) =>
            $"// The step's Post-work ({postWork}) saves the {table} row after this code, with the step's fields.";

        /// <summary>Whether a line (trimmed) is a block's save line (SaveLines, the present shape) of the table's row, whatever its answer's name.</summary>
        public static bool IsSaveLine(string line, string table, string row) =>
            SaveRowLine().Match(line) is { Success: true } match && match.Groups["record"].Value == RecordFile(table) && match.Groups["row"].Value == row;

        /// <summary>
        /// Whether a record file (Saves/&lt;Table&gt;Record.cs, its lines) is of the first shape the designer wrote (2026-12-01, before
        /// it was made plain): its Save answers the sentence (string?) and a step's block refuses with it. A block written for such
        /// a record keeps that way of saving (SaveLines savesASentence), so the two compile together.
        /// </summary>
        public static bool SavesASentence(IEnumerable<string> recordLines) => recordLines.Any(l => SentenceSave().IsMatch(l));

        /// <summary>
        /// What a step's Post-work holds for one table of this process's row (owner's decision 2026-12-01: each step writes only
        /// the fields chosen for it): what it does (PostWorkComment), the row opened (OpenLine), one line per field written on this
        /// step (PostWorkLine), the table's marker the next field goes above (PostWorkMarker), the row saved (SaveLines - when it
        /// cannot be, the step returns Save's answer). Lines without indentation (an inner one has its own four spaces). opened
        /// (2026-12-05): the block opens the record chosen in that Dropdown (OpenedBy.OpenLine) and, after the save, sets the Dropdown
        /// to the record saved (OpenedBy.ChosenLine) - a new one too.
        /// </summary>
        public static IReadOnlyList<string> PostWorkBlock(string table, string row, IReadOnlyList<string> lines, bool savesASentence = false,
            string notSaved = NotSavedName, OpenedBy? opened = null) =>
            [PostWorkComment(table), opened is null ? OpenLine(table, row) : opened.OpenLine(table, row), .. lines, PostWorkMarker(table),
                .. SaveLines(table, row, savesASentence, notSaved), .. (opened is null ? Array.Empty<string>() : new[] { opened.ChosenLine(row) })];

        /// <summary>
        /// A field's line in a step's Post-work (PostWorkBlock): the column gets the field's value - a column that allows NULL
        /// as it is (empty: NULL); a NOT NULL one keeps its stored value when the field is empty (a new row is refused by the
        /// record's Save instead of storing it empty). Type fitting is SaveLine's (a cast, a record's Id).
        /// </summary>
        public static string PostWorkLine(string fieldCode, string fieldType, PropertyInfo column, string row) =>
            SaveLine(fieldCode, fieldType, column, update: true, row: row);

        /// <summary>
        /// A field's line in a step's Post-work for a column of this name, C# type (without Nullable&lt;&gt;) and NULL - as it is,
        /// or as "Edit table" makes it (a line still as written follows a column made required, optional or a decimal).
        /// </summary>
        public static string PostWorkLine(string fieldCode, string fieldType, string column, Type columnType, bool nullable, string row) =>
            SaveLine(fieldCode, fieldType, column, columnType, nullable, update: true, row: row);

        /// <summary>
        /// The column and the field of a line of a table's block in a step's Post-work, as the designer writes it (PostWorkLine,
        /// "leave.Column = request.Form.Field ...;" with the block's row); null: another line - the developer's. The binding lives
        /// in the code only (no column holds it): the designer shows what the code says.
        /// </summary>
        public static (string Column, string Field)? BindingOf(string line, string row) =>
            SetLine().Match(line) is { Success: true } match && match.Groups["row"].Value == row
                ? (match.Groups["column"].Value, match.Groups["field"].Value)
                : null;

        /// <summary>
        /// A ready value's line in a step's block (owner's decision 2026-12-01; ReadyValues): the column gets the person who started
        /// or now, without a field - "leave.EmployeeId = request.Context.Initiator.Id;", "leave.SentAt = request.Context.UtcNow;".
        /// </summary>
        public static string ValueLine(string column, string value, string row) => $"{row}.{column} = {ReadyValues.Expression(value)};";

        /// <summary>
        /// The column and the ready value of a line of a table's block in a step's Post-work, as the designer writes it (ValueLine,
        /// with the block's row); null: another line - a field's (BindingOf) or the developer's.
        /// </summary>
        public static (string Column, string Value)? ValueOf(string line, string row) =>
            ValueSetLine().Match(line) is { Success: true } match && match.Groups["row"].Value == row
                && ReadyValues.Of(match.Groups["value"].Value) is string value
                ? (match.Groups["column"].Value, value)
                : null;

        /// <summary>
        /// Whether a line (trimmed) of a Saves/ file is one the designer wrote for the field and is still as it wrote it: a row's
        /// value (this process's row's on an action, the read row's), or a new row's value. When the field is deleted such lines
        /// go with it; any other line naming it is the developer's to change. (A step's Post-work: BindingOf, in its blocks.)
        /// </summary>
        public static bool IsFieldLine(string line, string fieldCode) =>
            (SetLine().Match(line) is { Success: true } set && set.Groups["field"].Value == fieldCode)
            || (NewRowLine().Match(line) is { Success: true } added && added.Groups["field"].Value == fieldCode);

        /// <summary>
        /// A Dropdown's choices (Picker) without the line that fills a deleted field, as Picker writes it -
        /// ".Fill(f => f.Field, r.Column)" on a line of its own; the last one's ");" closing the expression moves up to the line
        /// above. Null: no such line, or the line above the last one is not one the expression ends on as written (a comment
        /// on it) - the developer's to change then (the code stops compiling there).
        /// </summary>
        public static string? WithoutFill(string text, string fieldCode)
        {
            var lines = Regex.Split(text, @"(?<=\n)").ToList(); // each with its line end
            var changed = false;
            for (var i = lines.Count - 1; i >= 0; i--)
            {
                if (FillLine().Match(lines[i].Trim()) is not { Success: true } fill || fill.Groups["field"].Value != fieldCode)
                    continue;
                if (fill.Groups["end"].Success)
                {
                    var above = i > 0 ? lines[i - 1] : string.Empty;
                    var body = above.TrimEnd('\r', '\n');
                    if (!body.TrimEnd().EndsWith(')') || body.Contains("//", StringComparison.Ordinal))
                        continue;
                    lines[i - 1] = body.TrimEnd() + ");" + above[body.Length..];
                }
                lines.RemoveAt(i);
                changed = true;
            }
            return changed ? string.Concat(lines) : null;
        }

        [GeneratedRegex(@"^\.Fill\(f => f\.(?<field>\w+), r\.\w+\)(?<end>\);)?$")]
        private static partial Regex FillLine();

        [GeneratedRegex(@"^(?<row>\w+)\.(?<column>\w+) = (?:\(\w+\?\))?(?:request\.Form|form)\.(?<field>\w+)(?:\?\.Id)?(?: \?\? \k<row>\.\k<column>)?;$")]
        private static partial Regex SetLine();

        [GeneratedRegex(@"^(?<column>\w+) = (?:\(\w+\?\))?request\.Form\.(?<field>\w+)(?:\?\.Id)?(?: \?\? (?:default|""""))?,$")]
        private static partial Regex NewRowLine();

        [GeneratedRegex(@"^(?<row>\w+)\.(?<column>\w+) = (?<value>request\.Context\.[\w.]+);$")]
        private static partial Regex ValueSetLine();

        [GeneratedRegex(@"^if \((?<record>\w+)\.Save\(request\.Context, (?<row>\w+)\) is StepResult (?<name>\w+)\) return \k<name>;$")]
        private static partial Regex SaveRowLine();

        [GeneratedRegex(@"\bstatic\s+string\??\s+Save\s*\(")]
        private static partial Regex SentenceSave();

        [GeneratedRegex(@"\bConditionalWeakTable\s*<\s*(?:App\.Sdk\.)?IProcessData\s*,")]
        private static partial Regex SharedRow();

        [GeneratedRegex(@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
        private static partial Regex WordStart();

        // C#'s reserved words: a row named after a table must not be one (RowVariable).
        private static readonly HashSet<string> Keywords =
        [
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
            "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
            "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long",
            "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
            "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch",
            "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void",
            "volatile", "while"
        ];

        /// <summary>
        /// The line that saves a field into a column: "Days = request.Form.Days ?? default," (new row) or
        /// "row.Days = request.Form.Days ?? row.Days;" (update; row: the row's name in the code). A record-picking field gives its
        /// Id; a number is cast to the column's type; a column that allows no NULL gets a fallback. form: how the code names the
        /// form ("request.Form" in an [Action] or a step's code).
        /// </summary>
        public static string SaveLine(string fieldCode, string fieldType, PropertyInfo column, bool update, string form = "request.Form", string row = "row") =>
            SaveLine(fieldCode, fieldType, column.Name, Nullable.GetUnderlyingType(column.PropertyType) ?? column.PropertyType,
                DataModels.Column(column).IsNullable, update, form, row);

        private static string SaveLine(string fieldCode, string fieldType, string column, Type type, bool nullable, bool update, string form = "request.Form",
            string row = "row")
        {
            var reference = fieldType == FieldDataTypes.Reference;
            var source = reference ? $"{form}.{fieldCode}?.Id" : $"{form}.{fieldCode}";
            var sourceClr = reference ? "Guid" : FieldDataTypes.ClrType(fieldType);
            var columnClr = ClrName(type);
            var cast = type != typeof(string) && columnClr != sourceClr ? $"({columnClr}?)" : "";
            var fallback = update ? $"{row}.{column}" : type == typeof(string) ? "\"\"" : "default";
            var value = nullable ? $"{cast}{source}" : $"{cast}{source} ?? {fallback}";
            return update ? $"{row}.{column} = {value};" : $"{column} = {value},";
        }

        /// <summary>
        /// The column of a line of a Saves/ file the designer writes for a field on one action (SaveLine; IsFieldLine) - an existing
        /// row's ("row.Column = request.Form.Field ...;", Row its name) or a new row's ("Column = request.Form.Field ...,", Row
        /// null) - and the field; null: another line.
        /// </summary>
        public static (string? Row, string Column, string Field)? SaveLineOf(string line) =>
            SetLine().Match(line) is { Success: true } set ? (set.Groups["row"].Value, set.Groups["column"].Value, set.Groups["field"].Value)
            : NewRowLine().Match(line) is { Success: true } added ? (null, added.Groups["column"].Value, added.Groups["field"].Value)
            : null;

        // The rows a list or a value reads: those whose filterColumn is the person who started (Initiator),
        // the person acting (Actor), or the record chosen in a record-picking field (its code); else all.
        private static (string Setup, string Where) Filter(string? filterColumn, string? filterBy) =>
            filterColumn is null || filterBy is null ? ("", "") : filterBy switch
            {
                "Initiator" => ("var person = request.Context.Initiator.Id;\n            ", $"\n                .Where(r => r.{filterColumn} == person)"),
                "Actor" => ("var person = request.Context.Actor.Id;\n            ", $"\n                .Where(r => r.{filterColumn} == person)"),
                _ => ($"var chosen = request.Form.{filterBy}?.Id;\n            ", $"\n                .Where(r => r.{filterColumn} == chosen)")
            };

        // A column's C# type as written in code (nullable stripped; the caller adds "?").
        private static string ClrName(Type type) => (Nullable.GetUnderlyingType(type) ?? type) switch
        {
            var t when t == typeof(string) => "string",
            var t when t == typeof(bool) => "bool",
            var t when t == typeof(int) => "int",
            var t when t == typeof(long) => "long",
            var t when t == typeof(decimal) => "decimal",
            var t when t == typeof(double) => "double",
            var t when t == typeof(DateTime) => "DateTime",
            var t => t.Name
        };

        /// <summary>
        /// A file with only a field's read-only value (for a record-picking field made before it existed): the first row not
        /// deleted, or - a person - the person who started.
        /// </summary>
        public static string Value(ProcessClassNames names, DataTableInfo table, Guid fieldId, string fieldLabel, IReadOnlyList<string> textColumns) =>
            $$"""
                using App.Sdk;
                using App.Sdk.Tables;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                {{ValueMethod(names, table, fieldId, fieldLabel, names.FileName, textColumns)}}
                    }
                }

                """;

        // [FieldDefault]: where the field is read-only and empty, one record (FirstOrDefault, not a deleted one), Id and text. A
        // person (the User table) is the person who started the process, never the first one by name (owner, 2026-12-01).
        private static string ValueMethod(ProcessClassNames names, DataTableInfo table, Guid fieldId, string fieldLabel, string methodName, IReadOnlyList<string> textColumns)
        {
            if (DataCatalog.IsPeople(table))
                return $$"""
                        /// <summary>
                        /// "{{fieldLabel}}" {{WhenWritten(false)}}: the person {{DataCatalog.People.Describe(DataCatalog.People.Initiator)}}.
                        /// {{Yours}}
                        /// </summary>
                        [FieldDefault("{{fieldId}}")] // the field's Id: "{{fieldLabel}}"
                        public Reference? {{methodName}}(PageRequest<{{names.FormName}}> request)
                        {
                            var person = {{DataCatalog.People.Expression(DataCatalog.People.Initiator)}};
                            return new Reference(person.Id, person.Name);
                        }
                """.TrimEnd();
            var text = string.Join(" + \" \" + ", textColumns.Select(c => $"r.{c}"));
            var order = string.Join("", textColumns.Select((c, i) => i == 0 ? $".OrderBy(r => r.{c})" : $".ThenBy(r => r.{c})"));
            return $$"""
                        /// <summary>
                        /// "{{fieldLabel}}" {{WhenWritten(false)}}: the first {{table.Name}} row.
                        /// {{Yours}}
                        /// </summary>
                        [FieldDefault("{{fieldId}}")] // the field's Id: "{{fieldLabel}}"
                        public Reference? {{methodName}}(PageRequest<{{names.FormName}}> request)
                        {
                            var row = {{table.Query}}{{NotDeleted(table)}}
                                {{order}} // to take another row, add a .Where(r => ...)
                                .Select(r => new { r.Id, {{string.Join(", ", textColumns.Select(c => $"r.{c}"))}} })
                                .FirstOrDefault();
                            return row is null ? null : new Reference(row.Id, {{text.Replace("r.", "row.")}});
                        }
                """.TrimEnd();
        }

        /// <summary>A list for page.command: the chosen columns (Id first when the table has one), optionally filtered and ordered.</summary>
        public static string List(ProcessClassNames names, DataTableInfo table, string command, IReadOnlyList<string> columns,
            string? orderBy, bool descending, string? filterColumn, string? filterBy, IReadOnlyList<ListRelated>? related = null) =>
            $$"""
                using App.Sdk;
                using App.Sdk.Tables;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                        /// <summary>
                        /// The rows of the page's list "{{command}}", from the {{table.Name}} table.
                        /// {{Yours}}
                        /// </summary>
                        [Command("{{command}}")] // the name the page calls it by: <bpm-list command="{{command}}">
                        public object {{names.FileName}}(CommandRequest<{{names.FormName}}> request)
                {{ListBody(table, columns, orderBy, descending, filterColumn, filterBy, [], related, table.HasDeletedFlag)}}
                    }
                }

                """;

        /// <summary>
        /// A list's method body as List writes it, "{" to "}" on lines of their own, indented for a method of a class in a namespace
        /// block (the "{" 8 spaces in): the chosen columns (Id first when the table has one), the Id columns the related columns are
        /// read by (2026-12-06: the Id stays in the row), each related column - one column of the table an Id column points to, read in
        /// the query (RelatedMember) -, then extras as written - what a row button added to the rows (RowRecord) -, optionally filtered
        /// and ordered. hidesRemoved (2026-12-06; a table with a yes/no IsDeleted, as a Dropdown's choices): the rows removed from use
        /// are left out. "Edit list…" (2026-12-06) writes it again over a body that is still this text (SameCode) with the same table
        /// and extras.
        /// </summary>
        public static string ListBody(DataTableInfo table, IReadOnlyList<string> columns, string? orderBy, bool descending,
            string? filterColumn, string? filterBy, IReadOnlyList<string> extras, IReadOnlyList<ListRelated>? related = null, bool hidesRemoved = false)
        {
            var selected = (table.HasId ? new[] { "Id" } : []).Concat(columns).Concat((related ?? []).Select(r => r.Column)).Distinct().Select(c => $"r.{c}")
                .Concat((related ?? []).Select(RelatedMember))
                .Concat(extras);
            var (setup, filter) = Filter(filterColumn, filterBy);
            var where = (hidesRemoved ? HideRemoved : "") + filter;
            var order = orderBy is null ? "" : $"\n                .{(descending ? "OrderByDescending" : "OrderBy")}(r => r.{orderBy})";
            return $$"""
                        {
                            {{setup}}return {{table.Query}}{{where}}{{order}}
                                .Select(r => new { {{string.Join(", ", selected)}} })
                                .ToList();
                        }
                """;
        }

        /// <summary>
        /// A list's related column (2026-12-06): one column of the table an Id column of the row points to, read in the query by that
        /// Id - "LeaveTypesLeaveType = request.Context.Data.Query&lt;LeaveTypes&gt;().Where(x =&gt; x.Id == r.LeaveTypesId).Select(x =&gt;
        /// x.LeaveType).FirstOrDefault()"; empty (null, 0) when the row points to nothing there.
        /// </summary>
        public static string RelatedMember(ListRelated related) =>
            $"{related.Name} = {related.Target.Query}.Where(x => x.Id == r.{related.Column}).Select(x => x.{related.Shows}).FirstOrDefault()";

        /// <summary>Whether two pieces of code are the same but for white space (a line break, an indentation); a comment counts.</summary>
        public static bool SameCode(string a, string b) => Spaceless(a) == Spaceless(b);

        private static string Spaceless(string code) => string.Concat(code.Where(c => !char.IsWhiteSpace(c)));
    }
}
