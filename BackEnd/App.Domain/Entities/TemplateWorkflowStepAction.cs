using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{

    public class TemplateWorkflowStepAction
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Templateworkflowstepid { get; set; }
        public string Actionname { get; set; }
        public int Sortorder { get; set; }
        /// <summary>Not offered the first time a process reaches the step (e.g. "Resubmit" on the first request).</summary>
        public bool Hideonfirstvisit { get; set; }
        /// <summary>Not offered when a process reaches the step again (e.g. "Submit" after being sent back).</summary>
        public bool Hideonrevisit { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        /// <summary>Is the action offered on this visit of its step? Neither flag set: always.</summary>
        public bool ShownOn(bool revisit) => revisit ? !Hideonrevisit : !Hideonfirstvisit;

        public virtual TemplateWorkflowStep? TemplateWorkflowStep { get; set; }
        public virtual ICollection<TemplateWorkflowTransition> TemplateWorkflowTransitions { get; set; } = new List<TemplateWorkflowTransition>();
        public virtual ICollection<WorkflowStepAction> WorkflowStepActions { get; set; } = new List<WorkflowStepAction>();
    }
}
