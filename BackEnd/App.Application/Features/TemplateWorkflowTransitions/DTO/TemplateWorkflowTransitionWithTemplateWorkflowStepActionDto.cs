using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using App.Application.Features.TemplateWorkflowStepActions.Dto;
using System.Threading.Tasks;

namespace App.Application.Features.TemplateWorkflowTransitions.Dto
{
    public record TemplateWorkflowTransitionWithTemplateWorkflowStepActionDto{

        public Guid Id { get; set; }
        public Guid FromStepId { get; set; }
        public Guid ToStepId { get; set; }
        public DateTime CreatedAt { get; set; }
        public Guid TemplateWorkflowStepActionId { get; set; }
        public TemplateWorkflowStepActionDto TemplateWorkflowStepAction { get; set; }
 }
}
