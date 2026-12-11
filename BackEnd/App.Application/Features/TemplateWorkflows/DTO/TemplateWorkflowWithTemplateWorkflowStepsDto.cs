using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using App.Application.Features.TemplateWorkflowSteps.Dto;
using System.Threading.Tasks;

namespace App.Application.Features.TemplateWorkflows.Dto
{
    public record TemplateWorkflowWithTemplateWorkflowStepsDto{

        public Guid Id { get; set; }
        public string Name { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<TemplateWorkflowStepDto> TemplateWorkflowSteps { get; set; }
 }
}
