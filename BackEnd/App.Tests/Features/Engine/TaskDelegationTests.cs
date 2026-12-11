using App.Application.Features.Assignments;
using App.Application.Features.Delegations;
using App.Testing;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// Giving one task to someone from My delegations (user decision 2026-11-15; BackEnd/CLAUDE.md "Step delegation"): the
    /// page lists the tasks waiting for the person - Home's list - with who each was given to; a task given to someone is
    /// theirs to do too and stays with the person; everyone's page (an administrator's) lists no tasks.
    /// </summary>
    public sealed class TaskDelegationTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task My_delegations_lists_my_tasks_and_a_task_given_to_someone_is_with_both_of_us(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var me = await host.NewPersonAsync(null, "Mira");
            var colleague = await host.NewPersonAsync(null, "Colin");
            var design = await (await ProcessDesign.CreateAsync(admin, "Hand over")).AddActionAsync("Start", "Send");
            await design.AddPathToNewStepAsync("Start", "Send", "Check", Who.Person(me.Id));
            await design.AddActionAsync("Check", "Ok");
            await design.GoLiveAsync();
            var started = await admin.StartAsync(design, "Send");
            var check = (await me.TaskAsync(started.InstanceId, "Check")).StepId;

            var mine = (await me.Api.Get<DelegationsDto>("api/Delegations")).Ok();
            var task = Assert.Single(mine.Tasks, t => t.StepId == check);
            Assert.Equal(("Check", 0), (task.StepName, task.Delegates.Count));
            Assert.Null(await colleague.WaitingAsync(started.InstanceId, "Check"));

            (await me.Api.Put<StepDelegationsDto>($"api/StepDelegations/{check}",
                new SetStepDelegationsRequest([Who.Person(colleague.Id)]))).Ok();

            mine = (await me.Api.Get<DelegationsDto>("api/Delegations")).Ok();
            Assert.Equal<Guid?>(colleague.Id, Assert.Single(Assert.Single(mine.Tasks, t => t.StepId == check).Delegates).UserId);
            Assert.NotNull(await colleague.WaitingAsync(started.InstanceId, "Check"));
            Assert.NotNull(await me.WaitingAsync(started.InstanceId, "Check"));

            Assert.Empty((await admin.Api.Get<DelegationsDto>("api/Delegations?all=true")).Ok().Tasks);
        }
    }
}
