using App.Domain.Entities;
using App.Sdk;

namespace App.Application.Features.Engine
{
    /// <summary>
    /// The action that brought a request to one of its rows (IFlowContext.ArrivedBy, SDK 1.10) - the one
    /// place that works it out, from what is already stored (no column of its own): the path that opened
    /// the row leads back to the row it left and to that row's action; an automatic path (from a Start without
    /// actions) goes on back. A path back to the step it leaves comes from that step's earlier row. Null for the
    /// first row, and for a row whose path is gone (a Condition step's, removed 2026-12-01). The rows must carry
    /// their WorkflowStepAction.
    /// </summary>
    public sealed record Arrival(Guid StepId, string StepName, Guid ActionId, string ActionName, Guid? UserId, DateTime At)
    {
        private const int MaxSteps = 200; // a design that loops without waiting is refused long before

        public static Arrival? Of(WorkflowStep row, IEnumerable<WorkflowStep> rows, TemplateWorkflow design)
        {
            var steps = design.TemplateWorkflowSteps.ToDictionary(s => s.Id);
            var paths = steps.Values.SelectMany(s => s.TemplateWorkflowTransitionFromSteps).ToDictionary(t => t.Id);
            var all = rows.ToList();
            var current = row;
            for (var i = 0; i < MaxSteps && current.Templateworkflowtransitionid is Guid pathId && paths.TryGetValue(pathId, out var path); i++)
            {
                var source = all
                    .Where(r => r.Id != current.Id && r.Templateworkflowstepid == path.Fromstepid && r.Createdat <= current.Createdat)
                    .Where(r => path.Templateworkflowstepactionid is not Guid actionId || r.WorkflowStepAction?.Templateworkflowstepactionid == actionId)
                    .OrderByDescending(r => r.Createdat)
                    .FirstOrDefault();
                if (source is null)
                    return null;
                if (source.WorkflowStepAction is { } taken)
                {
                    var step = steps.GetValueOrDefault(source.Templateworkflowstepid);
                    var action = step?.TemplateWorkflowStepActions.FirstOrDefault(a => a.Id == taken.Templateworkflowstepactionid);
                    return new Arrival(source.Templateworkflowstepid, step?.Name ?? string.Empty, taken.Templateworkflowstepactionid,
                        action?.Actionname ?? string.Empty, taken.Actorid, DateTime.SpecifyKind(taken.Createdat, DateTimeKind.Utc));
                }
                current = source; // an automatic path: the action that led there brought it here too
            }
            return null;
        }

        /// <summary>As process code sees it: the person as the organization knows them today; none when the step's timer took it.</summary>
        public ArrivedBy ToSdk(IOrganizationView organization) =>
            new(StepId, StepName, ActionId, ActionName, UserId is Guid id ? organization.FindPerson(id) : null, At);
    }
}
