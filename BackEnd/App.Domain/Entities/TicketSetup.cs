using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A setup of the work tracker (2026-11-06, the two project kinds): which ticket types a project uses, each type's
    /// workflow, and each type's custom fields. A setup is the company's (ProjectId null: shared by every project that
    /// points to it, Projects.TicketSetupId; the administration changes it) or one project's own (ProjectId: that
    /// project's; its administrators change it). Which kind a project is follows from it: a project that points to a
    /// company setup shares it, one that points to none uses its own - nothing else stores it (ProjectSetup).
    /// </summary>
    public class TicketSetup
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        /// <summary>Whose it is: null, the company's (shared); a project's own (one at most per project).</summary>
        public Guid? Projectid { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual ICollection<TicketSetupType> Types { get; set; } = new List<TicketSetupType>();
    }

    /// <summary>A ticket type a setup uses and the workflow it follows there (until 2026-11-06 a project's own row: ProjectTicketTypes).</summary>
    [PrimaryKey(nameof(Ticketsetupid), nameof(Tickettypeid))]
    public class TicketSetupType
    {
        public Guid Ticketsetupid { get; set; }
        public Guid Tickettypeid { get; set; }
        public Guid Ticketworkflowid { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual TicketSetup? TicketSetup { get; set; }
        public virtual TicketType? TicketType { get; set; }
        public virtual TicketWorkflow? TicketWorkflow { get; set; }
    }

    /// <summary>A custom field a ticket type has in a setup, required or not, in its order (until 2026-11-06: ProjectTicketTypeFields).</summary>
    [PrimaryKey(nameof(Ticketsetupid), nameof(Tickettypeid), nameof(Ticketfieldid))]
    public class TicketSetupField
    {
        public Guid Ticketsetupid { get; set; }
        public Guid Tickettypeid { get; set; }
        public Guid Ticketfieldid { get; set; }
        public bool Isrequired { get; set; }
        public int Sortorder { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
