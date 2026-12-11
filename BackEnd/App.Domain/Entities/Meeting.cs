using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A meeting (user decision 2026-10-15): started from a channel or a direct message, where its card (a message) stays.
    /// Its channel, who started it and when are the card's. Its Id is also the media server's room name. Endedat: it
    /// ended - nobody was in it for a while after the last one left.
    /// </summary>
    public class Meeting
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Channelmessageid { get; set; }
        public DateTime? Endedat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual ChannelMessage? Message { get; set; }
        public virtual ICollection<MeetingParticipant> Participants { get; set; } = new List<MeetingParticipant>();
    }
}
