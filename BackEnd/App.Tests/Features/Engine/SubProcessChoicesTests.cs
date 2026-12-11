using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.InstanceFlow.Dto;
using App.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// Sub-processes, the parent design's two choices (BackEnd/CLAUDE.md "Sub-processes", user decisions 2026-11-15): a step
    /// can move on by itself once the sub-processes it started have all finished - it takes the action its design chose,
    /// credited to "Sub-processes", and not while one still runs; only a step that starts sub-processes can, and losing its
    /// last one it waits for a person again. A process whose start has several actions is started with the one the parent's
    /// design chose; until one is chosen the designer says so, and an action chosen there cannot be deleted. The flow page
    /// counts a step's sub-processes and how many have finished.
    /// </summary>
    public sealed class SubProcessChoicesTests
    {
        // A process to be started as a sub-process: "Send" opens "Do" for the worker, who finishes it with "Done".
        private static async Task<ProcessDesign> ChildAsync(Person admin, Person worker, params string[] moreStarts)
        {
            var child = await (await ProcessDesign.CreateAsync(admin, "Child " + ApiHost.Unique())).AddActionAsync("Start", "Send");
            await child.AddPathToNewStepAsync("Start", "Send", "Do", Who.Person(worker.Id));
            await child.AddActionAsync("Do", "Done");
            foreach (var start in moreStarts)
            {
                await child.AddActionAsync("Start", start);
                await child.AddPathToNewStepAsync("Start", start, $"After {start}", Who.Person(worker.Id));
                await child.AddActionAsync($"After {start}", "Done");
            }
            await child.GoLiveAsync();
            return child;
        }

        // "Send" opens "Wait" for the approver, which starts the child and has the action "Continue" (it ends the branch).
        private static async Task<ProcessDesign> ParentAsync(Person admin, Person approver, ProcessDesign child)
        {
            var parent = await (await ProcessDesign.CreateAsync(admin, "Parent " + ApiHost.Unique())).AddActionAsync("Start", "Send");
            await parent.AddPathToNewStepAsync("Start", "Send", "Wait", Who.Person(approver.Id));
            await parent.AddActionAsync("Wait", "Continue");
            (await admin.Api.Post<DesignDto>($"api/Design/Steps/{parent.Step("Wait").TemplateStepId}/SubProcesses", new AddSubProcessRequest(child.Id))).Ok();
            return await parent.ReloadAsync();
        }

        private static FlowNodeDto Node(InstanceFlowDto flow, string name) => flow.Nodes.Single(n => n.Name == name);

        [Theory, ClassData(typeof(Engines))]
        public async Task A_step_moves_on_by_itself_once_its_sub_processes_have_all_finished(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var worker = await host.NewPersonAsync(null, "Worker");
            var approver = await host.NewPersonAsync(null, "Approver");
            var initiator = await host.NewPersonAsync(null);
            var child = await ChildAsync(admin, worker);
            var parent = await ParentAsync(admin, approver, child);
            var continueId = parent.Action("Wait", "Continue").ActionId;
            var design = (await admin.Api.Put<DesignDto>($"api/Design/Steps/{parent.Step("Wait").TemplateStepId}/SubProcessesDone", new SetSubProcessesDoneRequest(continueId))).Ok();
            Assert.Equal(continueId, design.Nodes.Single(n => n.Name == "Wait").SubProcessesDoneActionId);
            await parent.GoLiveAsync();

            var started = await initiator.StartAsync(parent, "Send");
            var number = await host.NumberOfAsync(started.InstanceId);
            var flow = (await initiator.FlowAsync(number)).Ok();
            var sub = Assert.Single(flow.Family.SubProcesses);
            Assert.Equal((1, 0), (Node(flow, "Wait").SubProcessesStarted, Node(flow, "Wait").SubProcessesFinished));
            var waitRow = Node(flow, "Wait").StepId!.Value;

            // While the sub-process runs the step is not due, and taking its action is refused.
            using (var scope = host.Services.CreateScope())
            {
                Assert.DoesNotContain(waitRow, await scope.ServiceProvider.GetRequiredService<ISubProcessSteps>().DueAsync());
                Assert.False((await scope.ServiceProvider.GetRequiredService<IWorkflowEngine>().SubProcessesDoneActAsync(waitRow)).Succeeded);
            }

            await worker.ActAsync((await worker.TaskAsync(sub.InstanceId, "Do")).StepId, "Done");

            using (var scope = host.Services.CreateScope())
                Assert.Contains(waitRow, await scope.ServiceProvider.GetRequiredService<ISubProcessSteps>().DueAsync());
            using (var scope = host.Services.CreateScope())
                Assert.True((await scope.ServiceProvider.GetRequiredService<IWorkflowEngine>().SubProcessesDoneActAsync(waitRow)).Succeeded);

            flow = (await initiator.FlowAsync(number)).Ok();
            Assert.Equal("Completed", flow.Status);
            Assert.Equal((1, 1), (Node(flow, "Wait").SubProcessesStarted, Node(flow, "Wait").SubProcessesFinished));
            var taken = flow.History.Single(h => h.Name == "Wait");
            Assert.Equal("Continue", taken.ActionName);
            Assert.Equal("Sub-processes", taken.ActedByName);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Only_a_step_that_starts_sub_processes_moves_on_by_itself_and_without_them_a_person_acts_again(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var worker = await host.NewPersonAsync(null, "Worker");
            var approver = await host.NewPersonAsync(null, "Approver");
            var child = await ChildAsync(admin, worker);
            var parent = await ParentAsync(admin, approver, child);
            var wait = parent.Step("Wait");
            var continueId = parent.Action("Wait", "Continue").ActionId;

            // A step without sub-processes cannot.
            await parent.AddActionAsync("Start", "Other");
            await parent.AddPathToNewStepAsync("Start", "Other", "Plain", Who.Person(approver.Id));
            await parent.AddActionAsync("Plain", "Go");
            var plain = parent.Step("Plain");
            var go = parent.Action("Plain", "Go").ActionId;
            Assert.NotEmpty((await admin.Api.Put<DesignDto>($"api/Design/Steps/{plain.TemplateStepId}/SubProcessesDone", new SetSubProcessesDoneRequest(go))).Refused(HttpStatusCode.BadRequest));
            // Another step's action cannot be it.
            Assert.NotEmpty((await admin.Api.Put<DesignDto>($"api/Design/Steps/{wait.TemplateStepId}/SubProcessesDone", new SetSubProcessesDoneRequest(go))).Refused(HttpStatusCode.BadRequest));

            (await admin.Api.Put<DesignDto>($"api/Design/Steps/{wait.TemplateStepId}/SubProcessesDone", new SetSubProcessesDoneRequest(continueId))).Ok();
            var relation = wait.SubProcesses.Single().Id;
            var design = (await admin.Api.Delete<DesignDto>($"api/Design/SubProcesses/{relation}")).Ok();
            Assert.Null(design.Nodes.Single(n => n.Name == "Wait").SubProcessesDoneActionId);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_process_that_starts_in_several_ways_is_started_with_the_action_the_parents_design_chose(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var worker = await host.NewPersonAsync(null, "Worker");
            var approver = await host.NewPersonAsync(null, "Approver");
            var initiator = await host.NewPersonAsync(null);
            var child = await ChildAsync(admin, worker, "Draft");
            var parent = await ParentAsync(admin, approver, child);
            var sub = parent.Step("Wait").SubProcesses.Single();
            Assert.Equal(2, sub.StartActions.Count);
            Assert.NotNull(sub.Problem);   // it starts in several ways: one must be chosen

            var draft = child.Action("Start", "Draft").ActionId;
            Assert.NotEmpty((await admin.Api.Put<DesignDto>($"api/Design/SubProcesses/{sub.Id}/StartAction",
                new SetSubProcessStartRequest(parent.Action("Wait", "Continue").ActionId))).Refused(HttpStatusCode.BadRequest));
            var design = (await admin.Api.Put<DesignDto>($"api/Design/SubProcesses/{sub.Id}/StartAction", new SetSubProcessStartRequest(draft))).Ok();
            var chosen = design.Nodes.Single(n => n.Name == "Wait").SubProcesses.Single();
            Assert.Equal(draft, chosen.StartActionId);
            Assert.Null(chosen.Problem);
            await parent.GoLiveAsync();

            // An action a parent starts it with is not deleted from its start.
            Assert.NotEmpty((await admin.Api.Delete<DesignDto>($"api/Design/Actions/{draft}")).Refused(HttpStatusCode.BadRequest));

            var started = await initiator.StartAsync(parent, "Send");
            var flow = (await initiator.FlowAsync(await host.NumberOfAsync(started.InstanceId))).Ok();
            var member = Assert.Single(flow.Family.SubProcesses);
            var childFlow = (await initiator.FlowAsync(member.RequestNumber)).Ok();
            Assert.Equal("Draft", childFlow.History.First(h => h.StepType == "Start").ActionName);
            Assert.NotNull(await worker.WaitingAsync(member.InstanceId, "After Draft"));
        }
    }
}
