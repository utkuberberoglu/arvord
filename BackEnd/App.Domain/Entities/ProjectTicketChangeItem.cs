using Microsoft.EntityFrameworkCore;
namespace App.Domain.Entities
{
    /// <summary>
    /// A column (other than the status) a change of a ticket replaced: its name and the value it had before. Ids are
    /// kept as ids; the screen reads their names when it shows the history.
    /// </summary>
    [PrimaryKey(nameof(Projectticketchangeid), nameof(Field))]
    public class ProjectTicketChangeItem
    {
        public Guid Projectticketchangeid { get; set; }
        /// <summary>The changed column's name (the ticket's table column, e.g. "OwnerUserId").</summary>
        public string Field { get; set; } = string.Empty;
        public string? Oldvalue { get; set; }
        public virtual ProjectTicketChange? Change { get; set; }
    }
}
