using App.Application.Texts;
using App.Domain.Entities;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// A ticket's resolution follows its status (2026-11-06, the work tracking plan's P3): a ticket in a Done status has one - the
    /// one chosen, else the first of the company's list - and a ticket in any other status has none. The one place both are
    /// decided: TicketBook calls it whenever a status changes (opening, a move) and refuses a resolution set by hand on a
    /// ticket that is not done.
    /// </summary>
    public static class TicketResolutionRule
    {
        public static string NotDone => Text.Of("tickets.resolutionNotDone");

        /// <summary>After the ticket's status changed: done keeps (or gets) a resolution, not done has none.</summary>
        public static void Apply(ProjectTicket ticket, bool isDone, Guid? first)
        {
            if (!isDone)
                ticket.Ticketresolutionid = null;
            else
                ticket.Ticketresolutionid ??= first;
        }
    }
}
