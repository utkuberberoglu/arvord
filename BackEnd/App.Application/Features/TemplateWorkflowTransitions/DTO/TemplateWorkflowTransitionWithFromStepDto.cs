using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using App.Application.Features.TemplateWorkflowSteps.Dto;
using System.Threading.Tasks;

namespace App.Application.Features.TemplateWorkflowTransitions.Dto
{
    public record TemplateWorkflowTransitionWithFromStepDto{

        public Guid Id { get; set; }
        public Guid FromStepId { get; set; }
        public Guid ToStepId { get; set; }
        public DateTime CreatedAt { get; set; }
        public Guid TemplateWorkflowStepActionId { get; set; }
        public TemplateWorkflowStepDto FromStep { get; set; }
 }
}
