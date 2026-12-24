using App.Application.Features.Designer;
using App.Application.Features.Pages;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Hooks;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// A process's code when an administrator cancels it ([Cancelled], SDK 1.17; BackEnd/CLAUDE.md "Process data and product
    /// tables"): it runs for the process and for each running sub-process cancelled with it (told so), in the cancel's one
    /// transaction - what it writes is kept with the cancel; when it refuses, nothing is cancelled, nothing it wrote is kept,
    /// and the administrator gets its message. A process without such code is cancelled as before (EngineTests).
    /// </summary>
    public sealed class CancelCodeTests
    {
        // The Hooks process's notes about one process (its read-only command, run from its start page).
        private static async Task<List<string>> NotesAsync(Person person, Guid instanceId) =>
            (await person.Api.Post<List<string>>($"api/Processes/{HooksProcess.Id}/Commands/notes",
                new PageCallRequest(null, new() { ["instance"] = JsonSerializer.SerializeToElement(instanceId.ToString()) }))).Ok();

        private static async Task<string> StatusAsync(ApiHost host, Person person, Guid instanceId) =>
            (await person.FlowAsync(await host.NumberOfAsync(instanceId))).Ok().Status;

        [Theory, ClassData(typeof(Engines))]
        public async Task The_cancel_code_runs_in_the_cancel_and_what_it_writes_is_kept(string engine)
        {
            var host = await Hosts.For(engine);
            var hooks = await CodedDesigns.HooksAsync(host);
            var admin = await host.Admin();
            var initiator = await host.NewPersonAsync(null);
            var started = await initiator.StartAsync(hooks.Process, "Send");

            (await admin.Api.Post<JsonElement>($"api/ProcessMonitor/{started.InstanceId}/Cancel")).Ok();

            Assert.Equal("Cancelled", await StatusAsync(host, initiator, started.InstanceId));
            var note = Assert.Single(await NotesAsync(initiator, started.InstanceId));
            Assert.Equal($"cancelled {HooksProcess.Mark(started.InstanceId)} itself by {admin.Id:N}", note);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_cancel_the_code_refuses_cancels_nothing_and_keeps_nothing_it_wrote(string engine)
        {
            var host = await Hosts.For(engine);
            var hooks = await CodedDesigns.HooksAsync(host);
            var admin = await host.Admin();
            var refuser = await host.NewPersonAsync(null, "Refuser");
            var started = await refuser.StartAsync(hooks.Process, "Send");

            var refused = (await admin.Api.Post<JsonElement>($"api/ProcessMonitor/{started.InstanceId}/Cancel")).Refused(HttpStatusCode.BadRequest);

            Assert.Contains("Return the parts first.", refused);
            Assert.Equal("Running", await StatusAsync(host, refuser, started.InstanceId));
            Assert.Empty(await NotesAsync(refuser, started.InstanceId));
            // Its task still waits for the reviewer.
            Assert.NotNull(await hooks.Reviewer.WaitingAsync(started.InstanceId, "Review"));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_sub_process_cancelled_with_its_parent_runs_its_cancel_code_too(string engine)
        {
            var host = await Hosts.For(engine);
            var hooks = await CodedDesigns.HooksAsync(host);
            var admin = await host.Admin();
            var initiator = await host.NewPersonAsync(null);
            var parent = await ParentOfHooksAsync(host, admin, hooks);

            var started = await initiator.StartAsync(parent, "Send");
            var sub = Assert.Single((await initiator.FlowAsync(await host.NumberOfAsync(started.InstanceId))).Ok().Family.SubProcesses);
            (await admin.Api.Post<JsonElement>($"api/ProcessMonitor/{started.InstanceId}/Cancel")).Ok();

            Assert.Equal("Cancelled", await StatusAsync(host, admin, sub.InstanceId));
            var note = Assert.Single(await NotesAsync(admin, sub.InstanceId));
            Assert.StartsWith($"cancelled {HooksProcess.Mark(sub.InstanceId)} with parent", note);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_sub_process_refusing_its_cancel_keeps_its_parent_running(string engine)
        {
            var host = await Hosts.For(engine);
            var hooks = await CodedDesigns.HooksAsync(host);
            var admin = await host.Admin();
            var refuser = await host.NewPersonAsync(null, "Refuser");
            var parent = await ParentOfHooksAsync(host, admin, hooks);

            // The sub-process starts on behalf of the person whose action led to its step: the parent's initiator.
            var started = await refuser.StartAsync(parent, "Send");
            var sub = Assert.Single((await refuser.FlowAsync(await host.NumberOfAsync(started.InstanceId))).Ok().Family.SubProcesses);
            var refused = (await admin.Api.Post<JsonElement>($"api/ProcessMonitor/{started.InstanceId}/Cancel")).Refused(HttpStatusCode.BadRequest);

            Assert.Contains(refused, e => e.Contains($"No. {sub.RequestNumber}") && e.Contains("Return the parts first."));
            Assert.Equal("Running", await StatusAsync(host, admin, started.InstanceId));
            Assert.Equal("Running", await StatusAsync(host, admin, sub.InstanceId));
        }

        // "Send" opens "Make" for the administrator, which starts the Hooks process as its sub-process.
        private static async Task<ProcessDesign> ParentOfHooksAsync(ApiHost host, Person admin, HooksSetup hooks)
        {
            var parent = await (await ProcessDesign.CreateAsync(admin, "Order")).AddActionAsync("Start", "Send");
            await parent.AddPathToNewStepAsync("Start", "Send", "Make", Who.Person(admin.Id));
            await parent.AddActionAsync("Make", "Made");
            (await admin.Api.Post<DesignDto>($"api/Design/Steps/{parent.Step("Make").TemplateStepId}/SubProcesses", new AddSubProcessRequest(hooks.Process.Id))).Ok();
            await (await parent.ReloadAsync()).GoLiveAsync();
            return parent;
        }
    }
}
