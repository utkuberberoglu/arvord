using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Application.Features.TemplateWorkflowStepActions.Update
{
    public record UpdateTemplateWorkflowStepActionRequestValidator( Guid TemplateWorkflowStepId,string ActionName,int SortOrder,DateTime CreatedAt);
}