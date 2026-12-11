using App.Application.Features.TemplateWorkflowSteps;
using App.Application.Features.TemplateWorkflowSteps.Dto;
using App.Application.Features.TemplateWorkflows.Create;
using App.Application.Features.TemplateWorkflows.Dto;
using App.Application.Features.TemplateWorkflows.Update;
using App.Domain.Entities;

namespace App.Application.Features.TemplateWorkflows
{
    /// <summary>
    /// The TemplateWorkflow endpoints' mapping, written by hand (AutoMapper was removed, 2026-10-30): a row to its DTOs, a create
    /// request to a new row, an update request onto a row. It copies what AutoMapper copied: every field of the same name,
    /// an empty value as its type's default, a navigation that was not loaded as null.
    /// </summary>
    public static class TemplateWorkflowMapping
    {
        public static TemplateWorkflowDto ToTemplateWorkflowDto(this TemplateWorkflow x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default
        };

        public static TemplateWorkflowWithTemplateWorkflowStepsDto ToTemplateWorkflowWithTemplateWorkflowStepsDto(this TemplateWorkflow x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default,
            TemplateWorkflowSteps = x.TemplateWorkflowSteps.Select(s => s.ToTemplateWorkflowStepDto()).ToList()
        };

        public static TemplateWorkflow ToTemplateWorkflow(this CreateTemplateWorkflowRequest r) => new()
        {
            Id = r.Id,
            Name = r.Name,
            Isdeleted = r.IsDeleted,
            Createdat = r.CreatedAt,
            Updatedat = r.UpdatedAt
        };

        public static void ApplyTo(this UpdateTemplateWorkflowRequest r, TemplateWorkflow x)
        {
            x.Name = r.Name;
            x.Isdeleted = r.IsDeleted;
            x.Createdat = r.CreatedAt;
            x.Updatedat = r.UpdatedAt;
        }
    }
}
