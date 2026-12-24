using App.Application;
using App.Application.Features.Chat;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// The chat (user decision 2026-10-15): the caller's channels and direct messages, a channel's messages and threads,
    /// pinned messages, mentions, search, and every change asked from the screen. Who may do what is decided in ChatService
    /// (ChannelAccess); each change is told to the people concerned over the live connection (only that it happened).
    /// </summary>
    public class ChatController(IChatService chat) : CustomBaseController
    {
        /// <summary>The sidebar, and the channel asked for with its latest messages (around: opened at that message number).</summary>
        [HttpGet]
        [ProducesResponseType(typeof(ServiceResult<ChatDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Get([FromQuery] Guid? channel, [FromQuery] int? around) =>
            CreateActionResult(await chat.GetAsync(channel, around));

        [HttpGet("Browse")]
        [ProducesResponseType(typeof(ServiceResult<ChatBrowseDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Browse() => CreateActionResult(await chat.BrowseAsync());

        [HttpGet("Picker")]
        [ProducesResponseType(typeof(ServiceResult<ChatPickerDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Picker() => CreateActionResult(await chat.PickerAsync());

        /// <summary>The menu's Chat badge: unread direct messages and messages that mention the caller; anything else unread.</summary>
        [HttpGet("Badge")]
        [ProducesResponseType(typeof(ServiceResult<ChatBadgeDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Badge() => CreateActionResult(await chat.BadgeAsync());

        /// <summary>Messages that mention the caller, the latest first.</summary>
        [HttpGet("Mentions")]
        [ProducesResponseType(typeof(ServiceResult<ChatHitsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Mentions() => CreateActionResult(await chat.MentionsAsync());

        /// <summary>Messages with every word of q, in the channels the caller sees, the latest first.</summary>
        [HttpGet("Search")]
        [ProducesResponseType(typeof(ServiceResult<ChatHitsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Search([FromQuery] string? q) => CreateActionResult(await chat.SearchAsync(q));

        [HttpPost("Channels")]
        [ProducesResponseType(typeof(ServiceResult<ChatDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateChannel(CreateChannelRequest request) => CreateActionResult(await chat.CreateChannelAsync(request));

        [HttpPost("Direct")]
        [ProducesResponseType(typeof(ServiceResult<ChatDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> OpenDirect(OpenDirectRequest request) => CreateActionResult(await chat.OpenDirectAsync(request));

        /// <summary>The caller's conversation with the assistant: the one there is, or a new one.</summary>
        [HttpPost("Assistant")]
        [ProducesResponseType(typeof(ServiceResult<ChatDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> OpenAssistant() => CreateActionResult(await chat.OpenAssistantAsync());

        /// <summary>The main flow: older than before, the ones written after a number (catching up), or the ones around one.</summary>
        [HttpGet("Channels/{id:guid}/Messages")]
        [ProducesResponseType(typeof(ServiceResult<ChatMessagesDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Messages(Guid id, [FromQuery] int? before, [FromQuery] int? after, [FromQuery] int? around) =>
            CreateActionResult(await chat.GetMessagesAsync(id, before, after, around));

        /// <summary>A message, or (ParentId) a reply in a message's thread.</summary>
        [HttpPost("Channels/{id:guid}/Messages")]
        [ProducesResponseType(typeof(ServiceResult<ChatMessageDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Post(Guid id, PostMessageRequest request) => CreateActionResult(await chat.PostAsync(id, request));

        /// <summary>Starts a meeting in the channel: its card goes in like a message; the answer names the meeting.</summary>
        [HttpPost("Channels/{id:guid}/Meeting")]
        [ProducesResponseType(typeof(ServiceResult<ChatMeetingStartedDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> StartMeeting(Guid id) => CreateActionResult(await chat.StartMeetingAsync(id));

        /// <summary>The channel's pinned messages, the latest pinned first.</summary>
        [HttpGet("Channels/{id:guid}/Pinned")]
        [ProducesResponseType(typeof(ServiceResult<ChatHitsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Pinned(Guid id) => CreateActionResult(await chat.GetPinnedAsync(id));

        [HttpPut("Channels/{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<ChatDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveChannel(Guid id, SaveChannelRequest request) => CreateActionResult(await chat.SaveChannelAsync(id, request));

        [HttpPost("Channels/{id:guid}/Archive")]
        [ProducesResponseType(typeof(ServiceResult<ChatDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Archive(Guid id) => CreateActionResult(await chat.ArchiveAsync(id));

        [HttpPost("Channels/{id:guid}/Join")]
        [ProducesResponseType(typeof(ServiceResult<ChatDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Join(Guid id) => CreateActionResult(await chat.JoinAsync(id));

        [HttpPost("Channels/{id:guid}/Leave")]
        [ProducesResponseType(typeof(ServiceResult<ChatDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Leave(Guid id) => CreateActionResult(await chat.LeaveAsync(id));

        [HttpPut("Channels/{id:guid}/Read")]
        [ProducesResponseType(typeof(ServiceResult<ChatChannelItemDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Read(Guid id, ReadChannelRequest request) => CreateActionResult(await chat.ReadAsync(id, request));

        [HttpPost("Channels/{id:guid}/Typing")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Typing(Guid id) => CreateActionResult(await chat.TypingAsync(id));

        /// <summary>Mutes the conversation for the caller (Muted: true), or unmutes it.</summary>
        [HttpPut("Channels/{id:guid}/Mute")]
        [ProducesResponseType(typeof(ServiceResult<ChatDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Mute(Guid id, MuteRequest request) => CreateActionResult(await chat.MuteAsync(id, request));

        [HttpGet("Messages/{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<ChatMessageDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Message(Guid id) => CreateActionResult(await chat.GetMessageAsync(id));

        /// <summary>What a browser notification says about the message (the "notify" news names it).</summary>
        [HttpGet("Messages/{id:guid}/Notice")]
        [ProducesResponseType(typeof(ServiceResult<ChatNoticeDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Notice(Guid id) => CreateActionResult(await chat.GetNoticeAsync(id));

        /// <summary>The thread the message is in, or under: the message and its replies (before / after page them).</summary>
        [HttpGet("Messages/{id:guid}/Thread")]
        [ProducesResponseType(typeof(ServiceResult<ChatThreadDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Thread(Guid id, [FromQuery] int? before, [FromQuery] int? after) =>
            CreateActionResult(await chat.GetThreadAsync(id, before, after));

        [HttpPut("Messages/{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<ChatMessageDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Edit(Guid id, EditMessageRequest request) => CreateActionResult(await chat.EditAsync(id, request));

        [HttpDelete("Messages/{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<ChatMessageDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Delete(Guid id) => CreateActionResult(await chat.DeleteMessageAsync(id));

        /// <summary>Gives the emoji, or takes it back when the caller had given it.</summary>
        [HttpPost("Messages/{id:guid}/Reactions")]
        [ProducesResponseType(typeof(ServiceResult<ChatMessageDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> React(Guid id, ReactRequest request) => CreateActionResult(await chat.ReactAsync(id, request));

        [HttpPut("Messages/{id:guid}/Pin")]
        [ProducesResponseType(typeof(ServiceResult<ChatMessageDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Pin(Guid id, PinRequest request) => CreateActionResult(await chat.PinAsync(id, request));
    }
}
