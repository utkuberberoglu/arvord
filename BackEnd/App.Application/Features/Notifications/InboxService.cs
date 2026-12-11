using App.Application.Features.Dashboard;
using App.Application.Features.Dashboard.Dto;

namespace App.Application.Features.Notifications
{
    /// <summary>
    /// The phone's Notifications (user decision 2026-10-29: under the avatar at the top right, not a tab): what waits for the
    /// person - their tasks, as Home lists them - and their ticket notifications, the latest first (the first page; older
    /// ones with GET api/Notifications?before=). Chat keeps its own tab and its own number.
    /// </summary>
    public record InboxDto
    {
        public List<PendingStepDto> Tasks { get; set; } = new();
        public NotificationsDto Notices { get; set; } = new();
    }

    public interface IInboxService
    {
        Task<ServiceResult<InboxDto>> GetAsync();
    }

    public sealed class InboxService(IDashboardService dashboard, INotificationService notifications) : IInboxService
    {
        public async Task<ServiceResult<InboxDto>> GetAsync()
        {
            var tasks = await dashboard.WaitingAsync();
            if (tasks.IsFail)
                return ServiceResult<InboxDto>.Fail(tasks.ErrorMessage!, tasks.Status);
            var notices = await notifications.GetAsync(null);
            return ServiceResult<InboxDto>.Success(new InboxDto
            {
                Tasks = tasks.Data!,
                Notices = notices.IsFail ? new NotificationsDto() : notices.Data!
            });
        }
    }
}
