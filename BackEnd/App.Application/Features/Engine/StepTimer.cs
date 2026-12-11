using App.Application.Texts;
using App.Application.Features.Calendar;
using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Application.Features.Engine
{
    /// <summary>
    /// A step's timer (user decision 2026-10-07): when a Task step has waited TimerMinutes, its TimerActionId
    /// is taken by itself. The one place that says when that is and who an action is credited to. When it fires is not
    /// stored: the row's opening (CreatedAt) plus the minutes of the step as the process's own version has it - on the
    /// clock, or (TimerCounts WorkingTime, 2026-11-15) in the company's working time (the business calendar).
    /// </summary>
    public static class StepTimer
    {
        /// <summary>
        /// When the timer takes its action on a waiting row; null when the step has no timer, the row is done, the timer
        /// already tried and could not (WorkflowSteps.TimerProblem), or it counts working time and the calendar has none.
        /// calendar: the company's working time - needed when the step counts it (NeedsCalendar).
        /// </summary>
        public static DateTime? FiresAt(WorkflowStep row, TemplateWorkflowStep step, WorkingTime? calendar)
        {
            if (step.Timerminutes is not int minutes || step.Timeractionid is null || row.Workflowstepactionid is not null || row.Timerproblem is not null)
                return null;
            var opened = DateTime.SpecifyKind(row.Createdat, DateTimeKind.Utc);
            if (step.Timercounts != TimerCounts.WorkingTime)
                return opened.AddMinutes(minutes);
            return (calendar ?? throw new InvalidOperationException("A timer that counts working time needs the business calendar."))
                .Add(opened, TimeSpan.FromMinutes(minutes));
        }

        /// <summary>Whether the step's timer counts working time, so its FiresAt needs the business calendar.</summary>
        public static bool NeedsCalendar(TemplateWorkflowStep step) =>
            step.Timerminutes is not null && step.Timercounts == TimerCounts.WorkingTime;

        /// <summary>The action the timer takes ("Approve"), or null without a timer.</summary>
        public static string? ActionName(TemplateWorkflowStep step) =>
            step.Timeractionid is Guid id ? step.TemplateWorkflowStepActions.FirstOrDefault(a => a.Id == id)?.Actionname : null;

        /// <summary>
        /// The timer as process code sees who acts (IFlowContext.Actor): named "Timer", with the Timer actor's Id, no e-mail,
        /// position or department - it is nobody in the organization (FindPerson gives null).
        /// </summary>
        public static App.Sdk.PersonInfo Person(Guid timerActorId) => new(timerActorId, "Timer", string.Empty, null, null, null, null);

        /// <summary>Who an action is credited to, as people read it: the person, "Timer", "Schedule" or "Sub-processes".</summary>
        public static string? ActorName(WorkflowStepAction? action) => action switch
        {
            null => null,
            { User: { } user } => $"{user.Firstname} {user.Lastname}",
            { Actor.Actortype: ActorType.Timer } => Text.Of("engine.actorTimer"),
            { Actor.Actortype: ActorType.Schedule } => Text.Of("engine.actorSchedule"),
            { Actor.Actortype: ActorType.SubProcesses } => Text.Of("engine.actorSubProcesses"),
            _ => null
        };
    }
}
