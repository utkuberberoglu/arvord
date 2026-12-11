using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{

    public class TemplateWorkflowStep
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Templateworkflowid { get; set; }
        public string Name { get; set; }
        public string Steptype { get; set; }
        public int Sortorder { get; set; }
        /// <summary>Timer (user decision 2026-10-07): when the step has waited this long, TimerActionId is taken by itself. Both or neither.</summary>
        public int? Timerminutes { get; set; }
        public Guid? Timeractionid { get; set; }
        /// <summary>What the timer counts (2026-11-15): the clock (default) or the company's working time (the business calendar).</summary>
        public App.Domain.Enums.TimerCounts Timercounts { get; set; } = App.Domain.Enums.TimerCounts.Clock;
        /// <summary>
        /// The action the step takes by itself once the sub-processes it started have all finished (2026-11-15; one of its own
        /// actions; null: a person acts, as before). Only on a step that starts sub-processes.
        /// </summary>
        public Guid? Subprocessesdoneactionid { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual ICollection<TemplateWorkflowStepField> TemplateWorkflowStepFields { get; set; } = new List<TemplateWorkflowStepField>();
        public virtual ICollection<TemplateWorkflowStepAction> TemplateWorkflowStepActions { get; set; } = new List<TemplateWorkflowStepAction>();
        /// <summary>Who does the step (Task; on the start: who may start the process): its assignment. Null: nobody.</summary>
        public Guid? Assignmentid { get; set; }
        public virtual Assignment? Assignment { get; set; }
        /// <summary>Who watches the step (Task): they cannot act on it, they follow it. Null: nobody.</summary>
        public Guid? Watchassignmentid { get; set; }
        public virtual Assignment? WatchAssignment { get; set; }

        /// <summary>Who does it, as members (empty without an assignment).</summary>
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public IReadOnlyList<Assignee> Assignees => Assignment?.Assignees.ToList() ?? [];

        /// <summary>Who watches it, as members (empty without an assignment).</summary>
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public IReadOnlyList<Assignee> Watchers => WatchAssignment?.Assignees.ToList() ?? [];
        public virtual TemplateWorkflow? TemplateWorkflow { get; set; }
        public virtual ICollection<TemplateWorkflowTransition> TemplateWorkflowTransitionFromSteps { get; set; } = new List<TemplateWorkflowTransition>();
        public virtual ICollection<TemplateWorkflowTransition> TemplateWorkflowTransitionToSteps { get; set; } = new List<TemplateWorkflowTransition>();
        public virtual ICollection<WorkflowStep> WorkflowSteps { get; set; } = new List<WorkflowStep>();
        /// <summary>The processes the step starts as sub-processes when a request arrives at it (a Task step); it waits until they have all finished.</summary>
        public virtual ICollection<TemplateWorkflowRelation> TemplateWorkflowRelations { get; set; } = new List<TemplateWorkflowRelation>();
    }
}
