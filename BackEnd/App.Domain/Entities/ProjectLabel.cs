using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>A label of a project's list; a ticket of the project wears it (ProjectTicketLabel).</summary>
    public class ProjectLabel
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectid { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
