using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// Where a status's box sits in its workflow's drawing (owner's decision 2026-12-10: the boxes are placed by hand, as in
    /// Jira): one row per status the owner has moved, in the drawing's units; a status without one is placed by itself. A
    /// status that leaves the workflow takes its place with it (TicketWorkflowBook). Not in the audit log: it is only the look.
    /// </summary>
    public class TicketWorkflowPlace
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Ticketworkflowid { get; set; }
        public Guid Ticketstatusid { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual TicketWorkflow? TicketWorkflow { get; set; }
        public virtual TicketStatus? TicketStatus { get; set; }
    }
}
