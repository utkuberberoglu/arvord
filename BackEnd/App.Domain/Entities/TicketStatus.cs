using App.Domain.Enums;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A status a ticket may be in (To Do, In Progress, Done...), shared by every workflow. Its category is one of the
    /// three fixed groups - to do (the start), in progress (the intermediate ones), done (closing: the ticket is resolved there);
    /// a status in use keeps its category. Its settings (owner, 2026-12-10): passive - no ticket moves into it any more and no
    /// workflow takes it anew, the tickets in it may still leave; never a workflow's start -; and who hears when a ticket moves
    /// into it (its own Assignments list: people, positions, departments, a denied row winning; null: only the ticket's people).
    /// </summary>
    public class TicketStatus
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public TicketStatusCategory Category { get; set; }
        /// <summary>Whose it is (2026-11-06): null, the company's (every project may use it); a project's own (only that project's setup uses it).</summary>
        public Guid? Projectid { get; set; }
        public bool Isdeleted { get; set; }
        public bool Ispassive { get; set; }
        public Guid? Notifyassignmentid { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
