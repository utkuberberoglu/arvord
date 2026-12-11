using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A file uploaded to the product (table Files; user decision 2026-10-08). Only what it is lives here; its content is
    /// in the file store under its SHA-256 (the same content is kept once). Whose it is, is kept by the owner's own link
    /// (an item's images, later a step's attachments) - never a "type of owner" column here.
    /// </summary>
    public class UploadedFile
    {
        [Key]
        public Guid Id { get; set; }
        public byte[] Sha256 { get; set; } = [];
        public long Size { get; set; }
        public string Contenttype { get; set; } = string.Empty;
        public string Filename { get; set; } = string.Empty;
        /// <summary>Who uploaded it (Actors).</summary>
        public Guid Actorid { get; set; }
        public DateTime Createdat { get; set; }
    }
}
