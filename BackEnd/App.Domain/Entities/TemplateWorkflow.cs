using App.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{

    public class TemplateWorkflow
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; }
        /// <summary>OnDesign, Active (takes new requests) or Passive. Whether the process is there at all is IsDeleted.</summary>
        public TemplateStatus Status { get; set; }
        /// <summary>Soft delete (as on every table that has it): the row stays for what points to it.</summary>
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        public DateTime? Updatedat { get; set; }
        /// <summary>Its group in the menu (TemplateWorkflowGroups); null: directly under Processes.</summary>
        public Guid? Groupid { get; set; }
        public virtual TemplateWorkflowGroup? Group { get; set; }
        /// <summary>A report: one step, opened (never started), no record (chosen when it is made; ReportRules).</summary>
        public bool Isreport { get; set; }
        /// <summary>
        /// A background process: started from the background (schedules, the API), so it is not in the menu nor in "Start new
        /// process" (chosen when it is made). A report that is one too is opened only from a row button.
        /// </summary>
        public bool Isbackground { get; set; }
        public virtual ICollection<TemplateWorkflowStep> TemplateWorkflowSteps { get; set; } = new List<TemplateWorkflowStep>();
        public virtual ICollection<TemplateWorkflowField> TemplateWorkflowFields { get; set; } = new List<TemplateWorkflowField>();
        public virtual ICollection<WorkflowInstance> WorkflowInstances { get; set; } = new List<WorkflowInstance>();
    }
}
