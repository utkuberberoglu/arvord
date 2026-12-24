using App.Application.Features.Designer;
using App.Application.Features.ProcessStart;
using App.Application.Features.TemplateWorkflowTransitions;
using App.Application.Features.TemplateWorkflowTransitions.Create;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.RowReports;
using System.Text.Json;

namespace App.Tests.Features.Designer
{
    /// <summary>
    /// Making a new process and its versions (BackEnd/CLAUDE.md "Design / runtime split", "Versions", "Reports", "Background
    /// processes"): a new process has a Start step open to everyone and is On design; a version is saved only from a design
    /// without errors, an unchanged design gets no new number, a saved version is not in use until chosen; Active takes new
    /// processes, Passive takes none but the running ones finish, each with the version it started on; a step a version uses
    /// cannot be deleted; a report takes no actions and is never started; a report may be a background process too - not in
    /// the menu, opened from a row button (2026-11-25); a path an action takes may lead back to its own step, made or moved
    /// there, and an automatic path may not (2026-12-01).
    /// </summary>
    public sealed class DesignerTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task A_new_process_has_a_start_step_open_to_everyone_and_is_on_design(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await ProcessDesign.CreateAsync(await host.Admin(), "Leave");
            var start = Assert.Single(process.Design.Nodes);
            Assert.Equal("Start", start.StepType);
            Assert.Equal("Everyone", Assert.Single(start.Assignees).Type);
            Assert.Equal("OnDesign", process.Design.State.Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_process_on_design_cannot_be_started(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await (await ProcessDesign.CreateAsync(await host.Admin(), "Draft")).AddActionAsync("Start", "Send");
            var person = await host.NewPersonAsync(null);
            Assert.False((await person.TryStartAsync(process, "Send")).IsSuccess, "nothing starts before the process goes live");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Saving_an_unchanged_design_makes_no_new_version(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await (await ProcessDesign.CreateAsync(await host.Admin(), "Steady")).AddActionAsync("Start", "Send");
            (await process.TrySaveVersionAsync()).Ok();
            (await process.TrySaveVersionAsync()).Ok();
            Assert.Single((await process.VersionsAsync()).Versions);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_new_version_is_not_in_use_until_it_is_chosen(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await (await ProcessDesign.CreateAsync(await host.Admin(), "Growing")).AddActionAsync("Start", "Send");
            var first = await process.GoLiveAsync();
            await process.AddActionAsync("Start", "Send urgently");
            (await process.TrySaveVersionAsync()).Ok();
            var versions = await process.VersionsAsync();
            Assert.Equal(2, versions.Versions.Count);
            Assert.Equal(first.Label, versions.State.CurrentVersion);
            Assert.Equal("v2", versions.State.LatestVersion);
            Assert.True(versions.Versions.Single(v => v.Id == first.Id).IsActive);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_design_whose_start_reaches_nobody_is_not_saved_as_a_version(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await (await ProcessDesign.CreateAsync(await host.Admin(), "Closed")).AddActionAsync("Start", "Send");
            await process.AssignAsync("Start");
            var refused = await process.TrySaveVersionAsync();
            Assert.False(refused.IsSuccess, "a faulty design is not saved as a version");
            Assert.NotEmpty((await process.ReloadAsync()).Design.Problems.Where(p => !p.IsWarning));
            Assert.Empty((await process.VersionsAsync()).Versions);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_step_a_saved_version_uses_cannot_be_deleted_but_one_no_version_has_can(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var process = await (await (await ProcessDesign.CreateAsync(admin, "Kept")).AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Initiator);
            await process.AddActionAsync("Review", "Approve");
            await process.GoLiveAsync();
            var refused = await admin.Api.Delete<DesignDto>($"api/Design/Steps/{process.Step("Review").TemplateStepId}");
            Assert.False(refused.IsSuccess, "a step in a version stays");
            Assert.Contains(refused.Errors, e => e.Contains("v1", StringComparison.OrdinalIgnoreCase));

            await process.AddActionAsync("Review", "Escalate");
            await process.AddPathToNewStepAsync("Review", "Escalate", "Extra", Who.Initiator);
            (await admin.Api.Delete<DesignDto>($"api/Design/Steps/{process.Step("Extra").TemplateStepId}")).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_path_an_action_takes_may_lead_back_to_its_own_step_and_an_automatic_one_may_not(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var process = await (await (await ProcessDesign.CreateAsync(admin, "Rounds")).AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Initiator);
            await process.AddActionAsync("Review", "Again");
            await process.AddActionAsync("Review", "Done");
            var review = process.Step("Review").TemplateStepId;
            Guid PathOf(string action) => process.Design.Edges.Single(e => e.ActionId == process.Action("Review", action).ActionId).TransitionId;

            // Made there: an action's path to its own step.
            await process.AddPathAsync("Review", "Again", "Review");
            Assert.Equal(review, process.Design.Edges.Single(e => e.TransitionId == PathOf("Again")).ToStepId);
            // Moved there: a path's end dropped on the step it leaves.
            await process.AddPathAsync("Review", "Done", "Start");
            var moved = PathOf("Done");
            await process.ReloadAsync();
            (await admin.Api.Put<DesignDto>($"api/Design/Paths/{moved}", new MovePathRequest(review))).Ok();
            Assert.Equal(review, (await process.ReloadAsync()).Design.Edges.Single(e => e.TransitionId == moved).ToStepId);
            Assert.DoesNotContain((await process.ReloadAsync()).Design.Problems, p => p.TransitionId == moved && !p.IsWarning);

            // An automatic path (no action) back to its own step is refused, with the reason.
            var automatic = await admin.Api.Post<JsonElement>("api/TemplateWorkflowTransitions",
                new CreateTemplateWorkflowTransitionRequest(Guid.NewGuid(), review, review, DateTime.UtcNow, null));
            Assert.False(automatic.IsSuccess, "an automatic path back to its own step would only go round");
            Assert.Contains(automatic.Errors, e => e == TemplateWorkflowTransitionService.AutomaticLoop);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_stopped_process_takes_no_new_ones_and_a_running_one_still_finishes(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Purchasing");
            var process = await (await (await (await ProcessDesign.CreateAsync(await host.Admin(), "Order"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(team.Manager.Id)))
                .AddActionAsync("Review", "Approve");
            await process.GoLiveAsync();
            var running = await team.Member.StartAsync(process, "Send");

            (await process.TrySetStateAsync("Passive", null)).Ok();
            Assert.False((await team.Member.TryStartAsync(process, "Send")).IsSuccess, "a stopped process takes no new ones");

            var task = await team.Manager.TaskAsync(running.InstanceId, "Review");
            Assert.Equal("Completed", (await team.Manager.ActAsync(task.StepId, "Approve")).Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_running_process_finishes_with_the_version_it_started_on(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Travel");
            var process = await (await (await (await ProcessDesign.CreateAsync(await host.Admin(), "Trip"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(team.Manager.Id)))
                .AddActionAsync("Review", "Approve");
            await process.GoLiveAsync();
            var onFirst = await team.Member.StartAsync(process, "Send");

            await process.AddPathToNewStepAsync("Review", "Approve", "Book", Who.Initiator);
            await process.AddActionAsync("Book", "Done");
            await process.GoLiveAsync();
            var onSecond = await team.Member.StartAsync(process, "Send");

            var first = await team.Manager.TaskAsync(onFirst.InstanceId, "Review");
            Assert.Equal("Completed", (await team.Manager.ActAsync(first.StepId, "Approve")).Status);
            var second = await team.Manager.TaskAsync(onSecond.InstanceId, "Review");
            Assert.Equal("Running", (await team.Manager.ActAsync(second.StepId, "Approve")).Status);
            Assert.NotNull(await team.Member.WaitingAsync(onSecond.InstanceId, "Book"));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_report_takes_no_actions_and_is_never_started(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var report = await ProcessDesign.CreateAsync(admin, "Stock report", isReport: true);
            var refused = await admin.Api.Post<DesignDto>($"api/Design/Steps/{report.Start.TemplateStepId}/Actions", new SaveActionRequest("Send"));
            Assert.False(refused.IsSuccess, "a report gets no actions");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_report_may_be_a_background_process_too_and_is_then_not_in_the_menu(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var report = await ProcessDesign.CreateAsync(admin, "Item history", isReport: true, isBackground: true);
            Assert.True(report.Design.IsReport);
            var listed = Assert.Single((await admin.Api.Get<List<DesignSummaryDto>>("api/Design/Processes")).Ok(), p => p.Id == report.Id);
            Assert.True(listed.IsReport && listed.IsBackground, "it keeps both kinds");
            await report.GoLiveAsync();
            // An administrator's menu has every process but the background ones.
            Assert.DoesNotContain(report.Id, await MenuOfAsync(admin));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_background_report_is_opened_from_a_row_button_with_the_row_filled_in(string engine)
        {
            var host = await Hosts.For(engine);
            var reports = await CodedDesigns.RowReportsAsync(host);
            var someone = await host.NewPersonAsync(null);

            // The button on the rows of the report that lists them, for whoever may open the report it opens.
            var items = (await someone.Api.Get<StartFormDto>($"api/Processes/{reports.Items.Id}/StartForm")).Ok();
            var button = Assert.Single(items.RowActions["items"]);
            Assert.Equal(("History", reports.History.Id), (button.Label, button.ProcessId));
            var fill = Assert.Single(button.Fills);
            Assert.Equal((Guid.Parse(ItemHistoryReport.CodeId), "Code"), (fill.FieldId, fill.From));

            // Followed, it opens the report with the row's value, as a report (Refresh, no actions).
            var values = JsonSerializer.Serialize(new Dictionary<string, string> { [ItemHistoryReport.CodeId] = "A-1" });
            var opened = (await someone.Api.Get<StartFormDto>($"api/Processes/{reports.History.Id}/StartForm?fill={Uri.EscapeDataString(values)}")).Ok();
            Assert.True(opened.IsReport);
            Assert.Empty(opened.Actions);
            Assert.Equal("A-1", Assert.Single(opened.Fields, f => f.FieldId == Guid.Parse(ItemHistoryReport.CodeId)).Value?.ToString());

            // Not in the menu of the person who may open it; the report whose rows open it is.
            var menu = await MenuOfAsync(someone);
            Assert.Contains(reports.Items.Id, menu);
            Assert.DoesNotContain(reports.History.Id, menu);
        }

        // The processes in the person's menu (GET api/Me).
        private static async Task<List<Guid>> MenuOfAsync(Person person) =>
            (await person.Api.Get<JsonElement>("api/Me")).Ok().GetProperty("processes").EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).ToList();
    }
}
