using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// One member of an assignment (user decision 2026-10-07): a person, a position, a department, a department's
    /// manager, the initiator, the initiator's manager, or everyone - resolved to people when asked, never stored as
    /// people. AssigneeType says which Id is set (DB CHECK): User, Position, Department, DepartmentManager
    /// (DepartmentId), Initiator, InitiatorManager, Everyone (none). IsExcluded: its people are left out ("–").
    /// </summary>
    public class Assignee
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Assignmentid { get; set; }
        public string Assigneetype { get; set; } = string.Empty;
        public Guid? Userid { get; set; }
        public Guid? Positionid { get; set; }
        public Guid? Departmentid { get; set; }
        public bool Isexcluded { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual Assignment? Assignment { get; set; }
    }
}
