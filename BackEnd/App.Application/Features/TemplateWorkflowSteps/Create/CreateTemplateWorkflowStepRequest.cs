namespace App.Application.Features.TemplateWorkflowSteps.Create
{
    public record CreateTemplateWorkflowStepRequest( Guid Id,Guid TemplateWorkflowId,string Name,string StepType,int SortOrder,DateTime CreatedAt);
}