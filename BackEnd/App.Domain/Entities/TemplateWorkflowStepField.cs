using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>How a field shows on a step: ReadOnly, Editable or Required. No row: hidden on that step.</summary>
[PrimaryKey(nameof(Templateworkflowstepid),nameof(Templateworkflowfieldid))]
    public class TemplateWorkflowStepField
    {
        public Guid Templateworkflowstepid { get; set; }
        public Guid Templateworkflowfieldid { get; set; }
        public string Mode { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual TemplateWorkflowStep? TemplateWorkflowStep { get; set; }
        public virtual TemplateWorkflowField? TemplateWorkflowField { get; set; }
    }
}
