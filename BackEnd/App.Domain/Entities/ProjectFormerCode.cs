using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A code a project had before (user decision 2026-10-30): an old key or link (ERP-12) still opens the ticket, and no
    /// other project takes the code. Written once; when the project takes the code back, the row goes.
    /// </summary>
    public class ProjectFormerCode
    {
        [Key]
        public string Code { get; set; } = string.Empty;
        public Guid Projectid { get; set; }
        /// <summary>When it stopped being the project's code.</summary>
        public DateTime Createdat { get; set; }
    }
}
