using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using App.Application.Features.TemplateWorkflowTransitions.Dto;
using System.Threading.Tasks;

namespace App.Application.Features.TemplateWorkflowSteps.Dto
{
    public record TemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto{

        public Guid Id { get; set; }
        public Guid TemplateWorkflowId { get; set; }
        public string Name { get; set; }
        public string StepType { get; set; }
        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<TemplateWorkflowTransitionDto> TemplateWorkflowTransitionFromSteps { get; set; }
 }
}
