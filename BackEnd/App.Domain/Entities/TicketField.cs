using App.Domain.Enums;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>A custom field the administrator adds (shared definition); a project puts it on its ticket types (ProjectTicketTypeField).</summary>
    public class TicketField
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public TicketFieldType Datatype { get; set; }
        /// <summary>Whose it is (2026-11-06): null, the company's (every project may use it); a project's own (only that project's setup uses it).</summary>
        public Guid? Projectid { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        /// <summary>The choices of an Option field.</summary>
        public virtual ICollection<TicketFieldOption> Options { get; set; } = new List<TicketFieldOption>();
    }
}
