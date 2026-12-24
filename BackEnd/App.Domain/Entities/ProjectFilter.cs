using System.ComponentModel.DataAnnotations;

namespace App.Domain.Entities
{
    /// <summary>
    /// A saved filter of a project's ticket list (2026-11-06): a person's own (UserId; IsShared: everyone who may see the
    /// project lists it too) or the board's quick filter (UserId null, made by who administers the project). Query is the
    /// list's filter as it is asked (TicketListQuery, written and read by TicketFilter) - the one definition of a filter.
    /// </summary>
    public class ProjectFilter
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectid { get; set; }
        public Guid? Userid { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Query { get; set; } = string.Empty;
        public bool Isshared { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
