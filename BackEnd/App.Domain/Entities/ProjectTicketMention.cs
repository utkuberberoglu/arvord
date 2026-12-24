using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A person a ticket mentions (user decision 2026-10-27): taken from the text of its description or of a comment
    /// (MessageText) when it is written or edited; the row is never changed, only added or removed. Who mentioned them and
    /// when is not kept: it is the comment's (Projectticketcommentid), or the description's change (Projectticketchangeid),
    /// or - both null - the ticket being opened with it (ProjectTickets.CreatedAt, ReporterUserId).
    /// </summary>
    public class ProjectTicketMention
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectticketid { get; set; }
        /// <summary>In this comment; null: in the description.</summary>
        public Guid? Projectticketcommentid { get; set; }
        /// <summary>The description got it with this change; null (and no comment): when the ticket was opened.</summary>
        public Guid? Projectticketchangeid { get; set; }
        /// <summary>The person mentioned.</summary>
        public Guid Userid { get; set; }
        public virtual ProjectTicket? Ticket { get; set; }
        public virtual ProjectTicketComment? Comment { get; set; }
        public virtual ProjectTicketChange? Change { get; set; }
        public virtual User? User { get; set; }
    }
}
