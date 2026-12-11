using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Application.Features.TemplateWorkflows.Update
{
    public record UpdateTemplateWorkflowRequestValidator( string Name,bool IsDeleted,DateTime CreatedAt,DateTime UpdatedAt);
}