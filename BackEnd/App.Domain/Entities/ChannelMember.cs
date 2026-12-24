using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A person's own state in a channel. In a public channel the row means "joined" (leaving removes it); in a private
    /// one the list decides who may see it and the row comes with the first read (or when it is muted); in a direct
    /// message the rows are its people, written when it is opened and never changed. LastReadNumber: the highest message
    /// number they have read. Mutedat: they muted it - not bold, no notifications, not in the menu's count (a message
    /// that mentions them still is).
    /// </summary>
    public class ChannelMember
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Channelid { get; set; }
        public Guid Userid { get; set; }
        public int Lastreadnumber { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        /// <summary>When they muted the conversation (null: it is not muted).</summary>
        public DateTime? Mutedat { get; set; }
        public virtual Channel? Channel { get; set; }
        public virtual User? User { get; set; }
    }
}
