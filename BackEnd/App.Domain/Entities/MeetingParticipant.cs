using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// One time someone was in a meeting: who (Actors; a person's actor has the person's Id), when they came in, when they
    /// went (Leftat null: they are in). Once the meeting is over, who was in it is known only from these rows.
    /// </summary>
    public class MeetingParticipant
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Meetingid { get; set; }
        public Guid Actorid { get; set; }
        public DateTime Joinedat { get; set; }
        public DateTime? Leftat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual Meeting? Meeting { get; set; }
        public virtual Actor? Actor { get; set; }
    }
}
