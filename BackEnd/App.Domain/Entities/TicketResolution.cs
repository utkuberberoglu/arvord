using System.ComponentModel.DataAnnotations;

namespace App.Domain.Entities
{
    /// <summary>
    /// How a finished ticket ended (2026-11-06, the work tracking plan's P3): Done, Won't do, Duplicate, Cannot reproduce... - the
    /// company's list. A ticket gets one when it enters a Done status and loses it when it leaves (TicketResolutionRule);
    /// Sortorder: the first is the one given when nobody chose.
    /// </summary>
    public class TicketResolution
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int Sortorder { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
