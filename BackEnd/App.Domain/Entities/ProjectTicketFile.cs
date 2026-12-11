using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// An attachment: ties an uploaded file (Files) to its ticket. A file belongs to one ticket (the key is the file).
    /// Who uploaded it and when are the file's own (UploadedFile).
    /// </summary>
    public class ProjectTicketFile
    {
        [Key]
        public Guid Fileid { get; set; }
        public Guid Projectticketid { get; set; }
        public virtual UploadedFile? File { get; set; }
        public virtual ProjectTicket? Ticket { get; set; }
    }
}
