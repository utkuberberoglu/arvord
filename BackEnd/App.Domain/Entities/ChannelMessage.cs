using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A message in a channel. Number is its place in the channel (given under the channel's lock: the highest + 1).
    /// Removing it is soft (Isdeleted): the text stays in the row, the screen stops showing it. An edit keeps the text it
    /// replaces in Versions. A reply points at the message its thread is under (Parentmessageid; one level) and takes a
    /// number of the channel too; a channel's unread count is its main flow only.
    /// </summary>
    public class ChannelMessage
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Channelid { get; set; }
        public int Number { get; set; }
        /// <summary>Who wrote it (Actors; a person's actor has the person's Id).</summary>
        public Guid Actorid { get; set; }
        /// <summary>The text; a mention is written in it as &lt;@person's Id&gt; (MessageText).</summary>
        public string Body { get; set; } = string.Empty;
        public bool Isdeleted { get; set; }
        /// <summary>When it was sent.</summary>
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        /// <summary>The message whose thread it is in (null: the channel's main flow).</summary>
        public Guid? Parentmessageid { get; set; }
        /// <summary>When it was pinned to the channel (null: it is not).</summary>
        public DateTime? Pinnedat { get; set; }
        /// <summary>The text searched (mentions as names, normalized like the archive's); written with the message.</summary>
        public string? Searchtext { get; set; }
        public virtual Channel? Channel { get; set; }
        public virtual Actor? Actor { get; set; }
        public virtual ChannelMessage? Parent { get; set; }
        public virtual ICollection<ChannelMessageVersion> Versions { get; set; } = new List<ChannelMessageVersion>();
        public virtual ICollection<ChannelMessageReaction> Reactions { get; set; } = new List<ChannelMessageReaction>();
        public virtual ICollection<ChannelMessageFile> Files { get; set; } = new List<ChannelMessageFile>();
        public virtual ICollection<ChannelMessageMention> Mentions { get; set; } = new List<ChannelMessageMention>();
    }
}
