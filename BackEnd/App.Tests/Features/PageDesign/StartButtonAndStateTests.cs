using App.Application.Features.Pages;
using App.Application.Features.ProcessStart;
using App.Application.Features.Reports;
using App.Application.Features.Tasks;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Hooks;
using System.Text.Json;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// What a process's pages show from its code (SDK 1.17; BackEnd/CLAUDE.md "Process data and product tables"): a start
    /// button ([StartButton]) is on the process's pages - its start form and its task pages - only for whoever may start the
    /// process it starts, with the target field each of the page's fields fills; a state in a list cell (CellState) reaches
    /// the page as { text, tone, detail } with the tone by its name, and a download writes its text.
    /// </summary>
    public sealed class StartButtonAndStateTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task A_start_button_shows_only_to_whoever_may_start_its_process(string engine)
        {
            var host = await Hosts.For(engine);
            var hooks = await CodedDesigns.HooksAsync(host);
            var someone = await host.NewPersonAsync(null);

            var form = (await hooks.Starter.Api.Get<StartFormDto>($"api/Processes/{hooks.Process.Id}/StartForm")).Ok();
            var button = Assert.Single(form.StartButtons);
            Assert.Equal(("New target", hooks.Target.Id), (button.Label, button.ProcessId));
            Assert.Null(button.When);
            var fill = Assert.Single(button.Fills);
            Assert.Equal((Guid.Parse(TargetProcess.TitleId), (Guid?)null, HooksProcess.SubjectId), (fill.FieldId, fill.ColumnId, fill.From));
            Assert.Empty((await someone.Api.Get<StartFormDto>($"api/Processes/{hooks.Process.Id}/StartForm")).Ok().StartButtons);

            // The process's task pages carry them too, for the same people.
            var started = await hooks.Starter.StartAsync(hooks.Process, "Send");
            var page = (await hooks.Starter.Api.Get<TaskDto>($"api/Tasks/Process?id={started.InstanceId}")).Ok();
            Assert.Equal(hooks.Target.Id, Assert.Single(page.StartButtons).ProcessId);
            Assert.Empty((await hooks.Reviewer.Api.Get<TaskDto>($"api/Tasks/{page.StepId}")).Ok().StartButtons);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_state_in_a_list_cell_reaches_the_page_as_text_tone_and_detail(string engine)
        {
            var host = await Hosts.For(engine);
            var hooks = await CodedDesigns.HooksAsync(host);
            var someone = await host.NewPersonAsync(null);

            var rows = (await someone.Api.Post<JsonElement>($"api/Processes/{hooks.Process.Id}/Commands/states", new PageCallRequest(null, null))).Ok();
            var row = Assert.Single(rows.EnumerateArray());
            var where = row.GetProperty("where");
            Assert.Equal("Waiting for approval", where.GetProperty("text").GetString());
            Assert.Equal("waiting", where.GetProperty("tone").GetString());
            Assert.Equal("Approval - waits for Priya Nair", where.GetProperty("detail").GetString());
            var last = row.GetProperty("last");
            Assert.Equal(("Received", "done", JsonValueKind.Null),
                (last.GetProperty("text").GetString(), last.GetProperty("tone").GetString(), last.GetProperty("detail").ValueKind));

            // A download writes the state's text.
            var file = await someone.Api.Post<JsonElement>($"api/Processes/{hooks.Process.Id}/Export",
                new ExportReportRequest("states", ["Name", "Where"], null, "CSV", null, null));
            Assert.True(file.IsSuccess, file.Body);
            Assert.Contains("Waiting for approval", file.Body);
        }
    }
}
