using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Application.Features.Processes;
using CleanApp.API.Extensions;

namespace App.Tests.Rules
{
    /// <summary>
    /// The page designer's "Write to a table" → "This process's row" (owner's decision 2026-12-01; docs/processes/writing-to-a-table.md):
    /// the shared part is one file per table, Saves/&lt;Table&gt;Record.cs - a static class of the same name with Open (the row
    /// whose Id is the process's Id, so no column holds the process, as last saved, or a new one; opened once a press - the
    /// action's code and the step's Post-work get the same row, the next press or another process reads it again - and a record
    /// file written before is brought to that in place, 2026-12-02) and Save (updated when saved
    /// already; added when new - then a required column left empty is not saved: Save answers the StepResult the step returns,
    /// "X must be filled." for the person, never stored as 0001-01-01, 0, an empty Guid or ""; a yes/no is never refused; null
    /// when saved). No field's line is in it, and nothing calls it but code the developer sees: what a step writes is in that
    /// step's Post-work, a block per table, plain enough to read at a glance - a comment saying what it does, the row opened, one
    /// line per field written on that step, the table's "// bpm:fields &lt;Table&gt;" line, one line saving the row (the step
    /// returns Save's answer when it is not saved; no "Reject" in the block). A column that allows NULL takes the field's value
    /// as it is; a NOT NULL one keeps its stored value when the field is empty. A required column no field is written to has a
    /// reminder. A record file of the first shape (Save answering the sentence) is told apart, and a block written for it saves
    /// that way. The binding is the code: a block's lines are read back as the designer writes them, and a line changed by hand
    /// is the developer's.
    /// </summary>
    public sealed class RecordCodeTests
    {
        private static DataModelInfo Model(Type owner, string name)
        {
            var problems = new List<string>();
            var model = DataModels.Find(owner, problems).Single(m => m.Type.Name == name);
            Assert.Empty(problems);
            return model;
        }

        private static DataModelInfo Leave => Model(typeof(Records.Leaves.LeavesOwner), "Leave");

        private static System.Reflection.PropertyInfo Column(DataModelInfo model, string name) => model.Columns.Single(c => c.Name == name);

        private static ProcessClassNames Names => new("App.Processes.Leaves", "LeavesProcess", "LeavesFormData", DataCode.RecordFile("Leave"));

        private static List<string> Lines(string text) => text.Split('\n').Select(l => l.Trim()).ToList();

        [Fact]
        public void The_record_opens_the_row_whose_Id_is_the_processs_and_saves_it_in_one_class()
        {
            var text = Lines(DataCode.Record(Names, Leave, ["StartDate"]));

            Assert.Equal("LeaveRecord", DataCode.RecordFile("Leave"));
            Assert.Contains("public static class LeaveRecord", text);
            // Open: the row as last saved, or a new one - its Id the process's, the table's reference to the process filled too -
            // opened once a press (2026-12-02): kept by the call's context.Data, so the action's code and the Post-work share it.
            var open = text.IndexOf("public static Leave Open(IFlowContext context) =>");
            Assert.Equal(new[]
            {
                "Opened.GetValue(context.Data, _ =>",
                "context.Data.Set<Leave>().Find(context.InstanceId) ?? new Leave { Id = context.InstanceId, WorkflowInstanceId = context.InstanceId });",
                "",
                "// The row each press of a button opened (a press has one context.Data), forgotten when the press ends.",
                "private static readonly ConditionalWeakTable<IProcessData, Leave> Opened = new();"
            }, text.Skip(open + 1).Take(5));
            Assert.Contains("using System.Runtime.CompilerServices;", text);
            Assert.True(DataCode.SharesTheRow(text) && DataCode.IsPresentRecord(text));
            // Save: updated when saved already, else checked and added; null when saved, else the answer the step returns.
            Assert.Contains("public static StepResult? Save(IFlowContext context, Leave leave)", text);
            var update = text.IndexOf("rows.Update(leave); // saved before: updated");
            var add = text.IndexOf("rows.Add(leave);");
            var check = text.IndexOf("if (leave.StartDate == default) return NotSaved(\"Start date must be filled.\");");
            Assert.True(text.IndexOf("if (rows.Find(leave.Id) is not null)") < update && update < add, "an existing row is updated, a new one added");
            Assert.True(update < check && check < add, "a new row's required columns are checked before it is added");
            // The SDK's refusal is named once, in plain words, where its sentence goes.
            Assert.Contains("// Why the row is not saved: the person sees this sentence on the page, and nothing is saved.", text);
            Assert.Contains("private static StepResult NotSaved(string sentence) => StepResult.Reject(sentence);", text);
            Assert.Single(text, l => l.Contains("Reject", StringComparison.Ordinal));
            // No field, no form, no binding: what a step writes is in its Post-work.
            Assert.DoesNotContain(text, l => l.Contains("Form", StringComparison.Ordinal));
            Assert.DoesNotContain(text, l => l.StartsWith("[", StringComparison.Ordinal));
            Assert.DoesNotContain(text, l => l.Contains(DataCode.SaveMarker, StringComparison.Ordinal));
            // A record of the present shape is not the first one (whose Save answered the sentence).
            Assert.False(DataCode.SavesASentence(text));
            Assert.True(DataCode.SavesASentence(["        public static string? Save(IFlowContext context, Leave leave)"]));
        }

        [Fact]
        public void A_table_needs_no_column_that_holds_its_process()
        {
            var note = Model(typeof(Records.Notes.NotesOwner), "Note");

            var text = Lines(DataCode.Record(Names with { FileName = DataCode.RecordFile("Note") }, note, []));

            Assert.Contains("context.Data.Set<Note>().Find(context.InstanceId) ?? new Note { Id = context.InstanceId });", text);
            Assert.Contains("public static StepResult? Save(IFlowContext context, Note note)", text);
        }

        [Fact]
        public void A_new_rows_required_column_left_empty_is_refused_naming_it()
        {
            var text = Lines(DataCode.Record(Names, Leave, ["StartDate", "EndDate", "Days", "ApproverId", "Code"]));

            Assert.Contains("if (leave.StartDate == default) return NotSaved(\"Start date must be filled.\");", text);
            Assert.Contains("if (leave.EndDate == default) return NotSaved(\"End date must be filled.\");", text);
            Assert.Contains("if (leave.Days == default) return NotSaved(\"Days must be filled.\");", text);
            // An Id column is named without its "Id"; text must not be empty.
            Assert.Contains("if (leave.ApproverId == default) return NotSaved(\"Approver must be filled.\");", text);
            Assert.Contains("if (string.IsNullOrEmpty(leave.Code)) return NotSaved(\"Code must be filled.\");", text);
            // Not a yes/no (No is a value), a column that allows NULL, the reference to the process (Open fills it), the times
            // the product fills.
            foreach (var column in new[] { "IsAccepted", "Note", "WorkflowInstanceId", "CreatedAt" })
                Assert.DoesNotContain(text, l => l.StartsWith("if (", StringComparison.Ordinal) && l.Contains($"leave.{column})", StringComparison.Ordinal)
                    || l.Contains($"leave.{column} ==", StringComparison.Ordinal));
        }

        [Fact]
        public void A_required_column_no_field_is_written_to_has_a_reminder_above_its_check()
        {
            var text = Lines(DataCode.Record(Names, Leave, ["StartDate"]));

            Assert.DoesNotContain(DataCode.RecordReminder("StartDate"), text);
            foreach (var column in new[] { "EndDate", "Days", "ApproverId", "Code" })
            {
                var reminder = text.IndexOf(DataCode.RecordReminder(column));
                Assert.True(reminder >= 0, column);
                Assert.Contains($"leave.{column}", text[reminder + 1], StringComparison.Ordinal);
            }
            Assert.Contains("the step that makes the row", DataCode.RecordReminder("Days"), StringComparison.Ordinal);
        }

        [Fact]
        public void A_fields_line_keeps_a_required_columns_value_when_the_field_is_empty()
        {
            Assert.Equal("leave.Note = request.Form.CheckNote;", DataCode.PostWorkLine("CheckNote", FieldDataTypes.Text, Column(Leave, "Note"), "leave"));
            Assert.Equal("leave.StartDate = request.Form.Start ?? leave.StartDate;", DataCode.PostWorkLine("Start", FieldDataTypes.Date, Column(Leave, "StartDate"), "leave"));
            // A record-picking field gives its record's Id; a number is cast to the column's type; an empty checkbox keeps it.
            Assert.Equal("leave.ApproverId = request.Form.Approver?.Id ?? leave.ApproverId;",
                DataCode.PostWorkLine("Approver", FieldDataTypes.Reference, Column(Leave, "ApproverId"), "leave"));
            Assert.Equal("leave.Days = (int?)request.Form.DayCount ?? leave.Days;", DataCode.PostWorkLine("DayCount", FieldDataTypes.Number, Column(Leave, "Days"), "leave"));
            Assert.Equal("leave.IsAccepted = request.Form.Accepted ?? leave.IsAccepted;", DataCode.PostWorkLine("Accepted", FieldDataTypes.Bool, Column(Leave, "IsAccepted"), "leave"));
        }

        [Fact]
        public void A_steps_block_says_what_it_does_opens_the_row_writes_its_fields_above_its_marker_and_saves_it_in_one_line()
        {
            var line = DataCode.PostWorkLine("Start", FieldDataTypes.Date, Column(Leave, "StartDate"), "leave");

            var block = DataCode.PostWorkBlock("Leave", "leave", [line]);

            Assert.Equal(new[]
            {
                "// Saves this step's fields to the Leave table (Saves/LeaveRecord.cs).",
                "var leave = LeaveRecord.Open(request.Context);",
                "leave.StartDate = request.Form.Start ?? leave.StartDate;",
                "// bpm:fields Leave",
                "if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;"
            }, block);
            Assert.DoesNotContain(block, l => l.Contains("Reject", StringComparison.Ordinal));
            Assert.Equal("Leave", DataCode.PostWorkTable(DataCode.PostWorkMarker("Leave")));
            Assert.Null(DataCode.PostWorkTable(DataCode.SaveMarker)); // a Saves/ file's marker is not a step's
            // The save line is the designer's whatever its answer's name (notSaved2 beside another table's block).
            Assert.True(DataCode.IsSaveLine("if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved2) return notSaved2;", "Leave", "leave"));
            Assert.False(DataCode.IsSaveLine("if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return StepResult.Continue();", "Leave", "leave"));
            Assert.False(DataCode.IsSaveLine("if (LeaveRecord.Save(request.Context, other) is StepResult notSaved) return notSaved;", "Leave", "leave"));
        }

        [Fact]
        public void A_block_for_a_record_file_of_the_first_shape_saves_the_way_it_did()
        {
            var block = DataCode.PostWorkBlock("Leave", "leave", ["leave.StartDate = request.Form.Start ?? leave.StartDate;"], savesASentence: true);

            // Its Save answers the sentence: the block refuses with it, so the two compile together.
            Assert.Equal(new[]
            {
                "// bpm:fields Leave",
                "if (LeaveRecord.Save(request.Context, leave) is string leaveProblem)",
                "    return StepResult.Reject(leaveProblem);"
            }, block.TakeLast(3));
            Assert.Equal("var leave = LeaveRecord.Open(request.Context); // this process's Leave row (Saves/LeaveRecord.cs)",
                DataCode.FirstOpenLine("Leave", "leave"));
        }

        [Fact]
        public void A_rows_name_is_the_tables_unless_csharp_or_the_code_around_it_has_it()
        {
            Assert.Equal("leave", DataCode.RowVariable("Leave"));
            Assert.Equal("eventRow", DataCode.RowVariable("Event"));
            Assert.Equal("requestRow", DataCode.RowVariable("Request"));
            Assert.Equal("rowsRow", DataCode.RowVariable("Rows"));
        }

        [Fact]
        public void A_blocks_lines_are_read_back_only_as_the_designer_writes_them()
        {
            Assert.Equal(("StartDate", "Start"), DataCode.BindingOf("leave.StartDate = request.Form.Start ?? leave.StartDate;", "leave"));
            Assert.Equal(("ApproverId", "Approver"), DataCode.BindingOf("leave.ApproverId = request.Form.Approver?.Id ?? leave.ApproverId;", "leave"));
            Assert.Equal(("Note", "CheckNote"), DataCode.BindingOf("leave.Note = request.Form.CheckNote;", "leave"));

            Assert.Null(DataCode.BindingOf("leave.StartDate = request.Form.Start ?? DateTime.Today;", "leave")); // changed by hand
            Assert.Null(DataCode.BindingOf("leave.StartDate = request.Form.Start.Value.Date;", "leave"));
            Assert.Null(DataCode.BindingOf("other.StartDate = request.Form.Start ?? other.StartDate;", "leave")); // another row
        }

        [Fact]
        public void A_ready_values_line_gives_the_person_who_started_or_now_and_is_read_back_only_as_written()
        {
            Assert.Equal("leave.ApproverId = request.Context.Initiator.Id;", DataCode.ValueLine("ApproverId", ReadyValues.Initiator, "leave"));
            Assert.Equal("leave.StartDate = request.Context.UtcNow;", DataCode.ValueLine("StartDate", ReadyValues.Now, "leave"));
            Assert.Equal(("ApproverId", ReadyValues.Initiator), DataCode.ValueOf("leave.ApproverId = request.Context.Initiator.Id;", "leave"));
            Assert.Equal(("StartDate", ReadyValues.Now), DataCode.ValueOf("leave.StartDate = request.Context.UtcNow;", "leave"));
            // The person acting is no ready value; a line changed by hand, another row's or a field's is not one; nor is a value a field.
            Assert.Null(DataCode.ValueOf("leave.ApproverId = request.Context.Actor.Id;", "leave"));
            Assert.Null(DataCode.ValueOf("leave.StartDate = request.Context.UtcNow.Date;", "leave"));
            Assert.Null(DataCode.ValueOf("other.ApproverId = request.Context.Initiator.Id;", "leave"));
            Assert.Null(DataCode.ValueOf("leave.Note = request.Form.CheckNote;", "leave"));
            Assert.Null(DataCode.BindingOf("leave.ApproverId = request.Context.Initiator.Id;", "leave"));
        }

        [Fact]
        public void A_ready_value_fits_an_Id_column_of_User_or_of_no_table_and_a_moment_column()
        {
            var toUser = Model(typeof(Writes.Notes.NotesOwner), "Note");

            Assert.True(ReadyValues.Fits(ReadyValues.Initiator, Leave, Column(Leave, "ApproverId")), "an Id of no table");
            Assert.True(ReadyValues.Fits(ReadyValues.Initiator, toUser, Column(toUser, "UserId")), "an Id that points to User");
            Assert.False(ReadyValues.Fits(ReadyValues.Initiator, Leave, Column(Leave, "WorkflowInstanceId")), "an Id of another table");
            Assert.False(ReadyValues.Fits(ReadyValues.Initiator, Leave, Column(Leave, "Code")));
            Assert.True(ReadyValues.Fits(ReadyValues.Now, Leave, Column(Leave, "StartDate")));
            Assert.False(ReadyValues.Fits(ReadyValues.Now, Leave, Column(Leave, "ApproverId")));
            Assert.False(ReadyValues.Fits(ReadyValues.Initiator, Leave, Leave.Key), "never the row's own Id");
            Assert.Equal(new[] { ReadyValues.Initiator, ReadyValues.Now }, ReadyValues.All);
        }

        [Fact]
        public void A_required_columns_check_is_written_in_the_record_files_shape()
        {
            Assert.Equal("if (leave.ApproverId == default) return NotSaved(\"Approver must be filled.\");", DataCode.RequiredCheck(Leave, "ApproverId", "leave"));
            // The first shape's Save answers the sentence itself.
            Assert.Equal("if (leave.ApproverId == default) return \"Approver must be filled.\";", DataCode.RequiredCheck(Leave, "ApproverId", "leave", savesASentence: true));
            Assert.Equal("if (string.IsNullOrEmpty(row.Code)) return NotSaved(\"Code must be filled.\");", DataCode.RequiredCheck(Leave, "Code", "row"));
            // None: a column that allows NULL, a yes/no, the reference to the process (Open fills it), a time the product fills.
            foreach (var column in new[] { "Note", "IsAccepted", "WorkflowInstanceId", "CreatedAt" })
                Assert.Null(DataCode.RequiredCheck(Leave, column, "leave"));
        }

        [Fact]
        public void A_record_file_written_before_a_column_was_written_gets_its_check_above_the_add_in_either_shape()
        {
            Func<string, bool, string> check = (row, sentence) => DataCode.RequiredCheck(Leave, "ApproverId", row, sentence)!;
            // The present shape, as if ApproverId came to the table after the file was written: no check of it, line ends \r\n.
            var written = DataCode.Record(Names, Leave, ["StartDate", "EndDate", "Days", "Code"]).Replace("\r\n", "\n").Split('\n');
            var present = string.Join("\r\n", written.Where(l => !l.Contains("ApproverId", StringComparison.Ordinal)));

            var (text, error) = RecordCode.AddCheck(present, "Leave", "ApproverId", check);

            Assert.Null(error);
            var expected = present.Replace("            rows.Add(leave);",
                "            if (leave.ApproverId == default) return NotSaved(\"Approver must be filled.\");\r\n            rows.Add(leave);", StringComparison.Ordinal);
            Assert.Equal(expected, text);
            // Save names the column already: nothing to add.
            var again = RecordCode.AddCheck(text!, "Leave", "ApproverId", check);
            Assert.Null(again.Text);
            Assert.Null(again.Error);

            // The first shape (string? Save answering the sentence), as written that day.
            var first = string.Join("\n", new[]
            {
                "public static class LeaveRecord",
                "{",
                "    public static string? Save(IFlowContext context, Leave leave)",
                "    {",
                "        var rows = context.Data.Set<Leave>();",
                "        if (rows.Find(leave.Id) is not null)",
                "        {",
                "            rows.Update(leave);",
                "            return null;",
                "        }",
                "        if (leave.StartDate == default) return \"Start date must be filled.\";",
                "        rows.Add(leave);",
                "        return null;",
                "    }",
                "}",
                ""
            });
            Assert.Equal(first.Replace("        rows.Add(leave);", "        if (leave.ApproverId == default) return \"Approver must be filled.\";\n        rows.Add(leave);",
                StringComparison.Ordinal), RecordCode.AddCheck(first, "Leave", "ApproverId", check).Text);

            // A Save it cannot change safely (the row added inside another statement): refused with the line to add by hand.
            var (none, why) = RecordCode.AddCheck(first.Replace("        rows.Add(leave);", "        if (leave.Id != default) rows.Add(leave);", StringComparison.Ordinal),
                "Leave", "ApproverId", check);
            Assert.Null(none);
            Assert.Contains("add this line yourself", why, StringComparison.Ordinal);
            Assert.Contains("if (leave.ApproverId == default) return \"Approver must be filled.\";", why, StringComparison.Ordinal);
        }

        [Fact]
        public void A_dropdowns_choices_leave_deleted_rows_out_and_are_capped_and_its_read_only_value_over_people_is_who_started()
        {
            var names = Names with { FileName = "Approver" };
            var people = DataCatalog.Find("User")!;

            var lines = Lines(DataCode.Picker(names, people, Guid.Empty, "Approver", ["FirstName", "LastName"], []));

            var from = lines.IndexOf("return request.Context.Query<User>()");
            Assert.True(from > 0);
            Assert.Equal(".Where(r => !r.IsDeleted)", lines[from + 1]);
            Assert.Equal(".Where(r => (r.FirstName + \" \" + r.LastName).Contains(typed))", lines[from + 2]);
            Assert.Equal(".OrderBy(r => r.FirstName).ThenBy(r => r.LastName)", lines[from + 3]);
            Assert.Equal($".Take({DataCode.ChoicesShown}) // the first {DataCode.ChoicesShown} that match what is typed", lines[from + 4]);
            Assert.Equal(50, DataCode.ChoicesShown);
            // Read-only and empty: the person who started, never the first one by name.
            Assert.Contains("/// \"Approver\" where it is read-only and still empty: the person who started the process.", lines);
            Assert.Contains("var person = request.Context.Initiator;", lines);
            Assert.Contains("return new Reference(person.Id, person.Name);", lines);
            Assert.DoesNotContain(lines, l => l.Contains("FirstOrDefault", StringComparison.Ordinal));
            // "Write its read-only value code" writes the same for a person.
            Assert.Contains("var person = request.Context.Initiator;", Lines(DataCode.Value(names, people, Guid.Empty, "Approver", ["FirstName", "LastName"])));

            // A product table with a deleted flag: its first row not deleted. A table without one: no such line.
            Assert.Contains(".Where(r => !r.IsDeleted)", Lines(DataCode.Value(names, DataCatalog.Find("Position")!, Guid.Empty, "Position", ["Name"])));
            var notes = new DataTableInfo(typeof(Records.Notes.Note),
                [new DataColumnInfo("Id", typeof(Guid), null), new DataColumnInfo("Text", typeof(string), FieldDataTypes.Text)], IsOwn: true);
            var noteLines = Lines(DataCode.Picker(names, notes, Guid.Empty, "Note", ["Text"], []));
            Assert.DoesNotContain(noteLines, l => l.Contains("IsDeleted", StringComparison.Ordinal));
            Assert.Contains($".Take({DataCode.ChoicesShown}) // the first {DataCode.ChoicesShown} that match what is typed", noteLines);
            Assert.Contains(".FirstOrDefault();", noteLines);
        }

        /// <summary>
        /// A record file as the designer wrote it on 2026-12-01 before the code was made plain (the first shape: Save answers the
        /// sentence), its lines ending in "\n"; checks: Save's lines that check a new row, as written then or by a developer.
        /// </summary>
        internal static string FirstShapeRecord(string space, string table, IEnumerable<string> checks)
        {
            var row = DataCode.RowVariable(table);
            List<string> lines =
            [
                "using App.Sdk;",
                "",
                $"namespace {space}",
                "{",
                "    /// <summary>",
                $"    /// This process's {table} row - the row whose Id is the process's Id, so no column holds the process. A step",
                $"    /// writes it in its Post-work (Steps/On&lt;Step&gt;Exit.cs): var {row} = {table}Record.Open(request.Context); the",
                $"    /// columns that step writes; {table}Record.Save(request.Context, {row}) - the page designer writes those lines for",
                $"    /// a field written to {table} on a step. An action's code uses them the same way. Written by the page designer;",
                "    /// yours to change.",
                "    /// </summary>",
                $"    public static class {table}Record",
                "    {",
                "        /// <summary>The row as last saved, or a new one (saved by Save) while this process has none.</summary>",
                $"        public static {table} Open(IFlowContext context) =>",
                $"            context.Data.Set<{table}>().Find(context.InstanceId) ?? new {table} {{ Id = context.InstanceId }};",
                "",
                "        /// <summary>",
                "        /// Saves the row: updated when it is saved already; added when it is new - then the step that makes it (the",
                "        /// first whose code saves it) has given each required column a value. Answers why it cannot be saved, a",
                "        /// sentence for the person (return StepResult.Reject(problem); ActionResult.Reject in an action's code), or",
                "        /// null when it is saved.",
                "        /// </summary>",
                $"        public static string? Save(IFlowContext context, {table} {row})",
                "        {",
                $"            var rows = context.Data.Set<{table}>();",
                $"            if (rows.Find({row}.Id) is not null)",
                "            {",
                $"                rows.Update({row});",
                "                return null;",
                "            }",
                "            // A new row: a required column left empty (0001-01-01, an empty Guid, 0, \"\") is refused, never stored.",
                "            // Where 0 is a real value, change its line.",
                .. checks.Select(c => "            " + c),
                $"            rows.Add({row});",
                "            return null;",
                "        }",
                "    }",
                "}",
                ""
            ];
            return string.Join("\n", lines);
        }

        [Fact]
        public void A_record_file_of_the_first_shape_is_brought_to_the_plain_one_in_place_keeping_the_developers_lines()
        {
            var first = FirstShapeRecord("App.Processes.Leaves", "Leave", [
                "if (leave.StartDate == default) return \"Start date must be filled.\";",
                DataCode.RecordReminder("ApproverId"),
                "if (leave.ApproverId == default) return \"Approver must be filled.\";",
                "if (leave.Days > 30) return $\"At most 30 days, not {leave.Days}.\"; // mine"]).Replace("\n", "\r\n");

            var (text, error) = RecordCode.Upgrade(first, "Leave");

            Assert.Null(error);
            // Save answers the step's StepResult, each sentence through NotSaved - added after Save -, the summary the present one;
            // everything else as it was, the developer's check and comment too, the file's line ends kept.
            var expected = first
                .Replace(string.Join("\r\n", [
                    "        /// <summary>",
                    "        /// Saves the row: updated when it is saved already; added when it is new - then the step that makes it (the",
                    "        /// first whose code saves it) has given each required column a value. Answers why it cannot be saved, a",
                    "        /// sentence for the person (return StepResult.Reject(problem); ActionResult.Reject in an action's code), or",
                    "        /// null when it is saved.",
                    "        /// </summary>"]), string.Join("\r\n", DataCode.SaveSummary.Select(l => "        " + l)), StringComparison.Ordinal)
                .Replace("public static string? Save(", "public static StepResult? Save(", StringComparison.Ordinal)
                .Replace("return \"Start date must be filled.\";", "return NotSaved(\"Start date must be filled.\");", StringComparison.Ordinal)
                .Replace("return \"Approver must be filled.\";", "return NotSaved(\"Approver must be filled.\");", StringComparison.Ordinal)
                .Replace("return $\"At most 30 days, not {leave.Days}.\"; // mine", "return NotSaved($\"At most 30 days, not {leave.Days}.\"); // mine", StringComparison.Ordinal)
                .Replace("            return null;\r\n        }\r\n    }\r\n}", "            return null;\r\n        }\r\n\r\n"
                    + string.Join("", DataCode.NotSavedMember.Select(l => "        " + l + "\r\n")) + "    }\r\n}", StringComparison.Ordinal);
            Assert.Equal(expected, text);
            Assert.False(DataCode.SavesASentence(text!.Split('\n')));
            Assert.Equal(((string?)null, (string?)null), RecordCode.Upgrade(text, "Leave")); // the present shape: nothing to bring

            // What it cannot change safely: a sentence Save answers from a variable, a NotSaved of the developer's own.
            var variable = first.Replace("            rows.Add(leave);", "            var why = Why(leave);\r\n            if (why is not null) return why;\r\n            rows.Add(leave);",
                StringComparison.Ordinal);
            Assert.Contains("Save returns \"why\"", RecordCode.Upgrade(variable, "Leave").Error, StringComparison.Ordinal);
            var own = first.Replace("    }\r\n}", "        private static string NotSaved(string why) => why;\r\n    }\r\n}", StringComparison.Ordinal);
            Assert.Contains("has a NotSaved of its own", RecordCode.Upgrade(own, "Leave").Error, StringComparison.Ordinal);
        }

        [Fact]
        public void A_record_file_written_before_is_brought_to_give_a_press_one_row_in_place()
        {
            // The owner's Saves/LeaveRecord.cs: the first shape brought to the plain one - its Open reads the row on every call.
            var plain = RecordCode.Upgrade(FirstShapeRecord("App.Processes.Leaves", "Leave",
                ["if (leave.StartDate == default) return \"Start date must be filled.\";"]).Replace("\n", "\r\n"), "Leave").Text!;
            Assert.False(DataCode.SharesTheRow(plain.Split('\n')));
            Assert.False(DataCode.IsPresentRecord(plain.Split('\n')));

            var (text, error) = RecordCode.Share(plain, "Leave");

            // Open keeps the row a press opened, the member after it, the using it needs, the designer's summary the present one;
            // everything else as it was, the file's line ends kept.
            Assert.Null(error);
            const string read = "context.Data.Set<Leave>().Find(context.InstanceId) ?? new Leave { Id = context.InstanceId }";
            var expected = plain
                .Replace("using App.Sdk;\r\n", "using App.Sdk;\r\n" + DataCode.RecordUsing + "\r\n", StringComparison.Ordinal)
                .Replace("        /// <summary>The row as last saved, or a new one (saved by Save) while this process has none.</summary>\r\n",
                    string.Concat(DataCode.OpenSummary.Select(l => "        " + l + "\r\n")), StringComparison.Ordinal)
                .Replace($"            {read};\r\n", $"            Opened.GetValue(context.Data, _ =>\r\n                {read});\r\n\r\n"
                    + string.Concat(DataCode.OpenedMember("Leave").Select(l => "        " + l + "\r\n")), StringComparison.Ordinal);
            Assert.Equal(expected, text);
            Assert.True(DataCode.IsPresentRecord(text!.Split('\n')));
            Assert.Equal(((string?)null, (string?)null), RecordCode.Share(text, "Leave")); // it shares the row already

            // What it cannot change safely: Open written as a block, an Opened of the developer's own.
            var block = plain.Replace($"Open(IFlowContext context) =>\r\n            {read};",
                $"Open(IFlowContext context)\r\n        {{\r\n            return {read};\r\n        }}", StringComparison.Ordinal);
            Assert.Contains("Open is not written as one expression", RecordCode.Share(block, "Leave").Error, StringComparison.Ordinal);
            var own = plain.Replace("    }\r\n}", "        private static readonly object Opened = new();\r\n    }\r\n}", StringComparison.Ordinal);
            Assert.Contains("has an Opened of its own", RecordCode.Share(own, "Leave").Error, StringComparison.Ordinal);
        }

        [Fact]
        public void A_press_opens_the_row_once_and_the_next_press_or_another_process_reads_it_again()
        {
            // The record as the designer writes it (the tests' TripRecord, Code/Trips.cs); a press is one engine call, one Data.
            var (process, other) = (Guid.NewGuid(), Guid.NewGuid());
            var saved = new Dictionary<Guid, string>();
            var data = new Presses.PressData(saved);

            // One press: the action's code and the step's Post-work - each called with a context of its own - get one row.
            var row = Code.Trips.TripRecord.Open(new Presses.PressContext(data, process));
            row.Outcome = "Done";
            Assert.Same(row, Code.Trips.TripRecord.Open(new Presses.PressContext(data, process)));

            // Not saved, the press over: the next press reads the row again - nothing of the one before -, another process its own.
            var next = Code.Trips.TripRecord.Open(new Presses.PressContext(new Presses.PressData(saved), process));
            Assert.NotSame(row, next);
            Assert.Null(next.Outcome);
            Assert.Equal(other, Code.Trips.TripRecord.Open(new Presses.PressContext(new Presses.PressData(saved), other)).Id);
            // Saved, the next press reads what was saved.
            saved[process] = "Oslo";
            Assert.Equal("Oslo", Code.Trips.TripRecord.Open(new Presses.PressContext(new Presses.PressData(saved), process)).Destination);
        }

        [Fact]
        public void A_use_of_Save_that_takes_its_answer_as_a_sentence_is_told_apart()
        {
            string Code(string body) => $"class C {{ object M(StepRequest<F> request, Leave leave) {{ {body} return null; }} }}";

            // The first shape's block, a sentence kept in a variable: they would not compile once Save answers a StepResult.
            Assert.Equal(new[] { 1 }, RecordCode.SentenceUses(Code("if (LeaveRecord.Save(request.Context, leave) is string leaveProblem) return leaveProblem;"), "Leave"));
            Assert.Equal(new[] { 1 }, RecordCode.SentenceUses(Code("var why = LeaveRecord.Save(request.Context, leave);"), "Leave"));
            // The present shape, Save's answer left alone, another table's record: nothing.
            Assert.Empty(RecordCode.SentenceUses(Code("if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;"), "Leave")!);
            Assert.Empty(RecordCode.SentenceUses(Code("LeaveRecord.Save(request.Context, leave);"), "Leave")!);
            Assert.Empty(RecordCode.SentenceUses(Code("if (AbsenceRecord.Save(request.Context, leave) is string p) return p;"), "Leave")!);
            // Code that does not parse cannot be told.
            Assert.Null(RecordCode.SentenceUses("class C { void M( }", "Leave"));
        }

        [Fact]
        public void A_saves_files_lines_are_the_designers_only_while_they_are_as_it_wrote_them()
        {
            Assert.True(DataCode.IsFieldLine(DataCode.SaveLine("Start", FieldDataTypes.Date, Column(Leave, "StartDate"), update: false), "Start"));
            Assert.True(DataCode.IsFieldLine("row.ApproverId = request.Form.Approver?.Id ?? row.ApproverId;", "Approver"), "an [Action]'s row line");

            Assert.False(DataCode.IsFieldLine("row.StartDate = request.Form.Start ?? row.StartDate;", "StartTime"), "another field");
            Assert.False(DataCode.IsFieldLine("row.StartDate = request.Form.Start ?? DateTime.Today;", "Start"), "changed by hand");
        }
    }
}

// The models the rules are checked on: each namespace is one owner's (a class that is not a [Process], so the tests' API
// never loads them).

namespace App.Tests.Rules.Records.Leaves
{
    using App.Sdk;

    public sealed class LeavesOwner;

    /// <summary>
    /// A leave: NOT NULL dates, days, approver and code; a yes/no outcome; a note that may be empty; its process held too.
    /// </summary>
    [DataModel("4c1b7a3e-58d2-4f60-9e1a-2b7d6c9f0e31")]
    public sealed class Leave
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid? WorkflowInstanceId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int Days { get; set; }
        public Guid ApproverId { get; set; }
        [MaxLength(20)] public string Code { get; set; } = "";
        public bool IsAccepted { get; set; }
        [MaxLength(500)] public string? Note { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}

namespace App.Tests.Rules.Presses
{
    using App.Sdk;
    using App.Tests.Code.Trips;

    /// <summary>One press's process data (one engine call has one): the Trip rows saved (Id → Destination), each Find a new object, as the database gives.</summary>
    file sealed class PressData(Dictionary<Guid, string> saved) : IProcessData
    {
        public IDataSet<T> Set<T>() where T : class, new() => (IDataSet<T>)(object)new SavedTrips(saved);
        public IQueryable<T> Query<T>() where T : class => throw new NotSupportedException();
        public void Lock(string key) { }
    }

    file sealed class SavedTrips(Dictionary<Guid, string> saved) : IDataSet<Trip>
    {
        public Trip? Find(Guid id) => saved.TryGetValue(id, out var destination) ? new Trip { Id = id, Destination = destination } : null;
        public IReadOnlyList<Trip> All() => throw new NotSupportedException();
        public IReadOnlyList<Trip> Where(string condition, object? args = null) => throw new NotSupportedException();
        public Trip Add(Trip item) => throw new NotSupportedException();
        public void Update(Trip item) => throw new NotSupportedException();
        public void Remove(Guid id) => throw new NotSupportedException();
    }

    /// <summary>A call into process code during a press: its process and the press's data.</summary>
    file sealed class PressContext(IProcessData data, Guid instance) : IFlowContext
    {
        public Guid InstanceId => instance;
        public Guid TemplateId => Guid.Empty;
        public Guid StepId => Guid.Empty;
        public Guid? ActionId => null;
        public Guid RunStepId => Guid.Empty;
        public PersonInfo Initiator => throw new NotSupportedException();
        public PersonInfo Actor => throw new NotSupportedException();
        public ArrivedBy? ArrivedBy => null;
        public DateTime UtcNow => DateTime.UtcNow;
        public IOrganizationView Organization => throw new NotSupportedException();
        public IProcessData Data => data;
        public CancellationToken CancellationToken => CancellationToken.None;
        public IQueryable<T> Query<T>() where T : class => throw new NotSupportedException();
        public TForm? FormOf<TForm>(Guid instanceId) where TForm : class => null;
        public IReadOnlyList<WaitingStep> WaitingSteps(IEnumerable<Guid> instanceIds) => [];
    }
}

namespace App.Tests.Rules.Records.Notes
{
    using App.Sdk;

    public sealed class NotesOwner;

    /// <summary>A note that holds no process: its row of a process is found by its Id alone.</summary>
    [DataModel("9d3e5f07-2a4b-4c18-8e6f-1b0a7c2d4e95")]
    public sealed class Note
    {
        public Guid Id { get; set; }
        [MaxLength(200)] public string? Text { get; set; }
    }
}
