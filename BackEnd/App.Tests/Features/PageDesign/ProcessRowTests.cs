using App.Application.Features.PageDesigner;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Decisions;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// "Write to a table" → "This process's row" in the page designer (FrontEnd/CLAUDE.md "Data panel"; user decision 2026-11-28):
    /// the Data panel tells, for each of the process's own tables, whether that row can be written to it - it can when the
    /// table has a reference to WorkflowInstance (whatever the column is named); without one the choice is offered disabled
    /// with the sentence the backend refuses it with, naming the line to add. Shared and product tables are never written to.
    /// </summary>
    public sealed class ProcessRowTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task The_Data_panel_tells_which_own_tables_can_take_this_processs_row(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();

            var tables = (await admin.Api.Get<PageDesignDto>($"api/PageDesign/{process.Id}")).Ok().DataTables;

            var decision = Assert.Single(tables, t => t.IsOwn && t.Name == nameof(Decision));
            Assert.Null(decision.ProcessRowProblem);
            var remark = Assert.Single(tables, t => t.IsOwn && t.Name == nameof(Remark));
            Assert.NotNull(remark.ProcessRowProblem);
            Assert.StartsWith("Remark has no column that holds its process.", remark.ProcessRowProblem, StringComparison.Ordinal);
            Assert.Contains("[References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid? WorkflowInstanceId { get; set; }", remark.ProcessRowProblem, StringComparison.Ordinal);
            Assert.All(tables.Where(t => !t.IsOwn), t => Assert.Null(t.ProcessRowProblem));
        }
    }
}
