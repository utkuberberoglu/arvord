using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A link between two tickets (they may be of different projects): the source shows the type's OutwardName, the
    /// target its InwardName. Written once; a change is a removal and a new link.
    /// </summary>
    public class ProjectTicketLink
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Sourceticketid { get; set; }
        public Guid Targetticketid { get; set; }
        public Guid Ticketlinktypeid { get; set; }
        /// <summary>Who added it (Actors).</summary>
        public Guid Actorid { get; set; }
        public DateTime Createdat { get; set; }
        public virtual TicketLinkType? LinkType { get; set; }
        public virtual ProjectTicket? Source { get; set; }
        public virtual ProjectTicket? Target { get; set; }
    }
}
