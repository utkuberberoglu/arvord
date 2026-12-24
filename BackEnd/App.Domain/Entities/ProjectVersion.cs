using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace App.Domain.Entities
{
    /// <summary>
    /// A project's version (release; 2026-11-06, the work tracking plan's P3): what is shipped together. Its state is its own -
    /// released or not, archived or not (a person decides both); late, its progress and its tickets are derived.
    /// </summary>
    public class ProjectVersion
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectid { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime? Startdate { get; set; }
        public DateTime? Releasedate { get; set; }
        public bool Isreleased { get; set; }
        public bool Isarchived { get; set; }
        public int Sortorder { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }

    /// <summary>A ticket in a version: Kind Fix (shipped in it) or Affects (found in it).</summary>
    [PrimaryKey(nameof(Projectticketid), nameof(Projectversionid), nameof(Kind))]
    public class ProjectTicketVersion
    {
        public Guid Projectticketid { get; set; }
        public Guid Projectversionid { get; set; }
        public string Kind { get; set; } = string.Empty;
        public DateTime Createdat { get; set; }
    }

    /// <summary>The kinds of a ticket's version (ProjectTicketVersions.Kind).</summary>
    public static class TicketVersionKinds
    {
        public const string Fix = "Fix";
        public const string Affects = "Affects";
    }
}
