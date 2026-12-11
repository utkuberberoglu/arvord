using App.Application;
using App.Application.Features.Notifications;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// The caller's notifications (user decision 2026-10-27): a ticket given to them, a mention, a comment on their
    /// ticket - the latest first -, the menu's badge, and "read" (they opened the panel; not a page of its own: it opens
    /// over any page). Everyone's; what is in it is worked out by the service (TicketNotices) from what the caller may see.
    /// </summary>
    public class NotificationsController(INotificationService notifications, IInboxService inbox) : CustomBaseController
    {
        /// <summary>The phone's Notifications: the caller's waiting tasks and their ticket notifications (the first page).</summary>
        [HttpGet("Inbox")]
        [ProducesResponseType(typeof(ServiceResult<InboxDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Inbox() => CreateActionResult(await inbox.GetAsync());

        /// <summary>A page of them; before: the ones older than that moment (the last one's At).</summary>
        [HttpGet]
        [ProducesResponseType(typeof(ServiceResult<NotificationsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Get([FromQuery] DateTime? before) => CreateActionResult(await notifications.GetAsync(before));

        [HttpGet("Badge")]
        [ProducesResponseType(typeof(ServiceResult<NotificationBadgeDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Badge() => CreateActionResult(await notifications.BadgeAsync());

        /// <summary>The ones until now are read.</summary>
        [HttpPut("Read")]
        [ProducesResponseType(typeof(ServiceResult<NotificationBadgeDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Read() => CreateActionResult(await notifications.ReadAsync());

        /// <summary>The caller's latest notification about a ticket: what a phone shows for its push notification.</summary>
        [HttpGet("Ticket/{ticketId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<NotificationDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Ticket(Guid ticketId) => CreateActionResult(await notifications.TicketAsync(ticketId));
    }
}
