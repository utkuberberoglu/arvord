using App.Domain.Entities;
using App.Domain.Enums;
using System.Text.Json;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// A ticket filter (TicketListQuery) in one place (2026-11-06): what it lets through, in the database - the Tickets list,
    /// a saved filter and the board's quick filters all ask it - and how a saved one is written and read (ProjectFilters.Query).
    /// A sub-task is in its parent's sprint; an epic is in none (not in the backlog either). Owner "me" is whoever asks.
    /// </summary>
    public static class TicketFilter
    {
        public const string None = "none";
        public const string Backlog = "backlog";
        public const string Me = "me";
        private const int MostText = 200;

        public static IQueryable<ProjectTicket> Apply(IQueryable<ProjectTicket> tickets, IQueryable<ProjectTicketLabel> ticketLabels,
            IQueryable<ProjectTicketComponent> ticketComponents, Project project, TicketListQuery query, Guid callerId)
        {
            var text = query.Q?.Trim() ?? string.Empty;
            if (text.Length > 0)
            {
                if (TicketKeys.TryParse(text, out var keyCode, out var number) && string.Equals(keyCode, project.Code, StringComparison.OrdinalIgnoreCase))
                    tickets = tickets.Where(x => x.Number == number);
                else
                    tickets = tickets.Where(x => x.Title.Contains(text));
            }
            if (query.Type is Guid type)
                tickets = tickets.Where(x => x.Tickettypeid == type);
            if (query.Status is Guid status)
                tickets = tickets.Where(x => x.Ticketstatusid == status);
            if (query.Owner == None)
                tickets = tickets.Where(x => x.Owneruserid == null);
            else if (query.Owner == Me)
                tickets = tickets.Where(x => x.Owneruserid == callerId);
            else if (Guid.TryParse(query.Owner, out var owner))
                tickets = tickets.Where(x => x.Owneruserid == owner);
            if (query.Priority == None)
                tickets = tickets.Where(x => x.Ticketpriorityid == null);
            else if (Guid.TryParse(query.Priority, out var priority))
                tickets = tickets.Where(x => x.Ticketpriorityid == priority);
            if (query.Sprint == Backlog)
                tickets = tickets.Where(x => x.TicketType!.Kind != TicketTypeKind.Epic
                    && (x.TicketType.Kind == TicketTypeKind.SubTask ? x.Parent!.Projectsprintid == null : x.Projectsprintid == null));
            else if (Guid.TryParse(query.Sprint, out var sprint))
                tickets = tickets.Where(x => x.Projectsprintid == sprint || (x.TicketType!.Kind == TicketTypeKind.SubTask && x.Parent!.Projectsprintid == sprint));
            if (query.HideDone == true)
                tickets = tickets.Where(x => x.TicketStatus!.Category != TicketStatusCategory.Done);
            if (query.Label is Guid labelId)
            {
                var worn = ticketLabels.Where(l => l.Projectlabelid == labelId);
                tickets = tickets.Where(x => worn.Any(l => l.Projectticketid == x.Id));
            }
            // A component (2026-12-10); "none": the tickets without one.
            if (query.Component == None)
                tickets = tickets.Where(x => !ticketComponents.Any(c => c.Projectticketid == x.Id));
            else if (Guid.TryParse(query.Component, out var componentId))
            {
                var parts = ticketComponents.Where(c => c.Projectcomponentid == componentId);
                tickets = tickets.Where(x => parts.Any(c => c.Projectticketid == x.Id));
            }
            return tickets;
        }

        /// <summary>A filter as it is saved: what it lets through (not how many rows a page shows), its text cut to a short line.</summary>
        public static string Store(TicketListQuery query)
        {
            var text = query.Q?.Trim();
            return JsonSerializer.Serialize(query with { Take = null, Q = string.IsNullOrEmpty(text) ? null : text.Length > MostText ? text[..MostText] : text });
        }

        /// <summary>A saved filter (an unreadable one lets everything through).</summary>
        public static TicketListQuery Read(string stored)
        {
            try
            {
                return JsonSerializer.Deserialize<TicketListQuery>(stored) ?? Everything;
            }
            catch (JsonException)
            {
                return Everything;
            }
        }

        private static readonly TicketListQuery Everything = new(null, null, null, null, null, null, null, null, null, null);
    }
}
