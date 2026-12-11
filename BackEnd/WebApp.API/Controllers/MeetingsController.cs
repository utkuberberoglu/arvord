using App.Application;
using App.Application.Features.Meetings;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// A meeting's page (user decision 2026-10-15): what it is and who is in it, and the pass to go in - or, locked, to
    /// knock. Its hosts' actions (user decision 2026-10-27): lock it, answer the door, turn microphones off, lower a hand,
    /// put someone out, see who came. A meeting is started from its conversation (api/Chat/Channels/{id}/Meeting); its
    /// media connection opens at MeetingService.MediaPath (MeetingRelay). Who may do what is the service's.
    /// </summary>
    public class MeetingsController(IMeetingService meetings) : CustomBaseController
    {
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<MeetingDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Get(Guid id) => CreateActionResult(await meetings.GetAsync(id));

        /// <summary>The caller's pass into the meeting, and where its media connection opens - or, locked, Waiting (they knock).</summary>
        [HttpPost("{id:guid}/Join")]
        [ProducesResponseType(typeof(ServiceResult<MeetingJoinDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Join(Guid id) => CreateActionResult(await meetings.JoinAsync(id));

        [HttpPut("{id:guid}/Lock")]
        [ProducesResponseType(typeof(ServiceResult<MeetingDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Lock(Guid id, LockMeetingRequest request) => CreateActionResult(await meetings.LockAsync(id, request));

        /// <summary>The caller stops asking to come in.</summary>
        [HttpDelete("{id:guid}/Door")]
        [ProducesResponseType(typeof(ServiceResult<MeetingDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> LeaveDoor(Guid id) => CreateActionResult(await meetings.LeaveDoorAsync(id));

        [HttpPost("{id:guid}/Door/{userId:guid}/LetIn")]
        [ProducesResponseType(typeof(ServiceResult<MeetingDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> LetIn(Guid id, Guid userId) => CreateActionResult(await meetings.LetInAsync(id, userId));

        [HttpPost("{id:guid}/Door/{userId:guid}/TurnAway")]
        [ProducesResponseType(typeof(ServiceResult<MeetingDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> TurnAway(Guid id, Guid userId) => CreateActionResult(await meetings.TurnAwayAsync(id, userId));

        /// <summary>Everyone's microphone off but the caller's.</summary>
        [HttpPost("{id:guid}/Mute")]
        [ProducesResponseType(typeof(ServiceResult<MeetingDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> MuteAll(Guid id) => CreateActionResult(await meetings.MuteAllAsync(id));

        [HttpPost("{id:guid}/People/{userId:guid}/Mute")]
        [ProducesResponseType(typeof(ServiceResult<MeetingDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Mute(Guid id, Guid userId) => CreateActionResult(await meetings.MuteAsync(id, userId));

        [HttpPost("{id:guid}/People/{userId:guid}/LowerHand")]
        [ProducesResponseType(typeof(ServiceResult<MeetingDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> LowerHand(Guid id, Guid userId) => CreateActionResult(await meetings.LowerHandAsync(id, userId));

        [HttpPost("{id:guid}/People/{userId:guid}/Remove")]
        [ProducesResponseType(typeof(ServiceResult<MeetingDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Remove(Guid id, Guid userId) => CreateActionResult(await meetings.RemoveAsync(id, userId));

        [HttpGet("{id:guid}/Attendance")]
        [ProducesResponseType(typeof(ServiceResult<MeetingAttendanceDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Attendance(Guid id) => CreateActionResult(await meetings.AttendanceAsync(id));

        /// <summary>Who came, as a file (format: one of MeetingAttendanceDto.ExportFormats).</summary>
        [HttpGet("{id:guid}/Attendance/File")]
        public async Task<IActionResult> AttendanceFile(Guid id, [FromQuery] string? format)
        {
            return CreateFileResult(await meetings.AttendanceFileAsync(id, format));
        }
    }
}
