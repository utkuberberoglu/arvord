using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A sprint of a project: the tickets planned for a stretch of time. Its state is not stored - it is read from its
    /// dates: not started (Startedat null), running (started, not completed), closed (both). A project has one running
    /// sprint at most. A ticket is in it by ProjectTicket.Projectsprintid; a sub-task has none of its own, it is in
    /// its parent's.
    /// </summary>
    public class ProjectSprint
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectid { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Goal { get; set; }
        /// <summary>The day it is planned to end; needed once it is started.</summary>
        public DateTime? Enddate { get; set; }
        /// <summary>Null: not started.</summary>
        public DateTime? Startedat { get; set; }
        /// <summary>Null: not closed.</summary>
        public DateTime? Completedat { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual Project? Project { get; set; }
    }
}
