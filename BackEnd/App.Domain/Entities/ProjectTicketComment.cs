using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>A comment on a ticket. Removing it is soft (Isdeleted): the row stays, the screen stops showing it.</summary>
    public class ProjectTicketComment
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectticketid { get; set; }
        /// <summary>Who wrote it (Actors; a person's actor has the person's Id).</summary>
        public Guid Actorid { get; set; }
        public string Body { get; set; } = string.Empty;
        /// <summary>Its words as they are searched (TicketSearchText), written with the body: what the full-text index reads.</summary>
        public string? Searchtext { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual ProjectTicket? Ticket { get; set; }
        public virtual Actor? Actor { get; set; }
    }
}
