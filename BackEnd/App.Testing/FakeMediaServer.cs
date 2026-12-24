using App.Application.Features.Meetings;
using System.Collections.Concurrent;

namespace App.Testing
{
    /// <summary>
    /// Stands in for the meetings' media server (LiveKit, outside the product): always running, it issues and reads passes
    /// of its own and writes down every host action the product asks of it - so the meeting rules (who may come in, the
    /// door, the hosts) run as in production while no media flows. The tests tell the product when a media connection
    /// opens or closes (ApiHost.MediaInAsync / MediaOutAsync), as the media relay does.
    /// </summary>
    public sealed class FakeMediaServer : IMediaServer
    {
        private const string Mark = "test-pass";

        public ConcurrentQueue<(string Action, Guid MeetingId, Guid UserId)> Asked { get; } = new();

        public bool IsRunning => true;

        public string ClientPath => "/api/Meetings/Media";

        public string PassFor(Guid meetingId, Guid userId, string name) => $"{Mark}|{meetingId}|{userId}";

        public MediaPass? Read(string? pass) =>
            pass?.Split('|') is [Mark, var meeting, var user] && Guid.TryParse(meeting, out var meetingId) && Guid.TryParse(user, out var userId)
                ? new MediaPass(meetingId, userId)
                : null;

        public Task MuteAsync(Guid meetingId, Guid userId) => Record("Mute", meetingId, userId);

        public Task MuteAllAsync(Guid meetingId, Guid exceptUserId) => Record("MuteAll", meetingId, exceptUserId);

        public Task LowerHandAsync(Guid meetingId, Guid userId) => Record("LowerHand", meetingId, userId);

        public Task RemoveAsync(Guid meetingId, Guid userId) => Record("Remove", meetingId, userId);

        private Task Record(string action, Guid meetingId, Guid userId)
        {
            Asked.Enqueue((action, meetingId, userId));
            return Task.CompletedTask;
        }
    }
}
