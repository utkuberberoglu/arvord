using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A ticket: one piece of work in a project (the work tracker's central table). Its key is not stored: the
    /// project's code and Number (ERP-12). Its status lives here only; the workflow it follows is its project's for its
    /// type (ProjectTicketType). Who has it is Owneruserid (the screen's "Assignee"); who may move it is a permission,
    /// not a column. Written through one gate only (TicketBook), which also records its history.
    /// </summary>
    public class ProjectTicket
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectid { get; set; }
        /// <summary>Its number within the project (the 12 of ERP-12).</summary>
        public int Number { get; set; }
        public Guid Tickettypeid { get; set; }
        /// <summary>Null: no priority given.</summary>
        public Guid? Ticketpriorityid { get; set; }
        public Guid Ticketstatusid { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        /// <summary>The ticket above it (an epic over standard tickets, a standard ticket over sub-tasks).</summary>
        public Guid? Parentticketid { get; set; }
        public DateTime? Duedate { get; set; }
        /// <summary>Who opened it.</summary>
        public Guid Reporteruserid { get; set; }
        /// <summary>Who has it (the screen's "Assignee"); null: nobody.</summary>
        public Guid? Owneruserid { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        /// <summary>The sprint it is in (null: the backlog). A sub-task has none of its own: its parent's.</summary>
        public Guid? Projectsprintid { get; set; }
        /// <summary>Its place in the backlog and in its board column (sparse numbers; null: after the ranked ones).</summary>
        public long? Backlogrank { get; set; }
        public decimal? Storypoints { get; set; }
        public int? Estimateminutes { get; set; }
        /// <summary>Who watches it: a "who" list of its own (null: nobody).</summary>
        public Guid? Watchassignmentid { get; set; }
        /// <summary>
        /// Its title and description as words are searched (TicketSearchText: mentions by name, normalized like
        /// SearchText): what the full-text index reads. Written by TicketBook with the title and the description.
        /// </summary>
        public string? Searchtext { get; set; }
        /// <summary>How it ended (null: not finished): given when it enters a Done status, taken when it leaves (TicketResolutionRule).</summary>
        public Guid? Ticketresolutionid { get; set; }
        /// <summary>The day work on it is planned to start.</summary>
        public DateTime? Startdate { get; set; }
        /// <summary>Flagged: something holds it up.</summary>
        public bool Isflagged { get; set; }
        /// <summary>The time still needed as a person said it (null: the estimate less the time logged).</summary>
        public int? Remainingminutes { get; set; }
        /// <summary>Where it happens (the system, the browser, the version), rich text like the description.</summary>
        public string? Environment { get; set; }
        public virtual Project? Project { get; set; }
        public virtual TicketType? TicketType { get; set; }
        public virtual TicketPriority? TicketPriority { get; set; }
        public virtual TicketStatus? TicketStatus { get; set; }
        public virtual ProjectTicket? Parent { get; set; }
        public virtual ProjectSprint? Sprint { get; set; }
        public virtual User? Reporter { get; set; }
        public virtual User? Owner { get; set; }
        public virtual ICollection<ProjectTicket> Children { get; set; } = new List<ProjectTicket>();
        public virtual ICollection<ProjectTicketComment> Comments { get; set; } = new List<ProjectTicketComment>();
        public virtual ICollection<ProjectTicketFile> Files { get; set; } = new List<ProjectTicketFile>();
        public virtual ICollection<ProjectTicketChange> Changes { get; set; } = new List<ProjectTicketChange>();
    }
}
