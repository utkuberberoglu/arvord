using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// The text an edit replaced, and when (user decision 2026-10-15: a message is edited, its old text is kept). Who
    /// edited is always who wrote it, so it is not stored. Written once, never changed.
    /// </summary>
    public class ChannelMessageVersion
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Channelmessageid { get; set; }
        public string Body { get; set; } = string.Empty;
        /// <summary>When the text was replaced.</summary>
        public DateTime Createdat { get; set; }
        public virtual ChannelMessage? Message { get; set; }
    }
}
