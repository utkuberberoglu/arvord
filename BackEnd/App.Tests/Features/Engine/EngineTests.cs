using System.Text.Json;
using App.Application.Features.Tasks;
using App.Testing;
using App.Tests.Code;
using System.Net;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// The process engine (BackEnd/CLAUDE.md "A step's life cycle", "Request read rule"): every path of an action opens a
    /// task (parallel branches); an action without a path ends its branch, and so does one whose paths' conditions all
    /// fail (2026-12-01); the process is Completed when no open task is left, also when the last tasks of two branches are
    /// taken at the same moment (calls on one process run one after another); a path back to Start opens the task for the
    /// initiator; a path an action takes back to its own step opens that step again, as a return (2026-12-01); actions
    /// hidden on the first visit or on a return, a return to Start in the very call that started the process included; one
    /// action per step - two at once, one wins; who may read a process; an administrator cancels; numbers come in order.
    /// </summary>
    public sealed class EngineTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task Every_path_of_an_action_opens_a_task_and_the_process_ends_when_none_is_left(string engine)
        {
            var host = await Hosts.For(engine);
            var legal = await host.NewPersonAsync(null, "Legal");
            var finance = await host.NewPersonAsync(null, "Finance");
            var process = await (await ProcessDesign.CreateAsync(await host.Admin(), "Contract")).AddActionAsync("Start", "Send");
            await process.AddPathToNewStepAsync("Start", "Send", "Legal check", Who.Person(legal.Id));
            await process.AddPathToNewStepAsync("Start", "Send", "Finance check", Who.Person(finance.Id));
            await process.AddActionAsync("Legal check", "Approve");
            await process.AddActionAsync("Finance check", "Approve");
            await process.GoLiveAsync();
            var initiator = await host.NewPersonAsync(null);

            var started = await initiator.StartAsync(process, "Send");
            Assert.Equal("Running", started.Status);
            var legalTask = await legal.TaskAsync(started.InstanceId, "Legal check");
            var financeTask = await finance.TaskAsync(started.InstanceId, "Finance check");

            Assert.Equal("Running", (await legal.ActAsync(legalTask.StepId, "Approve")).Status);
            Assert.Equal("Completed", (await finance.ActAsync(financeTask.StepId, "Approve")).Status);
            var flow = (await initiator.FlowAsync(await host.NumberOfAsync(started.InstanceId))).Ok();
            Assert.Equal("Completed", flow.Status);
            Assert.NotNull(flow.CompletedAt);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_last_tasks_of_two_branches_taken_at_the_same_moment_complete_the_process(string engine)
        {
            var host = await Hosts.For(engine);
            var legal = await host.NewPersonAsync(null, "Legal");
            var finance = await host.NewPersonAsync(null, "Finance");
            var process = await (await ProcessDesign.CreateAsync(await host.Admin(), "Contract")).AddActionAsync("Start", "Send");
            await process.AddPathToNewStepAsync("Start", "Send", "Legal check", Who.Person(legal.Id));
            await process.AddPathToNewStepAsync("Start", "Send", "Finance check", Who.Person(finance.Id));
            await process.AddActionAsync("Legal check", "Approve");
            await process.AddActionAsync("Finance check", "Approve");
            await process.GoLiveAsync();
            var initiator = await host.NewPersonAsync(null);
            var started = await initiator.StartAsync(process, "Send");
            var legalTask = await legal.TaskAsync(started.InstanceId, "Legal check");
            var financeTask = await finance.TaskAsync(started.InstanceId, "Finance check");

            // Whichever comes second waits for the first and sees the other branch done: the process ends with it.
            var answers = await Task.WhenAll(legal.TryActAsync(legalTask.StepId, "Approve"), finance.TryActAsync(financeTask.StepId, "Approve"));
            Assert.All(answers, a => Assert.True(a.IsSuccess, $"both actions are taken ({a.Status}: {string.Join("; ", a.Errors)})"));
            Assert.Equal("Completed", (await initiator.FlowAsync(await host.NumberOfAsync(started.InstanceId))).Ok().Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_start_reached_again_in_the_call_that_started_the_process_is_a_return(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await (await ProcessDesign.CreateAsync(await host.Admin(), "Bounce")).AddActionAsync("Start", "Send");
            await process.AddActionAsync("Start", "Send again", hideOnFirstVisit: true);
            // "Send" leads straight back to the start: the start opens again, in the call that started the process.
            await process.AddPathAsync("Start", "Send", "Start");
            await process.GoLiveAsync();

            var person = await host.NewPersonAsync(null);
            var started = await person.StartAsync(process, "Send");
            Assert.Equal("Running", started.Status);
            var back = await person.TaskAsync(started.InstanceId, "Start");
            var offered = (await person.Api.Get<TaskDto>($"api/Tasks/{back.StepId}")).Ok().Actions.Select(a => a.Name).ToList();
            Assert.Contains("Send again", offered);
            Assert.Equal("Completed", (await person.ActAsync(back.StepId, "Send again")).Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_path_an_action_takes_back_to_its_own_step_opens_that_step_again_as_a_return(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Counting");
            var process = await (await (await ProcessDesign.CreateAsync(await host.Admin(), "Count"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Count", Who.Person(team.Manager.Id));
            await process.AddActionAsync("Count", "Count more");
            await process.AddActionAsync("Count", "Recount only", hideOnFirstVisit: true);
            await process.AddActionAsync("Count", "Done");
            // The designer takes a path from an action back to the action's own step.
            await process.AddPathAsync("Count", "Count more", "Count");
            Assert.Equal(process.Step("Count").TemplateStepId,
                process.Design.Edges.Single(e => e.ActionId == process.Action("Count", "Count more").ActionId).ToStepId);
            await process.GoLiveAsync();

            var started = await team.Member.StartAsync(process, "Send");
            var first = await team.Manager.TaskAsync(started.InstanceId, "Count");
            Assert.DoesNotContain("Recount only", (await team.Manager.Api.Get<TaskDto>($"api/Tasks/{first.StepId}")).Ok().Actions.Select(a => a.Name));

            Assert.Equal("Running", (await team.Manager.ActAsync(first.StepId, "Count more")).Status);
            var second = await team.Manager.TaskAsync(started.InstanceId, "Count");
            Assert.NotEqual(first.StepId, second.StepId);
            Assert.Contains("Recount only", (await team.Manager.Api.Get<TaskDto>($"api/Tasks/{second.StepId}")).Ok().Actions.Select(a => a.Name));
            Assert.Equal("Completed", (await team.Manager.ActAsync(second.StepId, "Done")).Status);
            var flow = (await team.Member.FlowAsync(await host.NumberOfAsync(started.InstanceId))).Ok();
            Assert.Equal(2, flow.History.Count(h => h.Name == "Count"));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_action_whose_paths_conditions_all_fail_ends_its_branch_and_the_process_completes(string engine)
        {
            var host = await Hosts.For(engine);
            var gates = await CodedDesigns.GatesAsync(host);
            var person = await host.NewPersonAsync(null);

            // "Done" has one path, to Archive, whose condition never holds: the branch ends there (it used to refuse the action).
            var started = await person.StartAsync(gates, "Send");
            var review = await person.TaskAsync(started.InstanceId, "Review");
            Assert.Equal("Completed", (await person.ActAsync(review.StepId, "Done")).Status);
            Assert.Null(await person.WaitingAsync(started.InstanceId, "Archive"));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_conditional_path_back_to_its_own_step_goes_round_until_its_condition_fails(string engine)
        {
            var host = await Hosts.For(engine);
            var gates = await CodedDesigns.GatesAsync(host);
            var person = await host.NewPersonAsync(null);

            // "Again" leads back to Review while Review was not reached by "Again": once round, then the branch ends.
            var started = await person.StartAsync(gates, "Send");
            var first = await person.TaskAsync(started.InstanceId, "Review");
            Assert.Equal("Running", (await person.ActAsync(first.StepId, "Again")).Status);
            var second = await person.TaskAsync(started.InstanceId, "Review");
            Assert.NotEqual(first.StepId, second.StepId);
            Assert.Equal("Completed", (await person.ActAsync(second.StepId, "Again")).Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_start_action_without_a_path_completes_the_process_at_once(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await (await ProcessDesign.CreateAsync(await host.Admin(), "Note")).AddActionAsync("Start", "Save");
            await process.GoLiveAsync();
            Assert.Equal("Completed", (await (await host.NewPersonAsync(null)).StartAsync(process, "Save")).Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_path_back_to_start_opens_the_task_for_the_initiator(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Expenses");
            var process = await (await (await (await ProcessDesign.CreateAsync(await host.Admin(), "Expense"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(team.Manager.Id)))
                .AddActionAsync("Review", "Send back");
            await process.AddPathAsync("Review", "Send back", "Start");
            await process.AddActionAsync("Review", "Approve"); // a design needs a way to end
            await process.GoLiveAsync();

            var started = await team.Member.StartAsync(process, "Send");
            var review = await team.Manager.TaskAsync(started.InstanceId, "Review");
            await team.Manager.ActAsync(review.StepId, "Send back");
            var again = await team.Member.TaskAsync(started.InstanceId, "Start");
            Assert.Null(await team.Manager.WaitingAsync(started.InstanceId, "Start"));
            await team.Member.ActAsync(again.StepId, "Send");
            Assert.NotNull(await team.Manager.WaitingAsync(started.InstanceId, "Review"));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_action_hidden_on_the_first_visit_or_on_a_return_is_offered_only_then(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Hiring");
            var process = await (await (await ProcessDesign.CreateAsync(await host.Admin(), "Hire"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(team.Manager.Id));
            await process.AddActionAsync("Review", "Return");
            await process.AddActionAsync("Review", "First look only", hideOnRevisit: true);
            await process.AddActionAsync("Review", "Second look only", hideOnFirstVisit: true);
            await process.AddPathAsync("Review", "Return", "Start");
            await process.GoLiveAsync();

            var started = await team.Member.StartAsync(process, "Send");
            var first = await team.Manager.TaskAsync(started.InstanceId, "Review");
            var offered = (await team.Manager.Api.Get<TaskDto>($"api/Tasks/{first.StepId}")).Ok().Actions.Select(a => a.Name).ToList();
            Assert.Contains("First look only", offered);
            Assert.DoesNotContain("Second look only", offered);

            // the engine refuses a hidden action even when it is sent directly
            var hidden = process.Action("Review", "Second look only").ActionId;
            Assert.False((await team.Manager.Api.Post<TaskActedDto>($"api/Tasks/{first.StepId}/Actions",
                new ActOnTaskRequest(hidden, new Dictionary<Guid, object?>()))).IsSuccess, "a hidden action is refused");

            await team.Manager.ActAsync(first.StepId, "Return");
            await team.Member.ActAsync((await team.Member.TaskAsync(started.InstanceId, "Start")).StepId, "Send");
            var second = await team.Manager.TaskAsync(started.InstanceId, "Review");
            offered = (await team.Manager.Api.Get<TaskDto>($"api/Tasks/{second.StepId}")).Ok().Actions.Select(a => a.Name).ToList();
            Assert.Contains("Second look only", offered);
            Assert.DoesNotContain("First look only", offered);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_step_takes_one_action(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Approvals");
            var process = await (await (await (await ProcessDesign.CreateAsync(await host.Admin(), "Approval"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(team.Manager.Id)))
                .AddActionAsync("Review", "Approve");
            await process.AddActionAsync("Review", "Reject");
            await process.GoLiveAsync();
            var started = await team.Member.StartAsync(process, "Send");
            var task = await team.Manager.TaskAsync(started.InstanceId, "Review");
            await team.Manager.ActAsync(task.StepId, "Approve");
            Assert.False((await team.Manager.Api.Post<TaskActedDto>($"api/Tasks/{task.StepId}/Actions",
                new ActOnTaskRequest(process.Action("Review", "Reject").ActionId, new Dictionary<Guid, object?>()))).IsSuccess,
                "a done step takes no second action");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Two_people_acting_on_one_step_at_the_same_moment_one_wins(string engine)
        {
            var host = await Hosts.For(engine);
            var department = await host.NewDepartmentAsync("Desk");
            var position = await host.NewPositionAsync("Clerk", department.Id);
            var first = await host.NewPersonAsync(position.Id, "Ada");
            var second = await host.NewPersonAsync(position.Id, "Bo");
            var process = await (await (await (await ProcessDesign.CreateAsync(await host.Admin(), "Ticket"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Handle", Who.Position(position.Id)))
                .AddActionAsync("Handle", "Done");
            await process.GoLiveAsync();
            var started = await (await host.NewPersonAsync(null)).StartAsync(process, "Send");
            var step = (await first.TaskAsync(started.InstanceId, "Handle")).StepId;
            Assert.NotNull(await second.WaitingAsync(started.InstanceId, "Handle"));

            var answers = await Task.WhenAll(first.TryActAsync(step, "Done"), second.TryActAsync(step, "Done"));
            Assert.Single(answers, a => a.IsSuccess);
            Assert.Single(answers, a => a.Status == HttpStatusCode.Conflict);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Who_may_read_a_process_participants_their_managers_and_administrators(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Field");
            var reviewer = await host.NewPersonAsync(null, "Reviewer");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var process = await (await (await (await ProcessDesign.CreateAsync(await host.Admin(), "Visit"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(reviewer.Id)))
                .AddActionAsync("Review", "Approve");
            await process.GoLiveAsync();
            var started = await team.Member.StartAsync(process, "Send");
            var number = await host.NumberOfAsync(started.InstanceId);

            (await team.Member.FlowAsync(number)).Ok();          // the initiator
            (await reviewer.FlowAsync(number)).Ok();             // who can do its open task
            (await team.Manager.FlowAsync(number)).Ok();         // above the initiator in the management chain
            (await (await host.Admin()).FlowAsync(number)).Ok(); // an administrator
            (await outsider.FlowAsync(number)).Refused(HttpStatusCode.Forbidden);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Someone_who_could_have_acted_but_did_not_no_longer_reads_the_finished_process(string engine)
        {
            var host = await Hosts.For(engine);
            var department = await host.NewDepartmentAsync("Support");
            var position = await host.NewPositionAsync("Agent", department.Id);
            var acting = await host.NewPersonAsync(position.Id, "Ada");
            var idle = await host.NewPersonAsync(position.Id, "Bo");
            var process = await (await (await (await ProcessDesign.CreateAsync(await host.Admin(), "Case"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Handle", Who.Position(position.Id)))
                .AddActionAsync("Handle", "Close");
            await process.GoLiveAsync();
            var started = await (await host.NewPersonAsync(null)).StartAsync(process, "Send");
            var number = await host.NumberOfAsync(started.InstanceId);
            (await idle.FlowAsync(number)).Ok(); // while it waits for them

            await acting.ActAsync((await acting.TaskAsync(started.InstanceId, "Handle")).StepId, "Close");
            (await acting.FlowAsync(number)).Ok();
            (await idle.FlowAsync(number)).Refused(HttpStatusCode.Forbidden);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_administrator_cancels_a_running_process_and_its_task_goes(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var team = await host.NewTeamAsync("Returns");
            var process = await (await (await (await ProcessDesign.CreateAsync(admin, "Refund"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(team.Manager.Id)))
                .AddActionAsync("Review", "Approve");
            await process.GoLiveAsync();
            var started = await team.Member.StartAsync(process, "Send");
            var task = await team.Manager.TaskAsync(started.InstanceId, "Review");

            (await team.Member.Api.Post<JsonElement>($"api/ProcessMonitor/{started.InstanceId}/Cancel")).Refused(HttpStatusCode.Forbidden);
            (await admin.Api.Post<JsonElement>($"api/ProcessMonitor/{started.InstanceId}/Cancel")).Ok();
            Assert.Equal("Cancelled", (await team.Member.FlowAsync(await host.NumberOfAsync(started.InstanceId))).Ok().Status);
            Assert.Null(await team.Manager.WaitingAsync(started.InstanceId, "Review"));
            Assert.False((await team.Manager.TryActAsync(task.StepId, "Approve")).IsSuccess, "a cancelled process takes no action");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Process_numbers_come_in_order(string engine)
        {
            var host = await Hosts.For(engine);
            var process = await (await ProcessDesign.CreateAsync(await host.Admin(), "Counter")).AddActionAsync("Start", "Save");
            await process.GoLiveAsync();
            var person = await host.NewPersonAsync(null);
            var first = await host.NumberOfAsync((await person.StartAsync(process, "Save")).InstanceId);
            var second = await host.NumberOfAsync((await person.StartAsync(process, "Save")).InstanceId);
            Assert.True(second > first, $"{second} follows {first}");
        }
    }
}
