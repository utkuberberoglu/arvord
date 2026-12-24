using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>A priority a ticket may have (Highest ... Lowest); Sortorder: the most important first.</summary>
    public class TicketPriority
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Sortorder { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
