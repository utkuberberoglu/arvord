using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Application.Features.Processes;
using App.Domain.Entities;
using CleanApp.API.Extensions;

namespace App.Tests.Rules
{
    /// <summary>
    /// The page designer's "Write to a table" (FrontEnd/CLAUDE.md "Data panel"; user decision 2026-11-28: what is written to a
    /// business table, and on which action, is the process developer's decision and lives in the action's code - Saves/,
    /// [Action]; the product only generates the starting code and never copies form data to a table by itself). Its third
    /// choice, "This process's row": on the action, the row of the table this process wrote - found by the table's reference
    /// to WorkflowInstance, whatever that column is named - gets the field's value, and nothing happens while the process has
    /// written none. It is one file per table and action, Saves/Update&lt;Table&gt;OfProcessOn&lt;Action&gt;.cs, apart from
    /// the read row's Update&lt;Table&gt;On&lt;Action&gt;.cs; it keeps its "// bpm:fields" line, and the next field written
    /// to that table on that action is one more line above it. A table without a reference to WorkflowInstance is refused,
    /// saying the line to add. A new row is linked to its process through the same reference, as before.
    /// </summary>
    public sealed class WriteToTableTests
    {
        private static readonly Guid Reject = Guid.Parse("5b0a3e8e-27e4-4b8f-9d0c-3f1b2a6c7d10");

        private static DataModelInfo Model(Type owner, string name)
        {
            var problems = new List<string>();
            var model = DataModels.Find(owner, problems).Single(m => m.Type.Name == name);
            Assert.Empty(problems);
            return model;
        }

        private static DataModelInfo Leave => Model(typeof(Writes.Leaves.LeavesOwner), "Leave");

        private static ProcessClassNames Names(string file) => new("App.Processes.Leaves", "LeavesProcess", "LeavesFormData", file);

        // The line a field adds to a row being updated: the product's one form for it (SaveLine).
        private static string Line(DataModelInfo model, string column, string fieldType) =>
            DataCode.SaveLine(column, fieldType, model.Columns.Single(c => c.Name == column), update: true);

        [Fact]
        public void This_processs_row_is_found_by_the_tables_reference_to_WorkflowInstance_whatever_its_name()
        {
            var absence = Model(typeof(Writes.Named.NamedOwner), "Absence");

            Assert.Equal("RequestId", DataCode.InstanceReference(absence)?.Property.Name);
            Assert.Null(DataCode.ProcessRowProblem(absence));
            Assert.Equal("WorkflowInstanceId", DataCode.InstanceReference(Leave)?.Property.Name);
            Assert.Null(DataCode.ProcessRowProblem(Leave));
        }

        [Fact]
        public void Its_code_updates_the_row_whose_instance_column_is_this_process_and_does_nothing_without_one()
        {
            var text = DataCode.SaveProcessRow(Names("UpdateLeaveOfProcessOnReject"), new DataTableInfo(typeof(Writes.Leaves.Leave), [], IsOwn: true),
                DataCode.InstanceReference(Leave)!, Reject, "Reject", Line(Leave, "DayCount", FieldDataTypes.Number));

            Assert.Contains($"[Action(\"{Reject}\")]", text);
            Assert.Contains("public ActionResult UpdateLeaveOfProcessOnReject(ActionRequest<LeavesFormData> request)", text);
            Assert.Contains("var process = request.Context.InstanceId;", text);
            Assert.Contains(".Where(r => r.WorkflowInstanceId == process)", text);
            Assert.Contains("var row = request.Context.Data.Set<Leave>().Find(id);", text);
            Assert.Contains("return ActionResult.Continue(); // this process has not written its row yet", text);
            Assert.Contains("request.Context.Data.Set<Leave>().Update(row);", text);
            var lines = text.Split('\n').Select(l => l.Trim()).ToList();
            var value = lines.IndexOf("row.DayCount = (int?)request.Form.DayCount ?? row.DayCount;");
            var marker = lines.IndexOf(DataCode.SaveMarker);
            Assert.True(value >= 0 && marker == value + 1, "The field's line comes first, the marker right under it.");
            Assert.True(marker < lines.FindIndex(l => l.EndsWith(".Update(row);", StringComparison.Ordinal)), "The row is written after the fields.");
        }

        [Fact]
        public void Its_file_is_one_per_table_and_action_apart_from_the_read_rows()
        {
            Assert.Equal("UpdateLeaveOfProcessOnReject", DataCode.SaveFile("Leave", "Reject", updateReadRow: false, updateProcessRow: true));
            Assert.Equal("UpdateLeaveOnReject", DataCode.SaveFile("Leave", "Reject", updateReadRow: true, updateProcessRow: false));
            Assert.Equal("SaveLeaveOnReject", DataCode.SaveFile("Leave", "Reject", updateReadRow: false, updateProcessRow: false));
        }

        [Fact]
        public void A_second_field_on_the_same_action_is_one_more_line_above_the_marker()
        {
            var root = Path.Combine(Path.GetTempPath(), "arvord-tests", "write-to-table-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var writer = new ProcessCodeFileWriter(root, new PageFileStore(root));
                var design = new TemplateWorkflow { Id = Guid.NewGuid(), Name = "Leaves" };
                var table = new DataTableInfo(typeof(Writes.Leaves.Leave), [], IsOwn: true);
                var file = DataCode.SaveFile("Leave", "Reject", updateReadRow: false, updateProcessRow: true);
                string Write(string line)
                {
                    var written = writer.WriteOrExtend(design, ProcessCodeFolders.Saves, file,
                        names => DataCode.SaveProcessRow(names, table, DataCode.InstanceReference(Leave)!, Reject, "Reject", line), DataCode.SaveMarker, line);
                    Assert.Null(written.Error);
                    return written.Path!;
                }

                var days = Line(Leave, "DayCount", FieldDataTypes.Number);
                var note = Line(Leave, "Note", FieldDataTypes.Text);
                var path = Write(days);
                Assert.Equal(path, Write(note));

                Assert.Equal(file + ".cs", Path.GetFileName(path));
                Assert.Equal(ProcessCodeFolders.Saves, Path.GetFileName(Path.GetDirectoryName(path)));
                var lines = File.ReadAllLines(path).Select(l => l.Trim()).ToList();
                Assert.Single(lines, l => l == DataCode.SaveMarker);
                Assert.Single(lines, l => l.StartsWith("[Action(", StringComparison.Ordinal));
                Assert.Equal(lines.IndexOf(days) + 1, lines.IndexOf(note));
                Assert.Equal(lines.IndexOf(note) + 1, lines.IndexOf(DataCode.SaveMarker));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void A_table_without_a_reference_to_WorkflowInstance_is_refused_saying_the_line_to_add()
        {
            // A reference to another product table does not hold the process.
            var note = Model(typeof(Writes.Notes.NotesOwner), "Note");

            Assert.Null(DataCode.InstanceReference(note));
            var problem = DataCode.ProcessRowProblem(note);
            Assert.NotNull(problem);
            Assert.StartsWith("Note has no column that holds its process.", problem, StringComparison.Ordinal);
            Assert.EndsWith("[References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid? WorkflowInstanceId { get; set; }", problem, StringComparison.Ordinal);
            // The line it names is one the rule then finds (the Leave model holds exactly it).
            Assert.Equal(typeof(Guid?), DataCode.InstanceReference(Leave)!.Property.PropertyType);
        }

        [Fact]
        public void A_new_row_is_still_linked_to_its_process_by_the_same_reference()
        {
            var line = DataCode.SaveLine("DayCount", FieldDataTypes.Number, Leave.Columns.Single(c => c.Name == "DayCount"), update: false);
            var text = DataCode.SaveNew(Names("SaveLeaveOnReject"), Leave, Reject, "Reject", line);

            Assert.Contains("WorkflowInstanceId = request.Context.InstanceId, // this process", text);
            Assert.Contains("request.Context.Data.Set<Leave>().Add(new Leave", text);
            Assert.Contains(DataCode.SaveMarker, text);
        }
    }
}

// The models the rules are checked on: each namespace is one owner's (a class that is not a [Process], so the tests' API
// never loads them).

namespace App.Tests.Rules.Writes.Leaves
{
    using App.Sdk;

    public sealed class LeavesOwner;

    /// <summary>A leave of one process: WorkflowInstanceId holds it - the line "Add column…" writes for a Reference to WorkflowInstance.</summary>
    [DataModel("0d7c4f61-6a2b-4b8e-9f3e-2c5d8a1b7e40")]
    public sealed class Leave
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid? WorkflowInstanceId { get; set; }
        public int DayCount { get; set; }
        public string? Note { get; set; }
    }
}

namespace App.Tests.Rules.Writes.Named
{
    using App.Sdk;

    public sealed class NamedOwner;

    /// <summary>An absence whose process is held under another name.</summary>
    [DataModel("8e2b6d14-3f7a-4c59-b1d2-6a9e0f4c3b27")]
    public sealed class Absence
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid RequestId { get; set; }
    }
}

namespace App.Tests.Rules.Writes.Notes
{
    using App.Sdk;

    public sealed class NotesOwner;

    /// <summary>A note that points to a person, not to a process.</summary>
    [DataModel("c41f9a07-5e3d-4b26-8a1c-7d2e6b0f9a53")]
    public sealed class Note
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.User))] public Guid? UserId { get; set; }
        public string? Text { get; set; }
    }
}
