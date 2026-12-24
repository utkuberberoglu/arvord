using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Texts;
using App.Domain.Enums;
using System.Net;

namespace App.Application.Features.Realtime
{
    /// <summary>
    /// News for the screens that are open (user decision 2026-10-15): an event says only what changed and where
    /// ("message.added" in a channel, with its number); the screen fetches the content through the API, which checks who
    /// may see it - nothing a person may not read travels on it. Services send after their change is saved. One server
    /// today (WebApp.API RealtimeHub keeps the connections in memory); several servers later behind this same interface.
    /// </summary>
    public interface IRealtime
    {
        void Send(IEnumerable<Guid> userIds, RealtimeEvent news);
    }

    /// <summary>What happened (Type, e.g. "message.added") and the ids and numbers that say where (Data); never content.</summary>
    public sealed record RealtimeEvent(string Type, object Data);

    /// <summary>
    /// Who is online (user decision 2026-10-15): a person with at least one live connection open - a tab of the product
    /// open anywhere - and what the others see of them (user decision 2026-10-28, PresenceStatus): known from the
    /// connections themselves, what the person does on them, and what they chose. Only the choice is stored
    /// (Users.Availability). A change is told to everyone connected ("presence" { statuses }), a few at a time.
    /// </summary>
    public interface IPresence
    {
        bool IsOnline(Guid userId);

        /// <summary>Everyone online now (a screen's news goes only to them: TicketNews).</summary>
        IReadOnlyCollection<Guid> Online();

        /// <summary>Online and doing something (not idle for Chat:AwayMinutes): using the product on a screen right now.</summary>
        bool IsActive(Guid userId);

        /// <summary>Offline, Available, Busy or Away (PresenceStatus).</summary>
        string StatusOf(Guid userId);

        /// <summary>The person chose (null: Available); told to everyone if they are online.</summary>
        void Choose(Guid userId, Availability? availability);
    }

    /// <summary>
    /// What the others see of a person - the one place for the rule (user decision 2026-10-28): no live connection:
    /// Offline; otherwise what they chose (Busy, Away), or, without a choice, Away once they have done nothing for
    /// Chat:AwayMinutes, else Available.
    /// </summary>
    public static class PresenceStatus
    {
        public const string Offline = "Offline";

        public static string Of(bool online, bool idle, Availability? chosen) =>
            !online ? Offline
            : chosen is Availability.Busy or Availability.Away ? chosen.Value.ToString()
            : idle ? nameof(Availability.Away)
            : nameof(Availability.Available);

        /// <summary>The order a list of people shows them in: online first (available, busy, away), offline last.</summary>
        public static int RankOf(string status) => status switch
        {
            nameof(Availability.Available) => 0,
            nameof(Availability.Busy) => 1,
            nameof(Availability.Away) => 2,
            _ => 3
        };
    }

    /// <summary>The live connection's own news (the others are the features').</summary>
    public static class RealtimeNews
    {
        /// <summary>{ statuses: { userId: status } }: the people whose status changed since the last one (PresenceStatus).</summary>
        public const string Presence = "presence";
    }

    /// <summary>
    /// The short-lived ticket a live connection opens with: a browser cannot send who the caller is when it opens a
    /// WebSocket, so the caller asks for one through the API (who it is comes from ICurrentUser, like every request) and
    /// opens the socket with it. A desktop or mobile app does the same.
    /// </summary>
    public interface IRealtimeTickets
    {
        string IssueFor(Guid userId);

        /// <summary>Whose ticket it is; null when it is not ours, was changed or has expired.</summary>
        Guid? UserOf(string? ticket);
    }

    public record RealtimeTicketDto
    {
        /// <summary>Where to open the live connection: a path on this server, the ticket included.</summary>
        public string Url { get; set; } = string.Empty;
    }

    public interface IRealtimeService
    {
        Task<ServiceResult<RealtimeTicketDto>> TicketAsync();
    }

    public class RealtimeService(ICurrentUser currentUser, IUserRepository userRepository, IRealtimeTickets tickets) : IRealtimeService
    {
        /// <summary>Where the live connection is opened (the endpoint WebApp.API maps).</summary>
        public const string SocketPath = "/api/Realtime/Socket";

        public async Task<ServiceResult<RealtimeTicketDto>> TicketAsync()
        {
            if (currentUser.UserId is not Guid id || await userRepository.GetByIdAsync(id) is not { Isdeleted: false } user)
                return ServiceResult<RealtimeTicketDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            return ServiceResult<RealtimeTicketDto>.Success(new RealtimeTicketDto
            {
                Url = $"{SocketPath}?ticket={Uri.EscapeDataString(tickets.IssueFor(user.Id))}"
            });
        }
    }
}
