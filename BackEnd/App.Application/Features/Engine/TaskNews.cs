using App.Application.Features.Assignments;
using App.Application.Features.Push;
using App.Application.Features.Realtime;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace App.Application.Features.Engine
{
    /// <summary>The tasks' news names (IRealtime): { stepId } - the screen fetches what it shows through the API.</summary>
    public static class TaskNewsTypes
    {
        /// <summary>A task waits for the person now (opened, or delegated to them).</summary>
        public const string Opened = "task.opened";
        /// <summary>A task the person could do no longer waits for them (done, cancelled, delegated away).</summary>
        public const string Closed = "task.closed";
    }

    /// <summary>
    /// Tells who a task opened or closed for - the one place for it (user decision 2026-10-28, the mobile app): the
    /// people who can do a task that opened hear "task.opened" and get a push, the ones who could do a task that closed
    /// hear "task.closed" and their phones take its notification away. The one who did it hears the news (their other
    /// screens update) but gets no push for it.
    /// </summary>
    public interface ITaskNews
    {
        void Tell(Dictionary<Guid, IReadOnlyList<Guid>> rows, bool opened, Guid? actorId);

        /// <summary>A task's people changed without the engine (a step delegated to more or fewer people).</summary>
        void Changed(Guid stepId, IReadOnlyCollection<Guid> before, IReadOnlyCollection<Guid> after, Guid actorId);
    }

    public sealed class TaskNews(IRealtime realtime, IPush push) : ITaskNews
    {
        public void Tell(Dictionary<Guid, IReadOnlyList<Guid>> rows, bool opened, Guid? actorId)
        {
            foreach (var (stepId, userIds) in rows.Where(r => r.Value.Count > 0))
            {
                realtime.Send(userIds, new RealtimeEvent(opened ? TaskNewsTypes.Opened : TaskNewsTypes.Closed, new { stepId }));
                push.Tell(opened ? userIds.Where(id => id != actorId) : userIds, opened ? PushNotes.NewTask(stepId) : PushNotes.DoneTask(stepId));
            }
        }

        public void Changed(Guid stepId, IReadOnlyCollection<Guid> before, IReadOnlyCollection<Guid> after, Guid actorId)
        {
            Tell(new() { [stepId] = before.Except(after).ToList() }, opened: false, actorId);
            Tell(new() { [stepId] = after.Except(before).ToList() }, opened: true, actorId);
        }
    }

    /// <summary>
    /// The engine, telling as it goes: around every entry of it, so whoever calls it - a person, the timer, a schedule,
    /// an administrator cancelling - changes nothing. The change is saved before anything is told; the telling never
    /// undoes it.
    /// </summary>
    public sealed class TellingEngine(WorkflowEngine engine, ITaskPeople people, ITaskNews news, ILogger<TellingEngine> logger) : IWorkflowEngine
    {
        public async Task<EngineResult> StartAsync(Guid templateId, Guid? actionId, IReadOnlyDictionary<Guid, JsonElement>? values, Guid actorId, Guid? ticketId = null) =>
            await TellAsync(await engine.StartAsync(templateId, actionId, values, actorId, ticketId), null, actorId);

        public async Task<EngineResult> ActAsync(Guid stepId, Guid actionId, IReadOnlyDictionary<Guid, JsonElement>? values, Guid actorId)
        {
            // Who could do it, while it still waits (afterwards it has its action).
            var before = await people.OfAsync([stepId], DateTime.UtcNow);
            return await TellAsync(await engine.ActAsync(stepId, actionId, values, actorId), before, actorId);
        }

        public async Task<EngineResult> TimerActAsync(Guid stepId)
        {
            var before = await people.OfAsync([stepId], DateTime.UtcNow);
            return await TellAsync(await engine.TimerActAsync(stepId), before, null);
        }

        public async Task<EngineResult> SubProcessesDoneActAsync(Guid stepId)
        {
            var before = await people.OfAsync([stepId], DateTime.UtcNow);
            return await TellAsync(await engine.SubProcessesDoneActAsync(stepId), before, null);
        }

        public async Task<EngineResult> ScheduledStartAsync(Guid scheduleId) =>
            await TellAsync(await engine.ScheduledStartAsync(scheduleId), null, null);

        // A cancelled process's tasks keep no action: who could do them is found afterwards.
        public async Task<EngineResult> CancelAsync(Guid instanceId, Guid actorId) =>
            await TellAsync(await engine.CancelAsync(instanceId, actorId), null, null);

        // closedPeople: who could do the closed rows, found before the call (null: found now).
        private async Task<EngineResult> TellAsync(EngineResult result, Dictionary<Guid, IReadOnlyList<Guid>>? closedPeople, Guid? actorId)
        {
            if (!result.Succeeded || (result.Opened.Count == 0 && result.Closed.Count == 0))
                return result;
            try
            {
                var now = DateTime.UtcNow;
                var closed = closedPeople?.Where(p => result.Closed.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value)
                    ?? await people.OfAsync(result.Closed, now);
                news.Tell(closed, opened: false, actorId);
                news.Tell(await people.OfAsync(result.Opened, now), opened: true, actorId);
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "The news of process {Instance}'s tasks could not be told.", result.InstanceId);
            }
            return result;
        }
    }
}
