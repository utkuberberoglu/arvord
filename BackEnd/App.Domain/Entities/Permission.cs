using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace App.Domain.Entities
{

    /// <summary>
    /// A permission rule: a code (PermissionCatalog), optionally for one process (TemplateWorkflowId; null =
    /// the general rule, which a process without its own rule follows). Who has it is its assignment (user decision
    /// 2026-10-07): people, positions and departments; a left-out one (IsExcluded) is denied, always. No assignment:
    /// nobody. Administrators have every permission.
    /// </summary>
    public class Permission
    {
        [Key]
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public Guid? Templateworkflowid { get; set; }
        /// <summary>
        /// The project the rule is for (work tracking, project.* codes); null: a general rule or a process's. Never set
        /// together with Templateworkflowid (CHECK in the database). A general rule has both null.
        /// </summary>
        public Guid? Projectid { get; set; }
        public Guid? Assignmentid { get; set; }
        /// <summary>When the row was added. Kept when it is saved (TimestampInterceptor) unless the code gave it.</summary>
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual Assignment? Assignment { get; set; }

        /// <summary>Its assignment's rows (none without an assignment); load with Assignment.Assignees.</summary>
        [NotMapped] public IReadOnlyList<Assignee> Assignees => Assignment?.Assignees.ToList() ?? [];
    }
}
