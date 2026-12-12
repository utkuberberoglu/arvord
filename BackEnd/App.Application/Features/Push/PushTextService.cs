using App.Application.Features.Chat;
using App.Application.Features.Notifications;
using App.Application.Features.Tasks;
using App.Application.Texts;
using System.Net;

namespace App.Application.Features.Push
{
    /// <summary>
    /// What a phone shows for a push - the one place for its words, so the Android app and the iPhone's notification
    /// extension only show it. IsOpen: false when there is nothing new to say any more (the task was done meanwhile).
    /// </summary>
    public record PushTextDto
    {
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public bool IsOpen { get; set; } = true;
    }

    public interface IPushTextService
    {
        /// <summary>kind and id as the push carries them (PushNotes): message + messageId, task + stepId, ticket + ticketId.</summary>
        Task<ServiceResult<PushTextDto>> GetAsync(string? kind, Guid id);
    }

    /// <summary>The texts, from the screens' own notice answers (who may read them is checked there, as the caller).</summary>
    public sealed class PushTextService(IChatService chat, ITaskService tasks, INotificationService notifications) : IPushTextService
    {
        public async Task<ServiceResult<PushTextDto>> GetAsync(string? kind, Guid id)
        {
            switch (kind)
            {
                case PushNotes.Message:
                    var message = await chat.GetNoticeAsync(id);
                    return message.IsFail ? Fail(message.ErrorMessage, message.Status) : Ok(
                        message.Data.ChannelKind is "Direct" or "Assistant" ? message.Data.AuthorName : Text.Of("push.messageIn", new { author = message.Data.AuthorName, channel = message.Data.ChannelName }),
                        message.Data.Text);
                case PushNotes.Task:
                    var task = await tasks.NoticeAsync(id);
                    return task.IsFail ? Fail(task.ErrorMessage, task.Status) : ServiceResult<PushTextDto>.Success(new PushTextDto
                    {
                        Title = task.Data.Title,
                        Body = task.Data.Body,
                        IsOpen = task.Data.IsOpen
                    });
                case PushNotes.Ticket:
                    var notice = await notifications.TicketAsync(id);
                    if (notice.IsFail)
                        return Fail(notice.ErrorMessage, notice.Status);
                    var n = notice.Data;
                    // As the web's notification panel words it (notice-panel.ts).
                    var title = n.Kind switch
                    {
                        nameof(NoticeKind.Assigned) => Text.Of("push.assignedYou", new { who = n.ActorName, key = n.TicketKey }),
                        nameof(NoticeKind.Mentioned) => Text.Of("push.mentionedYou", new { who = n.ActorName, key = n.TicketKey }),
                        nameof(NoticeKind.Moved) => Text.Of("push.moved", new { who = n.ActorName, key = n.TicketKey }),
                        nameof(NoticeKind.Changed) => Text.Of("push.changed", new { who = n.ActorName, key = n.TicketKey }),
                        _ => Text.Of("push.commentedOn", new { who = n.ActorName, key = n.TicketKey })
                    };
                    return Ok(title, string.Join(" — ", new[] { n.TicketTitle, n.Text }.Where(t => !string.IsNullOrEmpty(t))));
                case PushNotes.Test:
                    return Ok("Arvord", Text.Of("push.works"));
                default:
                    return ServiceResult<PushTextDto>.Fail(Text.Of("push.unknownKind"), HttpStatusCode.BadRequest);
            }
        }

        private static ServiceResult<PushTextDto> Ok(string title, string body) =>
            ServiceResult<PushTextDto>.Success(new PushTextDto { Title = title, Body = body });

        private static ServiceResult<PushTextDto> Fail(List<string> errors, HttpStatusCode status) =>
            ServiceResult<PushTextDto>.Fail(errors, status);
    }
}
