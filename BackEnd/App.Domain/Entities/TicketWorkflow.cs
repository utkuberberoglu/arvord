using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// The path a ticket may take between statuses (apart from the process engine: a ticket's status is on its own
    /// row). A new ticket starts in the initial status; the moves it may make are the workflow's transitions. Its
    /// statuses are not listed anywhere else: the initial one and the transitions' ends. A template (no project) is
    /// where a new project starts from; a project edits only its own copy (user decision 2026-10-30).
    /// </summary>
    public class TicketWorkflow
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>The status a new ticket starts in.</summary>
        public Guid Initialstatusid { get; set; }
        /// <summary>The project whose own workflow it is; null: a template (Administration).</summary>
        public Guid? Projectid { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual TicketStatus? InitialStatus { get; set; }
        public virtual ICollection<TicketWorkflowTransition> Transitions { get; set; } = new List<TicketWorkflowTransition>();
        /// <summary>Where its statuses' boxes sit in its drawing (the ones the owner placed).</summary>
        public virtual ICollection<TicketWorkflowPlace> Places { get; set; } = new List<TicketWorkflowPlace>();
    }
}
