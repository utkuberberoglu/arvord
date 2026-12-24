using Microsoft.EntityFrameworkCore;

namespace App.Domain.Entities
{
    /// <summary>
    /// A key a ticket had before it moved to another project (2026-11-06, the work tracking plan's P3): the old key still opens it,
    /// and its number is never given again in that project (TicketBook's next number counts these too).
    /// </summary>
    [PrimaryKey(nameof(Projectid), nameof(Number))]
    public class ProjectTicketFormerKey
    {
        public Guid Projectid { get; set; }
        public int Number { get; set; }
        public Guid Projectticketid { get; set; }
        public DateTime Createdat { get; set; }
    }
}
