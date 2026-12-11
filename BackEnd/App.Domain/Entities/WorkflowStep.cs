using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace App.Domain.Entities
{

    public class WorkflowStep
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Workflowinstanceid { get; set; }
        public Guid Templateworkflowstepid { get; set; }
        /// <summary>The path that opened this row; null for the process start.</summary>
        public Guid? Templateworkflowtransitionid { get; set; }
        /// <summary>The step's timer tried its action and could not (why); it does not try again, the step waits for a person.</summary>
        public string? Timerproblem { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public Guid? Workflowstepactionid { get; set; }
        /// <summary>The values of the fields the step showed, after the handlers ran (field GUID -> value, JSON).</summary>
        public string? Fieldvalues { get; set; }
        /// <summary>The searchable text of those values (SearchText.Of); comments are not in it.</summary>
        public string? Searchtext { get; set; }
        /// <summary>Who the running step was delegated to at the moment (an assignment; null: nobody), besides the design's targets.</summary>
        public Guid? Delegationassignmentid { get; set; }
        public virtual WorkflowStepAction? WorkflowStepAction { get; set; }
        public virtual WorkflowInstance? WorkflowInstance { get; set; }
        public virtual TemplateWorkflowStep? TemplateWorkflowStep { get; set; }
        public virtual TemplateWorkflowTransition? TemplateWorkflowTransition { get; set; }
        public virtual Assignment? DelegationAssignment { get; set; }

        /// <summary>Its delegates' rows; load with DelegationAssignment.Assignees.</summary>
        [NotMapped] public IReadOnlyList<Assignee> Delegates => DelegationAssignment?.Assignees.ToList() ?? [];
    }
}
