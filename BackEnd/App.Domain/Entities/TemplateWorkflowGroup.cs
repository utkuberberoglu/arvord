using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A group of processes in the menu (user decision 2026-10-08): Processes → Products, Buying, Sales… One level; the
    /// processes and their list pages are shown under it. Its name lives only here. An administrator makes it and puts
    /// processes in it (Design); it is not part of a version.
    /// </summary>
    public class TemplateWorkflowGroup
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Sortorder { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual ICollection<TemplateWorkflow> TemplateWorkflows { get; set; } = new List<TemplateWorkflow>();
    }
}
