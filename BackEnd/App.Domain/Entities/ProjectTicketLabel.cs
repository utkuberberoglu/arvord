using Microsoft.EntityFrameworkCore;
namespace App.Domain.Entities
{
    /// <summary>A label a ticket wears (from its own project's list); the row goes when it is taken off.</summary>
    [PrimaryKey(nameof(Projectticketid), nameof(Projectlabelid))]
    public class ProjectTicketLabel
    {
        public Guid Projectticketid { get; set; }
        public Guid Projectlabelid { get; set; }
        /// <summary>When it was put on.</summary>
        public DateTime Createdat { get; set; }
        public virtual ProjectLabel? Label { get; set; }
    }
}
