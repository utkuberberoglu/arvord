using App.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{

    public class WorkflowInstance
    {
        [Key]
        public Guid Id { get; set; }
        /// <summary>The request's number people see and type (digits only, unique); the database gives it.</summary>
        public long Requestnumber { get; set; }
        public Guid Templateworkflowid { get; set; }
        public Guid Initiatoruserid { get; set; }
        public InstanceStatus Status { get; set; }
        public string? Formdata { get; set; }
        public DateTime Startedat { get; set; }
        public DateTime? Completedat { get; set; }
        /// <summary>The version the request started on and finishes on (null: started before versions).</summary>
        public Guid? Templateworkflowversionid { get; set; }
        /// <summary>A sub-process: the step row (of its parent process) that started it; null for a process started on its own.</summary>
        public Guid? Parentworkflowstepid { get; set; }
        /// <summary>The ticket it was started from (work tracking; null: not from a ticket).</summary>
        public Guid? Projectticketid { get; set; }
        /// <summary>When the row was last changed (null: never): its status, its form values, its end. Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual User? User { get; set; }
        public virtual TemplateWorkflow? TemplateWorkflow { get; set; }
        public virtual ICollection<WorkflowStep> WorkflowSteps { get; set; } = new List<WorkflowStep>();
    }
}
