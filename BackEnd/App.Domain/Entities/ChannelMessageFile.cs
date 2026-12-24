using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// An attachment: ties an uploaded file (Files) to its message. A file belongs to one message (the key is the file).
    /// Who uploaded it and when are the file's own (UploadedFile).
    /// </summary>
    public class ChannelMessageFile
    {
        [Key]
        public Guid Fileid { get; set; }
        public Guid Channelmessageid { get; set; }
        public virtual UploadedFile? File { get; set; }
        public virtual ChannelMessage? Message { get; set; }
    }
}
