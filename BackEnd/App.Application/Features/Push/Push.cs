using App.Application.Texts;
namespace App.Application.Features.Push
{
    /// <summary>
    /// Push notifications to the phones (user decision 2026-10-28, the mobile app). A push carries no content: Apple and
    /// Google see only its kind and ids; the phone fetches the text from this server as the person - who may read it is
    /// checked there, as for every request - and shows a plain text (Fallback) when it cannot. Services tell it after
    /// their change is saved, like IRealtime; the sending happens in the background (WebApp.API PushQueue). A person
    /// using the product on a screen right now gets no alert there (the screen shows it); the silent ones always go.
    /// </summary>
    public interface IPush
    {
        /// <summary>Whether this server sends pushes at all (its Apple / Google keys are in App_Data/push).</summary>
        bool IsOn { get; }

        void Tell(IEnumerable<Guid> userIds, PushNote note);
    }

    /// <summary>
    /// What a push says. Kind: one of PushNotes. Ids: what the phone fetches the text with (strings - Google's data takes
    /// only strings). Thread: the notifications of one thread are grouped (a conversation, a ticket, the tasks).
    /// Fallback: what the phone shows when it cannot fetch the text. Silent: shows nothing - the phone takes away what was
    /// read elsewhere and updates its badge. WhenAway: only to a person who is not using the product on a screen now.
    /// </summary>
    public sealed record PushNote(string Kind, IReadOnlyDictionary<string, string> Ids, string Thread, string? Fallback, bool Silent, bool WhenAway);

    /// <summary>The pushes there are - the one place for their kinds, ids, threads and plain texts (the app reads the same names).</summary>
    public static class PushNotes
    {
        public const string Message = "message";
        public const string Task = "task";
        public const string Ticket = "ticket";
        public const string Test = "test";
        /// <summary>Silent: a conversation was read (channelId).</summary>
        public const string ChannelRead = "channel.read";
        /// <summary>Silent: the notifications were read.</summary>
        public const string NoticesRead = "notice.read";
        /// <summary>Silent: a task is done or no longer the person's (stepId).</summary>
        public const string TaskClosed = "task.closed";

        public const string TasksThread = "tasks";
        public const string NoticesThread = "notices";

        // The phone fetches each alert's text with GET api/Me/PushText?kind=&id= (PushTextService): its "id".

        /// <summary>A message the person should hear about (ChatService's notify).</summary>
        public static PushNote NewMessage(Guid channelId, Guid messageId) =>
            new(Message, Of(("id", messageId), ("messageId", messageId), ("channelId", channelId)), $"channel:{channelId}", Text.Of("push.newMessage"), false, true);

        /// <summary>A task waits for the person.</summary>
        public static PushNote NewTask(Guid stepId) =>
            new(Task, Of(("id", stepId), ("stepId", stepId)), TasksThread, Text.Of("push.newTask"), false, true);

        /// <summary>A work tracking notification.</summary>
        public static PushNote NewNotice(Guid ticketId) =>
            new(Ticket, Of(("id", ticketId), ("ticketId", ticketId)), NoticesThread, Text.Of("push.newNotification"), false, true);

        public static PushNote TestNote() =>
            new(Test, Of(), "test", Text.Of("push.works"), false, false);

        public static PushNote ReadChannel(Guid channelId) =>
            new(ChannelRead, Of(("channelId", channelId)), $"channel:{channelId}", null, true, false);

        public static PushNote ReadNotices() =>
            new(NoticesRead, Of(), NoticesThread, null, true, false);

        public static PushNote DoneTask(Guid stepId) =>
            new(TaskClosed, Of(("stepId", stepId)), TasksThread, null, true, false);

        private static Dictionary<string, string> Of(params (string Name, Guid Id)[] ids) =>
            ids.ToDictionary(i => i.Name, i => i.Id.ToString());
    }
}
