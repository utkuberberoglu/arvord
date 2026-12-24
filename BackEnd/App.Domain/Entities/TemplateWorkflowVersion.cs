using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A published design (v1, v2…): steps, actions, paths, assignees, fields, step modes and pages as JSON.
    /// Made only by Publish, its content never changes; a request runs on the version it started on.
    /// </summary>
    public class TemplateWorkflowVersion
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Templateworkflowid { get; set; }
        /// <summary>1, 2, 3… per process.</summary>
        public int Number { get; set; }
        public string Content { get; set; } = string.Empty;
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        /// <summary>New requests start on it; at most one per process (UQ_TplWfVersions_Active), the others are passive.</summary>
        public bool Isactive { get; set; }
        public virtual TemplateWorkflow? TemplateWorkflow { get; set; }
    }
}
