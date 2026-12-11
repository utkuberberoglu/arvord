using Microsoft.EntityFrameworkCore;
namespace App.Domain.Entities
{
    /// <summary>
    /// A person a message mentions (user decision 2026-10-15): taken from its text (MessageText) when it is written or
    /// edited, kept so that "messages that mention me" and the @ count are found without reading the texts.
    /// </summary>
    [PrimaryKey(nameof(Channelmessageid), nameof(Userid))]
    public class ChannelMessageMention
    {
        public Guid Channelmessageid { get; set; }
        public Guid Userid { get; set; }
        public virtual ChannelMessage? Message { get; set; }
        public virtual User? User { get; set; }
    }
}
