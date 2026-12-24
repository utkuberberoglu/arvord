namespace App.Application.Features.TemplateWorkflowTransitions.Create
{
    public record CreateTemplateWorkflowTransitionRequest( Guid Id,Guid FromStepId,Guid ToStepId,DateTime CreatedAt,Guid? TemplateWorkflowStepActionId);
}