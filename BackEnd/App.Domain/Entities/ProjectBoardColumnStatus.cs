using Microsoft.EntityFrameworkCore;
namespace App.Domain.Entities
{
    /// <summary>
    /// The column a status shows in on a project's board. The key is (project, status): a status is in one column of a
    /// project. A ticket whose status has no row is not on the board.
    /// </summary>
    [PrimaryKey(nameof(Projectid), nameof(Ticketstatusid))]
    public class ProjectBoardColumnStatus
    {
        public Guid Projectid { get; set; }
        public Guid Ticketstatusid { get; set; }
        public Guid Projectboardcolumnid { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the status was moved to another column (null: never). Kept when it is saved (TimestampInterceptor).</summary>
        public DateTime? Updatedat { get; set; }
        public virtual ProjectBoardColumn? Column { get; set; }
        public virtual TicketStatus? TicketStatus { get; set; }
    }
}
