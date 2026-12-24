using App.Application.Features.TemplateWorkflowStepActions;
using App.Application.Features.TemplateWorkflowStepActions.Dto;
using App.Application.Features.TemplateWorkflowSteps.Create;
using App.Application.Features.TemplateWorkflowSteps.Dto;
using App.Application.Features.TemplateWorkflowSteps.Update;
using App.Application.Features.TemplateWorkflowTransitions;
using App.Application.Features.TemplateWorkflowTransitions.Dto;
using App.Application.Features.TemplateWorkflows;
using App.Application.Features.TemplateWorkflows.Dto;
using App.Domain.Entities;

namespace App.Application.Features.TemplateWorkflowSteps
{
    /// <summary>
    /// The TemplateWorkflowStep endpoints' mapping, written by hand (AutoMapper was removed, 2026-10-30): a row to its DTOs, a create
    /// request to a new row, an update request onto a row. It copies what AutoMapper copied: every field of the same name,
    /// an empty value as its type's default, a navigation that was not loaded as null.
    /// </summary>
    public static class TemplateWorkflowStepMapping
    {
        public static TemplateWorkflowStepDto ToTemplateWorkflowStepDto(this TemplateWorkflowStep x) => new()
        {
            Id = x.Id,
            TemplateWorkflowId = x.Templateworkflowid,
            Name = x.Name,
            StepType = x.Steptype,
            SortOrder = x.Sortorder,
            CreatedAt = x.Createdat
        };

        public static TemplateWorkflowStepWithTemplateWorkflowDto ToTemplateWorkflowStepWithTemplateWorkflowDto(this TemplateWorkflowStep x) => new()
        {
            Id = x.Id,
            TemplateWorkflowId = x.Templateworkflowid,
            Name = x.Name,
            StepType = x.Steptype,
            SortOrder = x.Sortorder,
            CreatedAt = x.Createdat,
            TemplateWorkflow = x.TemplateWorkflow?.ToTemplateWorkflowDto()!
        };

        public static TemplateWorkflowStepWithTemplateWorkflowStepActionsDto ToTemplateWorkflowStepWithTemplateWorkflowStepActionsDto(this TemplateWorkflowStep x) => new()
        {
            Id = x.Id,
            TemplateWorkflowId = x.Templateworkflowid,
            Name = x.Name,
            StepType = x.Steptype,
            SortOrder = x.Sortorder,
            CreatedAt = x.Createdat,
            TemplateWorkflowStepActions = x.TemplateWorkflowStepActions.Select(a => a.ToTemplateWorkflowStepActionDto()).ToList()
        };

        public static TemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto ToTemplateWorkflowStepWithTemplateWorkflowTransitionFromStepsDto(this TemplateWorkflowStep x) => new()
        {
            Id = x.Id,
            TemplateWorkflowId = x.Templateworkflowid,
            Name = x.Name,
            StepType = x.Steptype,
            SortOrder = x.Sortorder,
            CreatedAt = x.Createdat,
            TemplateWorkflowTransitionFromSteps = x.TemplateWorkflowTransitionFromSteps.Select(t => t.ToTemplateWorkflowTransitionDto()).ToList()
        };

        public static TemplateWorkflowStepWithTemplateWorkflowTransitionToStepsDto ToTemplateWorkflowStepWithTemplateWorkflowTransitionToStepsDto(this TemplateWorkflowStep x) => new()
        {
            Id = x.Id,
            TemplateWorkflowId = x.Templateworkflowid,
            Name = x.Name,
            StepType = x.Steptype,
            SortOrder = x.Sortorder,
            CreatedAt = x.Createdat,
            TemplateWorkflowTransitionToSteps = x.TemplateWorkflowTransitionToSteps.Select(t => t.ToTemplateWorkflowTransitionDto()).ToList()
        };

        public static TemplateWorkflowStep ToTemplateWorkflowStep(this CreateTemplateWorkflowStepRequest r) => new()
        {
            Id = r.Id,
            Templateworkflowid = r.TemplateWorkflowId,
            Name = r.Name,
            Steptype = r.StepType,
            Sortorder = r.SortOrder,
            Createdat = r.CreatedAt
        };

        public static void ApplyTo(this UpdateTemplateWorkflowStepRequest r, TemplateWorkflowStep x)
        {
            x.Templateworkflowid = r.TemplateWorkflowId;
            x.Name = r.Name;
            x.Steptype = r.StepType;
            x.Sortorder = r.SortOrder;
            x.Createdat = r.CreatedAt;
        }
    }
}
