using App.Domain.Enums;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A kind of ticket every project may use (work tracking; user decision 2026-10-13): Epic, Story, Task, Bug,
    /// Sub-task... The name is the customer's; Kind is what the parent rule reads. Which projects use it, and with which
    /// workflow: ProjectTicketType.
    /// </summary>
    public class TicketType
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public TicketTypeKind Kind { get; set; }
        /// <summary>Whose it is (2026-11-06): null, the company's (every project may use it); a project's own (only that project's setup uses it).</summary>
        public Guid? Projectid { get; set; }
        public int Sortorder { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
