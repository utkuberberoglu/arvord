using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Application.Features.TemplateWorkflowTransitions.Update
{
    public record UpdateTemplateWorkflowTransitionRequest( Guid FromStepId,Guid ToStepId,DateTime CreatedAt,Guid TemplateWorkflowStepActionId);
}