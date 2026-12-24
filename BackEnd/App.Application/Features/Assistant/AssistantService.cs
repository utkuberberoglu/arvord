using App.Application.Features.Dashboard;
using App.Application.Features.Dashboard.Dto;
using App.Application.Features.InstanceFlow;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Texts;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace App.Application.Features.Assistant
{
    /// <summary>The language model: it only turns what it is given into words.</summary>
    public interface IAssistantModel
    {
        /// <summary>
        /// The model's answer; null when it could not answer (it is not running, it took too long). onText: the text so far,
        /// each time it grows.
        /// </summary>
        Task<string?> WriteAsync(string instructions, string question, Action<string> onText, CancellationToken cancellation);
    }

    /// <summary>What the model is asked: its instructions, and the question with the facts it may use.</summary>
    public sealed record AssistantPrompt(string Instructions, string Question);

    /// <summary>
    /// An answer to write in a person's conversation with the assistant, where the question was (ParentId: its thread): from
    /// the model (Prompt), or one that needs no model (Answer: why it cannot answer).
    /// </summary>
    public sealed record AssistantJob(Guid ChannelId, Guid OwnerId, Guid? ParentId, AssistantPrompt? Prompt, string? Answer);

    /// <summary>The answers waiting: written one at a time, in the order they were asked, in the background.</summary>
    public interface IAssistantQueue
    {
        void Add(AssistantJob job);
    }

    public interface IAssistantService
    {
        /// <summary>A question the signed-in person wrote in their conversation: its answer goes into the queue.</summary>
        Task AskAsync(Guid channelId, Guid ownerId, Guid? parentId, string text);
    }

    /// <summary>
    /// What the assistant may say. The facts come from the screens' own services, called while the person is the caller, so
    /// it knows what they may see and no more; the numbers are computed here, and the model only words them. It has no
    /// database access. A number in the question is a process's number; anything else is answered from the person's own work.
    /// Every question stands alone: the model is not given the conversation.
    /// </summary>
    public partial class AssistantService(
        IAssistantQueue queue,
        IInstanceFlowService flows,
        IDashboardService dashboard,
        IAssistantMachineService machines,
        IOptions<AssistantOption> options) : IAssistantService
    {
        // Names go to the model as they are written, not as \u escapes.
        private static readonly JsonSerializerOptions FactsJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        /// <summary>
        /// What a person is told while the assistant is off (user decision 2026-12-04) - in place of the box in their
        /// conversation with it, and as the refusal of a message written there: an administrator where to switch it on,
        /// anyone else whom to ask.
        /// </summary>
        public static string Unreachable(string name, bool administrator) =>
            Text.Of("assistant.unreachable", new { name }) + " " + (administrator
                ? Text.Of("assistant.switchOnHint")
                : Text.Of("assistant.askAdminHint"));

        public async Task AskAsync(Guid channelId, Guid ownerId, Guid? parentId, string text)
        {
            var settings = options.Value;
            var question = text.Trim();
            if (question.Length == 0)
                return; // only files: nothing was asked
            void Say(string answer) => queue.Add(new AssistantJob(channelId, ownerId, parentId, null, answer));

            // Switched off between the message's check and here (the chat refuses one written while it is off): never unanswered.
            if (!machines.IsOn())
            {
                Say(Unreachable(settings.Name, administrator: false));
                return;
            }
            if (question.Length > settings.MaxQuestionLength)
            {
                Say(Text.Of("assistant.questionTooLong", new { max = settings.MaxQuestionLength }));
                return;
            }
            var facts = await FactsForAsync(question, settings);
            queue.Add(new AssistantJob(channelId, ownerId, parentId, new AssistantPrompt(InstructionsFor(settings.Name),
                $"Message: {question}\nFacts from the system: {JsonSerializer.Serialize(facts, FactsJson)}"), null));
        }

        // A process the person may see, when a number in the text is one; otherwise their own work.
        private async Task<object?> FactsForAsync(string question, AssistantOption settings)
        {
            var now = DateTime.UtcNow;
            if (NumberIn(question) is long number && await flows.GetByNumberAsync(number) is { IsFail: false } flow)
                return FactsOf(flow.Data, now);
            var home = await dashboard.GetForUserAsync(null);
            return home.IsFail ? null : FactsOf(home.Data, now, settings.MaxListRows);
        }

        // For the test (user decision 2026-10-31): it just talks; what it says about the person's work comes from the facts.
        private static string InstructionsFor(string name) =>
            $"You are {name}, a friendly assistant inside a business process product. Talk naturally and briefly with the " +
            "person, always in the language of their message. The facts are the person's own processes, tasks and tickets: " +
            "use them only when the message is about those, and then invent nothing and do not change the numbers.";

        private static long? NumberIn(string text) =>
            Number().Match(text) is { Success: true } found && long.TryParse(found.Value, out var number) ? number : null;

        [GeneratedRegex(@"\d+")]
        private static partial Regex Number();

        private static int DaysSince(DateTime from, DateTime now) => (int)(now - from).TotalDays;

        private static object FactsOf(InstanceFlowDto flow, DateTime now) => new
        {
            no = flow.RequestNumber,
            process = flow.WorkflowName,
            status = flow.Status,
            startedBy = flow.InitiatorName,
            startedDaysAgo = DaysSince(flow.StartedAt, now),
            completedDaysAgo = flow.CompletedAt is DateTime completed ? DaysSince(completed, now) : (int?)null,
            waitingSteps = flow.Nodes.Where(n => n.State == InstanceFlowService.StatePending).Select(n => new
            {
                step = n.Name,
                waitingDays = n.OpenedAt is DateTime opened ? DaysSince(opened, now) : (int?)null,
                waitingFor = n.Approvers.Select(a => a.Name).ToList(),
                problem = n.ApproverProblem,
                timerAction = n.TimerAction,
                timerInHours = n.TimerAt is DateTime due ? Math.Max(0, (int)Math.Ceiling((due - now).TotalHours)) : (int?)null
            }).ToList()
        };

        private static object FactsOf(DashboardDto home, DateTime now, int rows) => new
        {
            tasksWaitingForMe = home.PendingCount,
            tasks = home.PendingSteps.Take(rows).Select(s => new
            {
                no = s.RequestNumber,
                process = s.WorkflowName,
                step = s.StepName,
                startedBy = s.InitiatorName,
                waitingDays = DaysSince(s.CreatedAt, now)
            }).ToList(),
            processesIStartedStillRunning = home.RunningCount,
            completedThisMonth = home.CompletedThisMonthCount,
            ticketsGivenToMe = home.MyTicketCount,
            tickets = home.MyTickets.Take(rows).Select(t => new { key = t.Key, title = t.Title, status = t.Status, due = t.DueDate }).ToList()
        };
    }
}
