using App.Application.Features.Dashboard.Dto;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Features.ProcessStart;
using App.Application.Features.Tasks;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace App.Testing
{
    /// <summary>
    /// Running processes as people do: start one from the menu's start form, find the task on Home, act on it on the task
    /// page, read the flow page. Every call is the screens' own endpoint, as the person.
    /// </summary>
    public static class Runs
    {
        public static Task<Answer<ProcessStartedDto>> TryStartAsync(this Person person, ProcessDesign process, string action,
            Dictionary<Guid, object?>? values = null) =>
            person.Api.Post<ProcessStartedDto>($"api/Processes/{process.Id}/Instances",
                new StartProcessRequest(values ?? new Dictionary<Guid, object?>(), process.Start.Actions.Single(a => a.Name == action).ActionId));

        public static async Task<ProcessStartedDto> StartAsync(this Person person, ProcessDesign process, string action,
            Dictionary<Guid, object?>? values = null) => (await person.TryStartAsync(process, action, values)).Ok();

        /// <summary>The person's waiting task at that step of the process, as Home lists it (null: not on their Home).</summary>
        public static async Task<PendingStepDto?> WaitingAsync(this Person person, Guid instanceId, string stepName) =>
            (await person.Api.Get<DashboardDto>("api/Dashboard")).Ok().PendingSteps.SingleOrDefault(s => s.InstanceId == instanceId && s.StepName == stepName);

        public static async Task<PendingStepDto> TaskAsync(this Person person, Guid instanceId, string stepName) =>
            await person.WaitingAsync(instanceId, stepName)
                ?? throw new InvalidOperationException($"{person.Name} has no waiting \"{stepName}\" task of process {instanceId} on Home.");

        public static async Task<Answer<TaskActedDto>> TryActAsync(this Person person, Guid stepId, string action)
        {
            var task = await person.Api.Get<TaskDto>($"api/Tasks/{stepId}");
            if (!task.IsSuccess)
                return new Answer<TaskActedDto>(task.Status, null, task.Errors, task.Body);
            var offered = task.Data!.Actions.SingleOrDefault(a => a.Name == action);
            if (offered is null)
                return new Answer<TaskActedDto>(System.Net.HttpStatusCode.Conflict, null,
                    [$"The task page offers no \"{action}\" (it offers {string.Join(", ", task.Data.Actions.Select(a => a.Name))})."], string.Empty);
            return await person.Api.Post<TaskActedDto>($"api/Tasks/{stepId}/Actions", new ActOnTaskRequest(offered.ActionId, new Dictionary<Guid, object?>()));
        }

        public static async Task<TaskActedDto> ActAsync(this Person person, Guid stepId, string action) =>
            (await person.TryActAsync(stepId, action)).Ok();

        /// <summary>The process's number (the flow page's address), read from its record.</summary>
        public static async Task<long> NumberOfAsync(this ApiHost host, Guid instanceId)
        {
            using var scope = host.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return await db.WorkflowInstances.Where(i => i.Id == instanceId).Select(i => i.Requestnumber).SingleAsync();
        }

        public static Task<Answer<InstanceFlowDto>> FlowAsync(this Person person, long number) =>
            person.Api.Get<InstanceFlowDto>($"api/Requests/{number}");
    }
}
