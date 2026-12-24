namespace App.Application.Features.TemplateWorkflowStepActions.Create
{
    public record CreateTemplateWorkflowStepActionRequest( Guid Id,Guid TemplateWorkflowStepId,string ActionName,int SortOrder,DateTime CreatedAt);
}