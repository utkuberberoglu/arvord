using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// How a link between two tickets reads from both sides (shared definition): the source shows OutwardName ("blocks"),
    /// the target InwardName ("is blocked by").
    /// </summary>
    public class TicketLinkType
    {
        [Key]
        public Guid Id { get; set; }
        public string Outwardname { get; set; } = string.Empty;
        public string Inwardname { get; set; } = string.Empty;
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
