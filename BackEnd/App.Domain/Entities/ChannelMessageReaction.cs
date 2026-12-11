using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>A reaction (an emoji) a person gave a message: one row a person an emoji; taking it back removes the row.</summary>
    public class ChannelMessageReaction
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Channelmessageid { get; set; }
        public Guid Userid { get; set; }
        public string Emoji { get; set; } = string.Empty;
        public DateTime Createdat { get; set; }
        public virtual ChannelMessage? Message { get; set; }
        public virtual User? User { get; set; }
    }
}
