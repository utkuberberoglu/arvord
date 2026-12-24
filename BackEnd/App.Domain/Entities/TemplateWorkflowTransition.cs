using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{

    public class TemplateWorkflowTransition
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Fromstepid { get; set; }
        public Guid Tostepid { get; set; }
        // No condition column: a condition is process code tied to this row's Id (README decision 2).
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public Guid? Templateworkflowstepactionid { get; set; }
        public virtual TemplateWorkflowStepAction? TemplateWorkflowStepAction { get; set; }
        public virtual TemplateWorkflowStep? FromStep { get; set; }
        public virtual TemplateWorkflowStep? ToStep { get; set; }

        /// <summary>
        /// An automatic path (no action) back to the step it leaves (2026-12-01): nobody would ever act, so it would only go
        /// round. A path an action takes may lead back to its own step - that step opens again for its next round.
        /// </summary>
        public bool LoopsForEver() => Templateworkflowstepactionid is null && Fromstepid == Tostepid;
    }
}
