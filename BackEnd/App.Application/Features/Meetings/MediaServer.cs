namespace App.Application.Features.Meetings
{
    /// <summary>
    /// The media server meetings run on (infrastructure: LiveKit, which the API runs itself - user decision 2026-10-15).
    /// A browser opens a meeting's media connection at ClientPath, this server's own address (it is relayed), with a pass
    /// the API gives to whoever may join; the pass names the person and the meeting and nothing else. A meeting's hosts
    /// act on the others through it (user decision 2026-10-27): their microphone off, their hand down, out.
    /// </summary>
    public interface IMediaServer
    {
        /// <summary>Meetings can be joined on this server now (the media server is running).</summary>
        bool IsRunning { get; }

        /// <summary>Where the browser opens the media connection: a path on this server.</summary>
        string ClientPath { get; }

        /// <summary>A pass into the meeting for the person; their name is what the others see.</summary>
        string PassFor(Guid meetingId, Guid userId, string name);

        /// <summary>Whose pass it is and for which meeting, when it is ours and has not expired.</summary>
        MediaPass? Read(string? pass);

        /// <summary>Turns the person's microphone off (they may turn it on again themselves).</summary>
        Task MuteAsync(Guid meetingId, Guid userId);

        /// <summary>Turns everyone's microphone off but this person's.</summary>
        Task MuteAllAsync(Guid meetingId, Guid exceptUserId);

        /// <summary>Lowers the person's raised hand.</summary>
        Task LowerHandAsync(Guid meetingId, Guid userId);

        /// <summary>Puts the person out of the meeting (they may come back, unless it is locked).</summary>
        Task RemoveAsync(Guid meetingId, Guid userId);
    }

    /// <summary>A pass's person and meeting.</summary>
    public sealed record MediaPass(Guid MeetingId, Guid UserId);

    /// <summary>
    /// What a person in a meeting shows the others about themselves (the media server keeps it with them; the room sets
    /// it - meeting-room.ts). The one name both sides use.
    /// </summary>
    public static class MediaAttributes
    {
        /// <summary>A raised hand: when it went up (milliseconds since 1970, as text); empty or missing: down.</summary>
        public const string Hand = "hand";
    }
}
