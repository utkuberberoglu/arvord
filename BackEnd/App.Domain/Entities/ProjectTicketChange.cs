using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// One save of a ticket in its history: who, when, and which change of the ticket it was (Number). Only what the
    /// save replaced is kept: the status it left (Oldstatusid, typed) and, in its items, the earlier value of every
    /// other column that changed. The new value is not stored - it is the next change's old value, or the ticket's
    /// current one. Opening a ticket is not a change. Written once, never updated.
    /// </summary>
    public class ProjectTicketChange
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectticketid { get; set; }
        public int Number { get; set; }
        /// <summary>Who made it (Actors).</summary>
        public Guid Actorid { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>The status the ticket left; null: the status did not change.</summary>
        public Guid? Oldstatusid { get; set; }
        public virtual ProjectTicket? Ticket { get; set; }
        public virtual Actor? Actor { get; set; }
        public virtual TicketStatus? OldStatus { get; set; }
        public virtual ICollection<ProjectTicketChangeItem> Items { get; set; } = new List<ProjectTicketChangeItem>();
    }
}
