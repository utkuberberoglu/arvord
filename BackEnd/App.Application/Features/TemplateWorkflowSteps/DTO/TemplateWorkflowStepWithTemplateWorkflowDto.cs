using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using App.Application.Features.TemplateWorkflows.Dto;
using System.Threading.Tasks;

namespace App.Application.Features.TemplateWorkflowSteps.Dto
{
    public record TemplateWorkflowStepWithTemplateWorkflowDto{

        public Guid Id { get; set; }
        public Guid TemplateWorkflowId { get; set; }
        public string Name { get; set; }
        public string StepType { get; set; }
        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
        public TemplateWorkflowDto TemplateWorkflow { get; set; }
 }
}
