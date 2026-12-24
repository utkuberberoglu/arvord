using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Application.Features.TemplateWorkflowSteps.Update
{
    public record UpdateTemplateWorkflowStepRequestValidator( Guid TemplateWorkflowId,string Name,string StepType,int SortOrder,DateTime CreatedAt);
}