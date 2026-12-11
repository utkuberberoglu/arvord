using App.Application.Features.PageDesigner;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Decisions;
using App.Tests.Code.Leaves;
using App.Tests.Code.Shared;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// The columns a table has, as the page designer's Data panel gives them (FrontEnd/CLAUDE.md "Data panel": "Add column…"
    /// lists them above the new ones; owner's request 2026-12-01): a column of the process's own tables, and of a shared
    /// module's, says the table it points to - a [References] column, or the key column of a navigation -, the length of its
    /// text and whether it is required. Required is NOT NULL, what the dialog's Required tick writes (a type without "?").
    /// </summary>
    public sealed class TableColumnTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task A_tables_columns_say_what_they_point_to_their_length_and_whether_they_are_required(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var decisions = await CodedDesigns.DecisionsAsync(host);
            var leaves = await CodedDesigns.LeavesAsync(host);

            var tables = (await admin.Api.Get<PageDesignDto>($"api/PageDesign/{decisions.Id}")).Ok().DataTables;
            var decision = Assert.Single(tables, t => t.IsOwn && t.Name == nameof(Decision)).Columns;
            Says(decision, nameof(Decision.RequestId), "WorkflowInstance", null, required: false);
            Says(decision, nameof(Decision.DayCount), null, null, required: true);
            Says(decision, nameof(Decision.Note), null, 200, required: false);
            Says(decision, nameof(Decision.Id), null, null, required: true);
            var note = Assert.Single(tables, t => t.IsShared && t.Name == nameof(SharedNote)).Columns;
            Says(note, nameof(SharedNote.Text), null, 100, required: true);

            tables = (await admin.Api.Get<PageDesignDto>($"api/PageDesign/{leaves.Id}")).Ok().DataTables;
            var absence = Assert.Single(tables, t => t.IsOwn && t.Name == nameof(Absence)).Columns;
            Says(absence, nameof(Absence.KindId), nameof(LeaveKind), null, required: true);
            Says(absence, nameof(Absence.Who), null, 100, required: true);
        }

        private static void Says(List<DataColumnDto> columns, string name, string? references, int? length, bool required)
        {
            var column = Assert.Single(columns, c => c.Name == name);
            Assert.Equal(references, column.References);
            Assert.Equal(length, column.Length);
            Assert.Equal(required, column.IsRequired);
        }
    }
}
