using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>Time logged on a ticket: who worked, from when, for how many minutes. The total and what remains are derived.</summary>
    public class ProjectTicketWorklog
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectticketid { get; set; }
        public Guid Userid { get; set; }
        public DateTime Startedat { get; set; }
        public int Minutes { get; set; }
        public string? Note { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual User? User { get; set; }
    }
}
