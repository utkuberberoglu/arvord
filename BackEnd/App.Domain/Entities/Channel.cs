using App.Domain.Enums;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A chat channel (user decision 2026-10-15): Public, Private (its people: Assignment, a "who" list) or Direct (its
    /// people: Members, fixed when it is opened). An archived channel is still shown and can no longer be written to.
    /// Who opened it is not kept: its members run it.
    /// </summary>
    public class Channel
    {
        [Key]
        public Guid Id { get; set; }
        public ChannelKind Kind { get; set; }
        /// <summary>Null for a direct message.</summary>
        public string? Name { get; set; }
        public string? Topic { get; set; }
        /// <summary>A private channel's people; null for the others.</summary>
        public Guid? Assignmentid { get; set; }
        /// <summary>When it was archived (null: open).</summary>
        public DateTime? Archivedat { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual Assignment? Assignment { get; set; }
        public virtual ICollection<ChannelMember> Members { get; set; } = new List<ChannelMember>();
        public virtual ICollection<ChannelMessage> Messages { get; set; } = new List<ChannelMessage>();
    }
}
