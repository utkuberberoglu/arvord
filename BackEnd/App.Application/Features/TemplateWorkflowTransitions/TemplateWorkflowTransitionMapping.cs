using App.Application.Features.TemplateWorkflowStepActions;
using App.Application.Features.TemplateWorkflowStepActions.Dto;
using App.Application.Features.TemplateWorkflowSteps;
using App.Application.Features.TemplateWorkflowSteps.Dto;
using App.Application.Features.TemplateWorkflowTransitions.Create;
using App.Application.Features.TemplateWorkflowTransitions.Dto;
using App.Application.Features.TemplateWorkflowTransitions.Update;
using App.Domain.Entities;

namespace App.Application.Features.TemplateWorkflowTransitions
{
    /// <summary>
    /// The TemplateWorkflowTransition endpoints' mapping, written by hand (AutoMapper was removed, 2026-10-30): a row to its DTOs, a create
    /// request to a new row, an update request onto a row. It copies what AutoMapper copied: every field of the same name,
    /// an empty value as its type's default, a navigation that was not loaded as null.
    /// </summary>
    public static class TemplateWorkflowTransitionMapping
    {
        public static TemplateWorkflowTransitionDto ToTemplateWorkflowTransitionDto(this TemplateWorkflowTransition x) => new()
        {
            Id = x.Id,
            FromStepId = x.Fromstepid,
            ToStepId = x.Tostepid,
            CreatedAt = x.Createdat,
            TemplateWorkflowStepActionId = x.Templateworkflowstepactionid ?? Guid.Empty
        };

        public static TemplateWorkflowTransitionWithFromStepDto ToTemplateWorkflowTransitionWithFromStepDto(this TemplateWorkflowTransition x) => new()
        {
            Id = x.Id,
            FromStepId = x.Fromstepid,
            ToStepId = x.Tostepid,
            CreatedAt = x.Createdat,
            TemplateWorkflowStepActionId = x.Templateworkflowstepactionid ?? Guid.Empty,
            FromStep = x.FromStep?.ToTemplateWorkflowStepDto()!
        };

        public static TemplateWorkflowTransitionWithTemplateWorkflowStepActionDto ToTemplateWorkflowTransitionWithTemplateWorkflowStepActionDto(this TemplateWorkflowTransition x) => new()
        {
            Id = x.Id,
            FromStepId = x.Fromstepid,
            ToStepId = x.Tostepid,
            CreatedAt = x.Createdat,
            TemplateWorkflowStepActionId = x.Templateworkflowstepactionid ?? Guid.Empty,
            TemplateWorkflowStepAction = x.TemplateWorkflowStepAction?.ToTemplateWorkflowStepActionDto()!
        };

        public static TemplateWorkflowTransitionWithToStepDto ToTemplateWorkflowTransitionWithToStepDto(this TemplateWorkflowTransition x) => new()
        {
            Id = x.Id,
            FromStepId = x.Fromstepid,
            ToStepId = x.Tostepid,
            CreatedAt = x.Createdat,
            TemplateWorkflowStepActionId = x.Templateworkflowstepactionid ?? Guid.Empty,
            ToStep = x.ToStep?.ToTemplateWorkflowStepDto()!
        };

        public static TemplateWorkflowTransition ToTemplateWorkflowTransition(this CreateTemplateWorkflowTransitionRequest r) => new()
        {
            Id = r.Id,
            Fromstepid = r.FromStepId,
            Tostepid = r.ToStepId,
            Createdat = r.CreatedAt,
            Templateworkflowstepactionid = r.TemplateWorkflowStepActionId
        };

        public static void ApplyTo(this UpdateTemplateWorkflowTransitionRequest r, TemplateWorkflowTransition x)
        {
            x.Fromstepid = r.FromStepId;
            x.Tostepid = r.ToStepId;
            x.Createdat = r.CreatedAt;
            x.Templateworkflowstepactionid = r.TemplateWorkflowStepActionId;
        }
    }
}
