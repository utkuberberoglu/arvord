using App.Application.Features.Tasks;
using App.Testing;
using System.Net;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// Opening a process (user decision 2026-11-15, FrontEnd/CLAUDE.md "the task page"; BackEnd/CLAUDE.md "the request read
    /// rule"): it shows its page, the step the backend picks - a task of it the caller can act on now, else the task it waits
    /// on (read only), else, ended, the last step done; by its Id or its number; only for whoever may see the process. Its
    /// flow's step history lists the steps done in the order they were done and the waiting ones last.
    /// </summary>
    public sealed class ProcessPageTests
    {
        // "Send" opens two tasks at once (parallel branches): "A" for one person, "B" for another; each is ended with "Ok",
        // and A's "Ok" opens "C" for the second person, ended with "Done".
        private static async Task<ProcessDesign> TwoBranchesAsync(Person admin, Person a, Person b)
        {
            var design = await (await ProcessDesign.CreateAsync(admin, "Branches")).AddActionAsync("Start", "Send");
            await design.AddPathToNewStepAsync("Start", "Send", "A", Who.Person(a.Id));
            await design.AddPathToNewStepAsync("Start", "Send", "B", Who.Person(b.Id));
            await design.AddActionAsync("A", "Ok");
            await design.AddActionAsync("B", "Ok");
            await design.AddPathToNewStepAsync("A", "Ok", "C", Who.Person(b.Id));
            await design.AddActionAsync("C", "Done");
            await design.GoLiveAsync();
            return design;
        }

        private static async Task<TaskDto> PageAsync(Person person, long number) =>
            (await person.Api.Get<TaskDto>($"api/Tasks/Process?no={number}")).Ok();

        [Theory, ClassData(typeof(Engines))]
        public async Task A_process_opens_on_the_callers_task_else_the_task_it_waits_on_else_its_last_step_done(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var a = await host.NewPersonAsync(null, "Ada");
            var b = await host.NewPersonAsync(null, "Bo");
            var initiator = await host.NewPersonAsync(null);
            var design = await TwoBranchesAsync(admin, a, b);
            var started = await initiator.StartAsync(design, "Send");
            var number = await host.NumberOfAsync(started.InstanceId);

            // Each person opens on their own task, ready to act on it.
            var forA = await PageAsync(a, number);
            Assert.Equal(("A", true), (forA.StepName, forA.CanAct));
            var forB = (await b.Api.Get<TaskDto>($"api/Tasks/Process?id={started.InstanceId}")).Ok();
            Assert.Equal(("B", true), (forB.StepName, forB.CanAct));

            // Whoever has no task in it sees the task it waits on, read only.
            await b.ActAsync(forB.StepId, "Ok");
            var forInitiator = await PageAsync(initiator, number);
            Assert.Equal(("A", true, false), (forInitiator.StepName, forInitiator.IsOpen, forInitiator.CanAct));

            // Ended: the last step done.
            await a.ActAsync(forA.StepId, "Ok");
            await b.ActAsync((await b.TaskAsync(started.InstanceId, "C")).StepId, "Done");
            var ended = await PageAsync(initiator, number);
            Assert.Equal(("C", false, "Done"), (ended.StepName, ended.IsOpen, ended.ActionName));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Only_whoever_may_see_a_process_opens_its_page(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var a = await host.NewPersonAsync(null, "Ada");
            var b = await host.NewPersonAsync(null, "Bo");
            var stranger = await host.NewPersonAsync(null, "Stranger");
            var design = await TwoBranchesAsync(admin, a, b);
            var number = await host.NumberOfAsync((await a.StartAsync(design, "Send")).InstanceId);

            Assert.NotEmpty((await stranger.Api.Get<TaskDto>($"api/Tasks/Process?no={number}")).Refused(HttpStatusCode.Forbidden));
            Assert.NotEmpty((await a.Api.Get<TaskDto>($"api/Tasks/Process?no={number + 100000}")).Refused(HttpStatusCode.NotFound));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_step_history_lists_the_steps_done_in_the_order_they_were_done_and_the_waiting_ones_last(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var a = await host.NewPersonAsync(null, "Ada");
            var b = await host.NewPersonAsync(null, "Bo");
            var design = await TwoBranchesAsync(admin, a, b);
            var started = await a.StartAsync(design, "Send");
            var number = await host.NumberOfAsync(started.InstanceId);

            // A and B opened together (A first in the design); B is done, A still waits.
            await b.ActAsync((await b.TaskAsync(started.InstanceId, "B")).StepId, "Ok");

            var history = (await a.FlowAsync(number)).Ok().History;
            Assert.Equal(["Start", "B", "A"], history.Select(h => h.Name));
            Assert.Equal(["Completed", "Completed", "Pending"], history.Select(h => h.State));
        }
    }
}
