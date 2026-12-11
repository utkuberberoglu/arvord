using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace App.Domain.Entities
{
    /// <summary>
    /// A person's dated delegation: while it runs, the people its assignment reaches (people, positions, departments;
    /// a left-out one is not; user decision 2026-10-07) can do the person's tasks too. The person themselves is never
    /// their own delegate, even when the list reaches them.
    /// </summary>
    public class Delegation
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Fromuserid { get; set; }
        public Guid Assignmentid { get; set; }
        public DateTime Startdate { get; set; }
        public DateTime Enddate { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual User? FromUser { get; set; }
        public virtual Assignment? Assignment { get; set; }

        /// <summary>Its delegates' rows; load with Assignment.Assignees.</summary>
        [NotMapped] public IReadOnlyList<Assignee> Delegates => Assignment?.Assignees.ToList() ?? [];
    }
}
