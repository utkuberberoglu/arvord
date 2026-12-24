using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A project of the work tracker (user decision 2026-10-13): the container of its tickets. A project has tickets
    /// (ProjectTicket), never the other way round - the names say so (Projects, ProjectTickets, ProjectTicketComments).
    /// Code is the start of its tickets' keys (ERP-12) and is never given again, even after the project is deleted.
    /// </summary>
    public class Project
    {
        [Key]
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>The person responsible for it; administers it without a permission row.</summary>
        public Guid Leaduserid { get; set; }
        /// <summary>
        /// The company setup it shares (2026-11-06: a shared-setup project; the administration changes it); null: it uses
        /// its own setup (an independent project - TicketSetups.ProjectId is this project; its administrators change it).
        /// </summary>
        public Guid? Ticketsetupid { get; set; }
        /// <summary>What it is about, in a few lines (null: nothing said).</summary>
        public string? Description { get; set; }
        /// <summary>Its group in the projects list (null: none).</summary>
        public Guid? Projectcategoryid { get; set; }
        /// <summary>Its colour: one of the product's tones (ProjectTones; null: the product's own).</summary>
        public string? Tone { get; set; }
        /// <summary>Archived: read only and out of the lists; its keys still open (2026-11-06).</summary>
        public bool Isarchived { get; set; }
        /// <summary>Removed: in the trash, where it can be brought back; its code is never given again.</summary>
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual User? LeadUser { get; set; }
        public virtual ICollection<ProjectBoardColumn> BoardColumns { get; set; } = new List<ProjectBoardColumn>();
        /// <summary>The features it has turned on (Backlog, Sprints, Estimation).</summary>
        public virtual ICollection<ProjectFeature> Features { get; set; } = new List<ProjectFeature>();
    }
}
