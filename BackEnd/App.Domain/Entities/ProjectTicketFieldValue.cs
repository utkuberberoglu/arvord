using Microsoft.EntityFrameworkCore;
namespace App.Domain.Entities
{
    /// <summary>
    /// A ticket's value of a custom field: exactly one of the typed columns, by the field's type (the database checks
    /// one; TicketBook checks which). A field with no value has no row.
    /// </summary>
    [PrimaryKey(nameof(Projectticketid), nameof(Ticketfieldid))]
    public class ProjectTicketFieldValue
    {
        public Guid Projectticketid { get; set; }
        public Guid Ticketfieldid { get; set; }
        public string? Textvalue { get; set; }
        public decimal? Numbervalue { get; set; }
        public DateTime? Datevalue { get; set; }
        public bool? Boolvalue { get; set; }
        public Guid? Ticketfieldoptionid { get; set; }
        public Guid? Userid { get; set; }
        /// <summary>When the value last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
