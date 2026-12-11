using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>A column of a project's board (one board per project); the statuses shown in it are its Statuses.</summary>
    public class ProjectBoardColumn
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectid { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>Left to right.</summary>
        public int Sortorder { get; set; }
        /// <summary>How many cards it should hold at most (null: no limit): more is shown as a warning, never refused.</summary>
        public int? Wiplimit { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual Project? Project { get; set; }
        public virtual ICollection<ProjectBoardColumnStatus> Statuses { get; set; } = new List<ProjectBoardColumnStatus>();
    }
}
