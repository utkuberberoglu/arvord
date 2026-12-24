using App.Application.Features.Designer;
using App.Application.Features.PageDesigner;
using App.Application.Features.Pages;
using App.Domain.Entities;
using CleanApp.API.Extensions;
using System.Text;

namespace App.Tests.Rules
{
    /// <summary>
    /// What the page designer writes into a step's Post-work for this process's row of a table (owner's decision 2026-12-01;
    /// docs/processes/writing-to-a-table.md, StepCode, ProcessCodeFileWriter.WritePostWork): a block per table in the step's one
    /// [StepExit] method, after an empty line - a comment saying what it does, the row opened, a line per field written on that
    /// step, the table's "// bpm:fields &lt;Table&gt;" line, one line saving the row (the step returns Save's answer when it is not
    /// saved). A step without Post-work gets its file (the skeleton the Flow designer writes, the block in it); an existing one
    /// gets the block before its closing "return StepResult.Continue();" - everything else in it kept, its line ends and byte
    /// order mark too - and the next field goes above the marker. Several tables are several blocks. Never a second [StepExit]
    /// for a step. What it cannot change safely - code that does not parse, a return before the end that would skip the block, a
    /// method that does not end with "return StepResult.Continue();" - is refused with the lines to add by hand, and nothing is
    /// written, not even to the other steps of the same change. A field's lines go while they are as written; a block then empty
    /// goes whole; a line changed by hand stays and is named. Files of the first shape (2026-12-01, before the block was made
    /// plain) keep working: their blocks are read, extended and taken out the same way, a new block saves the way their record
    /// file does, and a record file written new brings their blocks to the present shape - never a block and a record that do
    /// not compile together.
    /// </summary>
    public sealed class StepCodeTests
    {
        private static readonly Guid Request = Guid.Parse("8b3c1d2e-4f5a-4b6c-9d7e-0f1a2b3c4d5e");
        private static readonly Guid Check = Guid.Parse("9c4d2e3f-5a6b-4c7d-8e9f-1a2b3c4d5e6f");

        private static IReadOnlyList<string> Line(string row, string column, string field) => [$"{row}.{column} = request.Form.{field} ?? {row}.{column};"];

        // A Post-work method of the step Request in a file of its own, its body's lines given ("\n" apart), the file's lines
        // ending as newLine.
        private static string Method(string body, string newLine = "\n")
        {
            List<string> lines =
            [
                "using App.Sdk;",
                "",
                "namespace App.Processes.Leaves",
                "{",
                "    public sealed partial class LeavesProcess",
                "    {",
                $"        [StepExit(\"{Request}\")] // \"Request\"",
                "        public StepResult OnRequestExit(StepRequest<LeavesFormData> request)",
                "        {",
                .. body.Split('\n').Select(l => l.Length == 0 ? l : "            " + l),
                "        }",
                "    }",
                "}",
                ""
            ];
            return string.Join(newLine, lines);
        }

        [Fact]
        public void A_post_work_gets_the_block_before_its_closing_return_and_the_next_field_above_the_marker()
        {
            var text = Method("// my own comment\nrequest.Form.Days = 3;\nreturn StepResult.Continue();", "\r\n");

            var (first, error) = StepCode.Add(text, Request, "Leave", row => Line(row, "StartDate", "Start"));
            Assert.Null(error);
            var (second, _) = StepCode.Add(first!, Request, "Leave", row => Line(row, "EndDate", "End"));

            // The block after an empty line, at the statements' indentation, in the file's own line ends; nothing else changed.
            Assert.Equal(text.Replace("            return StepResult.Continue();\r\n", string.Join("\r\n",
            [
                "",
                "            // Saves this step's fields to the Leave table (Saves/LeaveRecord.cs).",
                "            var leave = LeaveRecord.Open(request.Context);",
                "            leave.StartDate = request.Form.Start ?? leave.StartDate;",
                "            leave.EndDate = request.Form.End ?? leave.EndDate;",
                "            // bpm:fields Leave",
                "            if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;",
                "            return StepResult.Continue();",
                ""
            ]), StringComparison.Ordinal), second);

            // Read back: the step, the table, the column and the field of each line.
            var lines = second!.Split("\r\n");
            var writes = StepCode.Writes(second);
            Assert.Equal(new[] { ("StartDate", "Start"), ("EndDate", "End") }, writes.Select(w => (w.Column, w.Field)));
            Assert.All(writes, w => Assert.Equal((Request, "Leave"), (w.StepId, w.Table)));
            Assert.Equal(Array.FindIndex(lines, l => l.Contains("leave.StartDate", StringComparison.Ordinal)) + 1, writes[0].Line);
        }

        [Fact]
        public void Two_tables_are_two_blocks_and_a_row_and_its_answer_are_named_so_that_the_method_has_no_other_use_of_them()
        {
            var text = Method("var leave = 1;\nreturn StepResult.Continue();");

            var (once, _) = StepCode.Add(text, Request, "Leave", row => Line(row, "StartDate", "Start"));
            var (both, error) = StepCode.Add(once!, Request, "Absence", row => Line(row, "Reason", "Why"));

            Assert.Null(error);
            Assert.Contains("var leave2 = LeaveRecord.Open(request.Context);", both, StringComparison.Ordinal);
            Assert.Contains("if (LeaveRecord.Save(request.Context, leave2) is StepResult notSaved) return notSaved;", both, StringComparison.Ordinal);
            Assert.Contains("var absence = AbsenceRecord.Open(request.Context);", both, StringComparison.Ordinal);
            Assert.Contains("if (AbsenceRecord.Save(request.Context, absence) is StepResult notSaved2) return notSaved2;", both, StringComparison.Ordinal);
            Assert.Equal(new[] { ("Leave", "StartDate"), ("Absence", "Reason") }, StepCode.Writes(both!).Select(w => (w.Table, w.Column)));
            // Each goes whole with its own answer's name.
            Assert.Equal(once, StepCode.Remove(both!, Request, "Absence", "Why", null));
        }

        // A Post-work of the first shape (2026-12-01, before the block was made plain), as the designer wrote it then.
        private static string FirstShape(string newLine = "\n") => Method(string.Join("\n",
        [
            "// request.Form: the process fields (set them here; they are saved).",
            "var leave = LeaveRecord.Open(request.Context); // this process's Leave row (Saves/LeaveRecord.cs)",
            "leave.StartDate = request.Form.Start ?? leave.StartDate;",
            "// bpm:fields Leave",
            "if (LeaveRecord.Save(request.Context, leave) is string leaveProblem)",
            "    return StepResult.Reject(leaveProblem);",
            "return StepResult.Continue();"
        ]), newLine);

        [Fact]
        public void A_block_of_the_first_shape_is_read_extended_and_taken_out_as_it_was_written()
        {
            var text = FirstShape();

            Assert.Equal(new[] { ("Leave", "StartDate", "Start") }, StepCode.Writes(text).Select(w => (w.Table, w.Column, w.Field)));
            // The next field goes above its marker; nothing else changes.
            var (more, error) = StepCode.Add(text, Request, "Leave", row => Line(row, "EndDate", "End"));
            Assert.Null(error);
            Assert.Equal(text.Replace("            // bpm:fields Leave\n", "            leave.EndDate = request.Form.End ?? leave.EndDate;\n            // bpm:fields Leave\n",
                StringComparison.Ordinal), more);
            // Its lines go as written, and the block with the last one.
            Assert.Equal(text, StepCode.Remove(more!, Request, "Leave", "End", null));
            var empty = StepCode.Remove(text, Request, "Leave", "Start", null)!;
            Assert.DoesNotContain("LeaveRecord", empty, StringComparison.Ordinal);
            Assert.Contains("// request.Form: the process fields", empty, StringComparison.Ordinal);
        }

        [Fact]
        public void A_record_file_written_new_brings_the_first_shapes_blocks_to_the_present_one()
        {
            var text = FirstShape("\r\n");

            var upgraded = StepCode.Upgrade(text, "Leave");

            Assert.Equal(text.Replace(string.Join("\r\n",
            [
                "            var leave = LeaveRecord.Open(request.Context); // this process's Leave row (Saves/LeaveRecord.cs)",
                "            leave.StartDate = request.Form.Start ?? leave.StartDate;",
                "            // bpm:fields Leave",
                "            if (LeaveRecord.Save(request.Context, leave) is string leaveProblem)",
                "                return StepResult.Reject(leaveProblem);"
            ]), string.Join("\r\n",
            [
                "",
                "            // Saves this step's fields to the Leave table (Saves/LeaveRecord.cs).",
                "            var leave = LeaveRecord.Open(request.Context);",
                "            leave.StartDate = request.Form.Start ?? leave.StartDate;",
                "            // bpm:fields Leave",
                "            if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;"
            ]), StringComparison.Ordinal), upgraded);
            Assert.Null(StepCode.Upgrade(upgraded!, "Leave")); // nothing left to bring
            Assert.Null(StepCode.Upgrade(text, "Absence")); // another table's blocks only
            // Save lines changed by hand are the developer's: left as they are.
            Assert.Null(StepCode.Upgrade(text.Replace("return StepResult.Reject(leaveProblem);", "return StepResult.Reject(\"No: \" + leaveProblem);",
                StringComparison.Ordinal), "Leave"));
        }

        [Fact]
        public void What_it_cannot_change_safely_is_refused_with_the_lines_to_add_by_hand()
        {
            var early = Method("if (request.IsRevisit)\n    return StepResult.Continue();\nreturn StepResult.Continue();");
            var expression = Method("").Replace("        {\n\n        }", "            => StepResult.Continue();", StringComparison.Ordinal);
            var noReturn = Method("request.Form.Days = 3;");
            var broken = Method("return StepResult.Continue()");

            foreach (var (text, why) in new[] { (early, "returns before its end"), (expression, "one expression"), (noReturn, "does not end with"),
                (broken, "does not parse") })
            {
                var (written, error) = StepCode.Add(text, Request, "Leave", row => Line(row, "StartDate", "Start"));
                Assert.Null(written);
                Assert.Contains(why, error, StringComparison.Ordinal);
                Assert.Contains("var leave = LeaveRecord.Open(request.Context);", error, StringComparison.Ordinal);
                Assert.Contains("leave.StartDate = request.Form.Start ?? leave.StartDate;", error, StringComparison.Ordinal);
            }
            // A refusal returning early is no skip (a refusal keeps nothing anyway).
            var refuses = Method("if (request.Form.Days is null)\n    return StepResult.Reject(\"Days?\");\nreturn StepResult.Continue();");
            Assert.NotNull(StepCode.Add(refuses, Request, "Leave", row => Line(row, "StartDate", "Start")).Text);
            // Another step's method is not this one's.
            Assert.Contains("not found", StepCode.Add(refuses, Check, "Leave", row => Line(row, "StartDate", "Start")).Error, StringComparison.Ordinal);
        }

        [Fact]
        public void A_fields_lines_go_while_they_are_as_written_and_an_empty_block_goes_whole()
        {
            var text = Method("// mine\nreturn StepResult.Continue();");
            var (one, _) = StepCode.Add(text, Request, "Leave", row => Line(row, "StartDate", "Start"));
            var (two, _) = StepCode.Add(one!, Request, "Leave", row => Line(row, "EndDate", "End"));

            var withoutEnd = StepCode.Remove(two!, Request, "Leave", "End", null);
            Assert.Equal(one, withoutEnd);
            // The last line goes with the block around it: the method as it was.
            Assert.Equal(text, StepCode.Remove(withoutEnd!, Request, "Leave", "Start", "StartDate"));
            // Another column's line of the field stays; nothing to take out answers null.
            Assert.Null(StepCode.Remove(one!, Request, "Leave", "Start", "EndDate"));

            // A line changed by hand stays - and so does its block - and is named.
            var changed = one!.Replace("request.Form.Start ?? leave.StartDate;", "request.Form.Start ?? DateTime.Today;", StringComparison.Ordinal);
            Assert.Null(StepCode.Remove(changed, Request, "Leave", "Start", null));
            Assert.Empty(StepCode.Writes(changed));
            var at = Array.FindIndex(changed.Split('\n'), l => l.Contains("DateTime.Today", StringComparison.Ordinal)) + 1;
            Assert.Equal(new[] { at }, StepCode.Naming(changed, Request, "Leave", "Start"));
        }

        [Fact]
        public void A_ready_values_line_is_read_back_and_taken_out_as_a_fields_is()
        {
            var text = Method("return StepResult.Continue();");
            var (one, _) = StepCode.Add(text, Request, "Leave", row => [DataCode.ValueLine("EmployeeId", ReadyValues.Initiator, row)]);
            var (two, error) = StepCode.Add(one!, Request, "Leave", row => [DataCode.ValueLine("SentAt", ReadyValues.Now, row)]);

            Assert.Null(error);
            Assert.Contains("            leave.EmployeeId = request.Context.Initiator.Id;\n            leave.SentAt = request.Context.UtcNow;\n            // bpm:fields Leave\n",
                two, StringComparison.Ordinal);
            Assert.Equal(new[] { ("EmployeeId", (string?)null, (string?)ReadyValues.Initiator), ("SentAt", (string?)null, (string?)ReadyValues.Now) },
                StepCode.Writes(two!).Select(w => (w.Column, w.Field, w.Value)));
            // Taken out while as written: one value's line, then the last one with its block - the method as it was.
            Assert.Equal(one, StepCode.Remove(two!, Request, "Leave", null, "SentAt", ReadyValues.Now));
            Assert.Equal(text, StepCode.Remove(one!, Request, "Leave", null, null, ReadyValues.Initiator));
            // A field is not a ready value: nothing of it to take out.
            Assert.Null(StepCode.Remove(one!, Request, "Leave", "EmployeeId", null));
        }

        [Fact]
        public void A_dropdowns_table_is_read_from_its_choices_code_when_it_reads_one_table()
        {
            var field = Guid.Parse("6a1d2c3b-4e5f-4a6b-8c7d-9e0f1a2b3c4d");
            var names = new ProcessClassNames("App.Processes.Leaves", "LeavesProcess", "LeavesFormData", "Approver");

            // As the designer writes it: a product table, a shared module's by its full name.
            Assert.Equal("User", LookupCode.Tables(DataCode.Picker(names, DataCatalog.Find("User")!, field, "Approver", ["FirstName", "LastName"], []))[field]);
            string Lookup(string body) => $"public sealed partial class LeavesProcess {{ [Lookup(\"{field}\")] public object Choices(object request) {{ {body} }} }}";
            Assert.Equal("Item", LookupCode.Tables(Lookup("return request.Context.Data.Query<global::App.Processes.Inventory.Item>().ToList();"))[field]);
            // No table, or two: not known.
            Assert.Empty(LookupCode.Tables(Lookup("return new[] { \"Hotel\", \"Train\" };")));
            Assert.Empty(LookupCode.Tables(Lookup("return request.Context.Query<User>().Concat(request.Context.Query<Position>());")));
        }

        [Fact]
        public void The_writer_makes_a_steps_post_work_extends_one_and_writes_nothing_when_one_step_is_refused()
        {
            var root = Path.Combine(Path.GetTempPath(), "arvord-tests", "post-work-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var writer = new ProcessCodeFileWriter(root, new PageFileStore(root));
                var request = new TemplateWorkflowStep { Id = Request, Name = "Request" };
                var check = new TemplateWorkflowStep { Id = Check, Name = "Check" };
                var design = new TemplateWorkflow { Id = Guid.NewGuid(), Name = "Leaves", TemplateWorkflowSteps = [request, check] };
                Func<string, IReadOnlyList<string>> start = row => Line(row, "StartDate", "Start");

                // No Post-work yet: the skeleton the Flow designer writes, with the block.
                var made = writer.WritePostWork(design, [new PostWorkChange(request, "Leave", "Start", start)]);
                Assert.Null(made.Error);
                var file = writer.FindStepCode(Request, exit: true)!;
                Assert.Equal("OnRequestExit.cs", Path.GetFileName(file));
                // Plain: where the fields are, and what a refusal does for the person.
                Assert.Contains("// request.Form holds the fields", File.ReadAllText(file), StringComparison.Ordinal);
                Assert.Contains("the person sees the sentence and nothing is saved.", File.ReadAllText(file), StringComparison.Ordinal);
                Assert.Equal(new[] { (Request, "Leave", "StartDate", "Start") }, writer.PostWorkWrites(design).Select(w => (w.StepId, w.Table, w.Column, w.Field)));

                // The Flow designer's own Post-work of a step (no byte order mark, the developer's line ends): extended, still one.
                var written = writer.WriteStepCode(design, check, exit: true).Path!;
                var own = File.ReadAllText(written).Replace("\r\n", "\n").Replace("\n", "\r\n");
                File.WriteAllBytes(written, Encoding.UTF8.GetBytes(own));
                Assert.Null(writer.WritePostWork(design, [new PostWorkChange(check, "Leave", "Start", start)]).Error);
                Assert.Equal(written, writer.FindStepCode(Check, exit: true));
                var bytes = File.ReadAllBytes(written);
                Assert.False(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble), "no byte order mark added");
                Assert.DoesNotContain(Encoding.UTF8.GetString(bytes).Replace("\r\n", ""), c => c == '\n');
                Assert.Single(Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories), f => File.ReadAllText(f).Contains($"[StepExit(\"{Check}\")]", StringComparison.Ordinal));

                // One step refused: neither step's file changes.
                var before = (File.ReadAllText(file), File.ReadAllText(written));
                File.WriteAllText(written, File.ReadAllText(written).Replace("return StepResult.Continue();", "return StepResult.Continue()", StringComparison.Ordinal));
                var broken = File.ReadAllText(written);
                Func<string, IReadOnlyList<string>> end = row => Line(row, "EndDate", "End");
                var refused = writer.WritePostWork(design, [new PostWorkChange(request, "Leave", "End", end), new PostWorkChange(check, "Leave", "End", end)]);
                Assert.StartsWith("The Post-work of \"Check\"", refused.Error, StringComparison.Ordinal);
                Assert.Contains("leave.EndDate = request.Form.End ?? leave.EndDate;", refused.Error, StringComparison.Ordinal);
                Assert.Equal((before.Item1, broken), (File.ReadAllText(file), File.ReadAllText(written)));

                // Taken out: the block as written goes whole; nothing is left naming the field.
                var taken = writer.WritePostWork(design, [new PostWorkChange(request, "Leave", "Start", null)]);
                Assert.Empty(taken.Left);
                Assert.DoesNotContain("LeaveRecord", File.ReadAllText(file), StringComparison.Ordinal);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        // One row per press (owner's decision 2026-12-02; docs/processes/actions.md): an action's code on a step whose Post-work saves
        // the row leaves the save to it - written so, or brought so (the save line as written) when the record file is brought up or
        // the step's Post-work starts saving the row -, saves it itself on a step where none does, and a block it relies on stays.
        [Fact]
        public void An_actions_code_leaves_the_save_to_the_post_work_that_saves_the_row_and_that_block_stays_for_it()
        {
            var root = Path.Combine(Path.GetTempPath(), "arvord-tests", "post-work-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var writer = new ProcessCodeFileWriter(root, new PageFileStore(root));
                var (send, keep, done) = (Action("Send"), Action("Keep"), Action("Done"));
                var request = new TemplateWorkflowStep { Id = Request, Name = "Request", TemplateWorkflowStepActions = [send, keep] };
                var check = new TemplateWorkflowStep { Id = Check, Name = "Check", TemplateWorkflowStepActions = [done] };
                var design = new TemplateWorkflow { Id = Guid.NewGuid(), Name = "Leaves", TemplateWorkflowSteps = [request, check] };
                Func<string, IReadOnlyList<string>> start = row => Line(row, "StartDate", "Start");
                List<string> Lines(string path) => File.ReadAllLines(path).Select(l => l.Trim()).ToList();
                // Request's Post-work makes the row; the record file as written before 2026-12-02, and Send's code as written then.
                Assert.Null(writer.WritePostWork(design, [new PostWorkChange(request, "Leave", "Start", start)]).Error);
                var folder = Path.GetDirectoryName(Path.GetDirectoryName(writer.FindStepCode(Request, exit: true))!)!;
                var record = Path.Combine(folder, "Saves", "LeaveRecord.cs");
                Directory.CreateDirectory(Path.GetDirectoryName(record)!);
                var before = RecordCode.Upgrade(RecordCodeTests.FirstShapeRecord("App.Processes.Leaves", "Leave",
                    ["if (leave.StartDate == default) return \"Start date must be filled.\";"]), "Leave").Text!;
                File.WriteAllText(record, before);
                var sendFile = writer.WriteProcessFile(design, "Saves", "OnRequestSend",
                    names => FlowCode.Action(names, send.Id, "Request", "Send", new FlowCode.ActionRow("Leave", false, null))).Path!;
                Assert.Contains(DataCode.ActionSaveLine("Leave", "leave"), Lines(sendFile));

                // Brought up: the record file gives a press one row, and Send leaves the save to Request's Post-work.
                Assert.True(writer.UpgradeRecord(design, "Leave").Done);
                Assert.True(DataCode.IsPresentRecord(File.ReadAllLines(record)));
                Assert.Contains(DataCode.PostWorkSaves("Leave", "Steps/OnRequestExit.cs"), Lines(sendFile));
                Assert.DoesNotContain(Lines(sendFile), l => l.Contains("LeaveRecord.Save", StringComparison.Ordinal));

                // Done, on a step no Post-work of which saves the row: its code saves it itself. A field written on Check: its
                // Post-work saves the row now, and Done's save line becomes the line that says so.
                var doneFile = writer.WriteActionCode(design, check, done).Path!;
                Assert.Contains(DataCode.ActionSaveLine("Leave", "leave"), Lines(doneFile));
                Assert.Null(writer.WritePostWork(design, [new PostWorkChange(check, "Leave", "Start", start)]).Error);
                Assert.Contains(DataCode.PostWorkSaves("Leave", "Steps/OnCheckExit.cs"), Lines(doneFile));
                Assert.DoesNotContain(Lines(doneFile), l => l.Contains("LeaveRecord.Save", StringComparison.Ordinal));

                // Keep's code, written new with the record file of before put back: the record is brought up first, the code leaves
                // the save to the Post-work.
                File.WriteAllText(record, before);
                var keepFile = writer.WriteActionCode(design, request, keep).Path!;
                Assert.True(DataCode.SharesTheRow(File.ReadAllLines(record)));
                Assert.Contains(DataCode.PostWorkSaves("Leave", "Steps/OnRequestExit.cs"), Lines(keepFile));

                // The field taken off both steps: each block stays without it - an action of the step sets the row it saves.
                Assert.Null(writer.WritePostWork(design, [new PostWorkChange(request, "Leave", "Start", null), new PostWorkChange(check, "Leave", "Start", null)]).Error);
                foreach (var step in new[] { Request, Check })
                {
                    var text = File.ReadAllText(writer.FindStepCode(step, exit: true)!);
                    Assert.DoesNotContain("request.Form.Start", text, StringComparison.Ordinal);
                    Assert.True(StepCode.SavesRow(text, step, "Leave"), "the block stays");
                }
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }

            static TemplateWorkflowStepAction Action(string name) => new() { Id = Guid.NewGuid(), Actionname = name };
        }

        [Fact]
        public void A_new_block_saves_the_way_the_record_file_there_does_and_a_record_file_written_new_brings_the_blocks_along()
        {
            var root = Path.Combine(Path.GetTempPath(), "arvord-tests", "post-work-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var writer = new ProcessCodeFileWriter(root, new PageFileStore(root));
                var request = new TemplateWorkflowStep { Id = Request, Name = "Request" };
                var check = new TemplateWorkflowStep { Id = Check, Name = "Check" };
                var design = new TemplateWorkflow { Id = Guid.NewGuid(), Name = "Leaves", TemplateWorkflowSteps = [request, check] };
                Func<string, IReadOnlyList<string>> start = row => Line(row, "StartDate", "Start");
                Assert.Null(writer.WritePostWork(design, [new PostWorkChange(request, "Leave", "Start", start)]).Error);
                var requestFile = writer.FindStepCode(Request, exit: true)!;
                var saves = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(requestFile))!, "Saves");
                Directory.CreateDirectory(saves);

                // The record file there is of the first shape (its Save answers the sentence): Check's new block saves that way.
                var record = Path.Combine(saves, "LeaveRecord.cs");
                File.WriteAllText(record, "public static class LeaveRecord\n{\n    public static string? Save(IFlowContext context, Leave leave) => null;\n}\n");
                Assert.Null(writer.WritePostWork(design, [new PostWorkChange(check, "Leave", "Start", start)]).Error);
                var checkFile = writer.FindStepCode(Check, exit: true)!;
                Assert.Contains("if (LeaveRecord.Save(request.Context, leave) is string leaveProblem)", File.ReadAllText(checkFile), StringComparison.Ordinal);
                Assert.Equal(new[] { Request, Check }.Order(), writer.PostWorkWrites(design).Select(w => w.StepId).Order());

                // The record file deleted, one of the present shape written new: the first-shape block saves the present way too.
                File.Delete(record);
                var requestText = File.ReadAllText(requestFile);
                var made = writer.WriteRecord(design, "Leave", _ => "// the record of the present shape\n");
                Assert.Equal(record, made.Path);
                var after = File.ReadAllText(checkFile);
                Assert.Contains("if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;", after, StringComparison.Ordinal);
                Assert.DoesNotContain("leaveProblem", after, StringComparison.Ordinal);
                Assert.Equal(requestText, File.ReadAllText(requestFile)); // already of the present shape
                // A record file that is there is never written over.
                Assert.Equal(record, writer.WriteRecord(design, "Leave", _ => "// another\n").Path);
                Assert.Equal("// the record of the present shape\n", File.ReadAllText(record).TrimStart('﻿'));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void A_first_shape_record_and_the_code_using_it_are_brought_to_the_plain_shape_together_or_not_at_all()
        {
            var root = Path.Combine(Path.GetTempPath(), "arvord-tests", "post-work-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var writer = new ProcessCodeFileWriter(root, new PageFileStore(root));
                var request = new TemplateWorkflowStep { Id = Request, Name = "Request" };
                var check = new TemplateWorkflowStep { Id = Check, Name = "Check" };
                var design = new TemplateWorkflow { Id = Guid.NewGuid(), Name = "Leaves", TemplateWorkflowSteps = [request, check] };
                Func<string, IReadOnlyList<string>> start = row => Line(row, "StartDate", "Start");
                Assert.Null(writer.UpgradeRecord(design, "Leave").Error); // no record file: nothing to bring
                // The first shape on disk: its record file, and the two steps' blocks written for it.
                Assert.Null(writer.WritePostWork(design, [new PostWorkChange(request, "Leave", "Start", start)]).Error);
                var requestFile = writer.FindStepCode(Request, exit: true)!;
                var folder = Path.GetDirectoryName(Path.GetDirectoryName(requestFile))!;
                var record = Path.Combine(folder, "Saves", "LeaveRecord.cs");
                Directory.CreateDirectory(Path.GetDirectoryName(record)!);
                File.WriteAllText(record, RecordCodeTests.FirstShapeRecord("App.Processes.Leaves", "Leave",
                    ["if (leave.StartDate == default) return \"Start date must be filled.\";"]));
                File.WriteAllText(requestFile, File.ReadAllText(requestFile)
                    .Replace(DataCode.SaveLines("Leave", "leave").Single(), string.Join("\n            ", DataCode.SaveLines("Leave", "leave", savesASentence: true)),
                        StringComparison.Ordinal));
                Assert.Null(writer.WritePostWork(design, [new PostWorkChange(check, "Leave", "Start", start)]).Error);
                var checkFile = writer.FindStepCode(Check, exit: true)!;
                // An action's own code that takes Save's answer as a sentence: the designer did not write it.
                var action = Path.Combine(folder, "Saves", "OnRequestReject.cs");
                File.WriteAllText(action, string.Join("\n",
                [
                    "namespace App.Processes.Leaves",
                    "{",
                    "    public sealed partial class LeavesProcess",
                    "    {",
                    "        public ActionResult OnRequestReject(ActionRequest<LeavesFormData> request)",
                    "        {",
                    "            var leave = LeaveRecord.Open(request.Context);",
                    "            if (LeaveRecord.Save(request.Context, leave) is string problem) return ActionResult.Reject(problem);",
                    "            return ActionResult.Continue();",
                    "        }",
                    "    }",
                    "}",
                    ""
                ]));
                string[] Files() => [File.ReadAllText(record), File.ReadAllText(requestFile), File.ReadAllText(checkFile), File.ReadAllText(action)];
                var before = Files();

                // Not all of it can go: nothing changes, and the line is named with what to write there.
                var refused = writer.UpgradeRecord(design, "Leave");

                Assert.False(refused.Done);
                Assert.Contains("Nothing was changed", refused.Error, StringComparison.Ordinal);
                Assert.Contains("Leaves/Saves/OnRequestReject.cs:8", refused.Error, StringComparison.Ordinal);
                Assert.Contains("if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;", refused.Error, StringComparison.Ordinal);
                Assert.Equal(before, Files());

                // Written so by the developer: the record file and both blocks follow, the action's line as the developer wrote it.
                File.WriteAllText(action, before[3].Replace("is string problem) return ActionResult.Reject(problem);",
                    "is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);", StringComparison.Ordinal));
                var done = writer.UpgradeRecord(design, "Leave");

                Assert.True(done.Done);
                Assert.Null(done.Error);
                Assert.False(DataCode.SavesASentence(File.ReadAllLines(record)));
                Assert.Contains("return NotSaved(\"Start date must be filled.\");", File.ReadAllText(record), StringComparison.Ordinal);
                foreach (var file in new[] { requestFile, checkFile })
                {
                    var text = File.ReadAllText(file);
                    Assert.Contains(DataCode.SaveLines("Leave", "leave").Single(), text, StringComparison.Ordinal);
                    Assert.DoesNotContain("leaveProblem", text, StringComparison.Ordinal);
                    Assert.Contains(DataCode.PostWorkComment("Leave"), text, StringComparison.Ordinal);
                }
                Assert.Contains("is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);", File.ReadAllText(action), StringComparison.Ordinal);
                // Brought once: nothing more to do.
                Assert.Equal(new RecordUpgradeResult(false, null), writer.UpgradeRecord(design, "Leave"));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
