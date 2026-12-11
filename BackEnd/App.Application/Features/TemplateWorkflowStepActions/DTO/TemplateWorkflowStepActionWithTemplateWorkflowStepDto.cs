using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using App.Application.Features.TemplateWorkflowSteps.Dto;
using System.Threading.Tasks;

namespace App.Application.Features.TemplateWorkflowStepActions.Dto
{
    public record TemplateWorkflowStepActionWithTemplateWorkflowStepDto{

        public Guid Id { get; set; }
        public Guid TemplateWorkflowStepId { get; set; }
        public string ActionName { get; set; }
        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
        public TemplateWorkflowStepDto TemplateWorkflowStep { get; set; }
 }
}
