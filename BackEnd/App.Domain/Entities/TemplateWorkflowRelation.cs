using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{

    /// <summary>
    /// "This step starts that process" (user decision 2026-10-12): a step and the processes it starts as sub-processes,
    /// many to many - a step may start several different processes, a process may be started by many steps, itself
    /// included. Process code is tied to the row's Id ([SubProcess]). A running sub-process points to the step row that
    /// started it (WorkflowInstance.Parentworkflowstepid).
    /// </summary>
    public class TemplateWorkflowRelation
    {
        [Key]
        public Guid Id { get; set; }
        /// <summary>The step that starts the sub-process.</summary>
        public Guid Parenttemplateworkflowstepid { get; set; }
        /// <summary>The process it starts.</summary>
        public Guid Childtemplateworkflowid { get; set; }
        /// <summary>
        /// The started process's start action it takes (2026-11-15: a start with several actions; null: its start's one
        /// action, as before).
        /// </summary>
        public Guid? Startactionid { get; set; }
        /// <summary>When the row was added. Kept when it is saved (TimestampInterceptor) unless the code gave it.</summary>
        public DateTime Createdat { get; set; }
        public virtual TemplateWorkflowStep? ParentStep { get; set; }
        public virtual TemplateWorkflow? ChildWorkflow { get; set; }
    }
}
