namespace App.Application.Features.TemplateWorkflows.Create
{
    public record CreateTemplateWorkflowRequest( Guid Id,string Name,bool IsDeleted,DateTime CreatedAt,DateTime? UpdatedAt);
}