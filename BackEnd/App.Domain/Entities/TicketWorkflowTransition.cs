using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A move a workflow allows: from a status (null: from any status) to a status, under the name the button shows
    /// ("Start progress"). A move without a row cannot be made. Who may take it (owner's decision 2026-12-10): its own
    /// list (Assignmentid; people, positions, departments, denial winning) on top of the project's ticket.transition
    /// permission; no list - everyone who has that permission.
    /// </summary>
    public class TicketWorkflowTransition
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Ticketworkflowid { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>Null: from any status.</summary>
        public Guid? Fromstatusid { get; set; }
        public Guid Tostatusid { get; set; }
        /// <summary>Who may take the move (null: whoever may move tickets in the project).</summary>
        public Guid? Assignmentid { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual TicketWorkflow? TicketWorkflow { get; set; }
        public virtual TicketStatus? FromStatus { get; set; }
        public virtual TicketStatus? ToStatus { get; set; }
        public virtual Assignment? Assignment { get; set; }
    }
}
