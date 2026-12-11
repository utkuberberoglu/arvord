using App.Application.Features.TemplateWorkflowStepActions.Create;
using App.Application.Features.TemplateWorkflowStepActions.Dto;
using App.Application.Features.TemplateWorkflowStepActions.Update;
using App.Application.Features.TemplateWorkflowSteps;
using App.Application.Features.TemplateWorkflowSteps.Dto;
using App.Application.Features.TemplateWorkflowTransitions;
using App.Application.Features.TemplateWorkflowTransitions.Dto;
using App.Domain.Entities;

namespace App.Application.Features.TemplateWorkflowStepActions
{
    /// <summary>
    /// The TemplateWorkflowStepAction endpoints' mapping, written by hand (AutoMapper was removed, 2026-10-30): a row to its DTOs, a create
    /// request to a new row, an update request onto a row. It copies what AutoMapper copied: every field of the same name,
    /// an empty value as its type's default, a navigation that was not loaded as null.
    /// </summary>
    public static class TemplateWorkflowStepActionMapping
    {
        public static TemplateWorkflowStepActionDto ToTemplateWorkflowStepActionDto(this TemplateWorkflowStepAction x) => new()
        {
            Id = x.Id,
            TemplateWorkflowStepId = x.Templateworkflowstepid,
            ActionName = x.Actionname,
            SortOrder = x.Sortorder,
            CreatedAt = x.Createdat
        };

        public static TemplateWorkflowStepActionWithTemplateWorkflowStepDto ToTemplateWorkflowStepActionWithTemplateWorkflowStepDto(this TemplateWorkflowStepAction x) => new()
        {
            Id = x.Id,
            TemplateWorkflowStepId = x.Templateworkflowstepid,
            ActionName = x.Actionname,
            SortOrder = x.Sortorder,
            CreatedAt = x.Createdat,
            TemplateWorkflowStep = x.TemplateWorkflowStep?.ToTemplateWorkflowStepDto()!
        };

        public static TemplateWorkflowStepActionWithTemplateWorkflowTransitionsDto ToTemplateWorkflowStepActionWithTemplateWorkflowTransitionsDto(this TemplateWorkflowStepAction x) => new()
        {
            Id = x.Id,
            TemplateWorkflowStepId = x.Templateworkflowstepid,
            ActionName = x.Actionname,
            SortOrder = x.Sortorder,
            CreatedAt = x.Createdat,
            TemplateWorkflowTransitions = x.TemplateWorkflowTransitions.Select(t => t.ToTemplateWorkflowTransitionDto()).ToList()
        };

        public static TemplateWorkflowStepAction ToTemplateWorkflowStepAction(this CreateTemplateWorkflowStepActionRequest r) => new()
        {
            Id = r.Id,
            Templateworkflowstepid = r.TemplateWorkflowStepId,
            Actionname = r.ActionName,
            Sortorder = r.SortOrder,
            Createdat = r.CreatedAt
        };

        public static void ApplyTo(this UpdateTemplateWorkflowStepActionRequest r, TemplateWorkflowStepAction x)
        {
            x.Templateworkflowstepid = r.TemplateWorkflowStepId;
            x.Actionname = r.ActionName;
            x.Sortorder = r.SortOrder;
            x.Createdat = r.CreatedAt;
        }
    }
}
