using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace App.Domain.Entities
{

    public class WorkflowStepAction
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Templateworkflowstepactionid { get; set; }
        /// <summary>Who took it (Actors): a person - the same GUID as their Users.Id - or the step timer. Always set.</summary>
        public Guid Actorid { get; set; }
        public DateTime Createdat { get; set; }
        public virtual TemplateWorkflowStepAction? TemplateWorkflowStepAction { get; set; }
        public virtual Actor? Actor { get; set; }

        /// <summary>The person who took it; null when it was not a person (load with Actor.User).</summary>
        [NotMapped] public User? User => Actor?.User;
        public virtual ICollection<WorkflowStep> WorkflowSteps { get; set; } = new List<WorkflowStep>();
    }
}
