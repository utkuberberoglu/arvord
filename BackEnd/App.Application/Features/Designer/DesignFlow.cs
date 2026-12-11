using App.Application.Features.Assignments;
using App.Application.Features.InstanceFlow.Dto;
using App.Domain.Entities;

namespace App.Application.Features.Designer
{
    /// <summary>
    /// A process design as &lt;bpm-flow&gt; draws it in design mode: one card per step (its actions as
    /// ports) and one edge per path. The one place both designers take it from - the flow designer
    /// (with assignees and condition files) and the page designer's step picker.
    /// </summary>
    public static class DesignFlow
    {
        /// <summary>
        /// The steps in order; assignees null: the cards carry none (the step picker). hasStepCode / stepCodeFile:
        /// the step's enter (false) or exit (true) code - running, and its file (the flow designer). hasActionCode /
        /// actionCodeFile: an action's own [Action] code - running, and its file (the flow designer's action panel).
        /// </summary>
        public static List<FlowNodeDto> Nodes(TemplateWorkflow design, Assignees? assignees,
            Func<Guid, bool, bool>? hasStepCode = null, Func<Guid, bool, string?>? stepCodeFile = null,
            Func<Guid, bool>? hasActionCode = null, Func<Guid, string?>? actionCodeFile = null) =>
            design.TemplateWorkflowSteps.OrderBy(s => s.Sortorder).Select(s => new FlowNodeDto
            {
                HasEnterCode = hasStepCode?.Invoke(s.Id, false) ?? false,
                HasExitCode = hasStepCode?.Invoke(s.Id, true) ?? false,
                EnterCodeFile = stepCodeFile?.Invoke(s.Id, false),
                ExitCodeFile = stepCodeFile?.Invoke(s.Id, true),
                TemplateStepId = s.Id,
                Name = s.Name,
                StepType = s.Steptype,
                SortOrder = s.Sortorder,
                Assignees = assignees is null ? [] : s.Assignees.OrderBy(t => t.Createdat).Select(t => assignees.Target(t)).ToList(),
                Watchers = assignees is null ? [] : s.Watchers.OrderBy(t => t.Createdat).Select(t => assignees.Target(t)).ToList(),
                State = "Design",
                Actions = ActionsOf(s, hasActionCode, actionCodeFile),
                TimerMinutes = s.Timerminutes,
                TimerActionId = s.Timeractionid,
                TimerCounts = s.Timerminutes is null ? null : s.Timercounts.ToString(),
                SubProcessesDoneActionId = s.Subprocessesdoneactionid
            }).ToList();

        /// <summary>
        /// A step's actions in their order - the designer's ports, and the flow view's (the taken one apart). hasCode /
        /// codeFile: the action's own [Action] code (the flow designer only; elsewhere none).
        /// </summary>
        public static List<FlowActionDto> ActionsOf(TemplateWorkflowStep step, Func<Guid, bool>? hasCode = null, Func<Guid, string?>? codeFile = null) =>
            step.TemplateWorkflowStepActions.OrderBy(a => a.Sortorder)
                .Select(a => new FlowActionDto
                {
                    ActionId = a.Id, Name = a.Actionname, HideOnFirstVisit = a.Hideonfirstvisit, HideOnRevisit = a.Hideonrevisit,
                    HasCode = hasCode?.Invoke(a.Id) ?? false,
                    CodeFile = codeFile?.Invoke(a.Id)
                })
                .ToList();

        /// <summary>
        /// The paths, in their actions' order; hasCondition / conditionFile: the path's C# condition; untouched (the flow designer):
        /// whether that file is still the designer's skeleton and nothing else ("Remove condition").
        /// </summary>
        public static List<FlowEdgeDto> Edges(TemplateWorkflow design, Func<Guid, bool> hasCondition, Func<Guid, string?> conditionFile,
            Func<string, Guid, bool>? untouched = null)
        {
            var steps = design.TemplateWorkflowSteps.OrderBy(s => s.Sortorder).ToList();
            var actions = steps.SelectMany(s => s.TemplateWorkflowStepActions).ToDictionary(a => a.Id);
            TemplateWorkflowStepAction? ActionOf(TemplateWorkflowTransition path) =>
                path.Templateworkflowstepactionid is Guid id ? actions.GetValueOrDefault(id) : null;
            return steps.SelectMany(s => s.TemplateWorkflowTransitionFromSteps)
                .OrderBy(p => ActionOf(p)?.Sortorder ?? 0)
                .Select(p => (Path: p, File: conditionFile(p.Id)))
                .Select(x => new FlowEdgeDto
                {
                    TransitionId = x.Path.Id,
                    FromStepId = x.Path.Fromstepid,
                    ToStepId = x.Path.Tostepid,
                    ActionId = x.Path.Templateworkflowstepactionid,
                    ActionName = ActionOf(x.Path)?.Actionname,
                    HasCondition = hasCondition(x.Path.Id),
                    ConditionFile = x.File,
                    CanRemoveCondition = x.File is string file && (untouched?.Invoke(file, x.Path.Id) ?? false)
                }).ToList();
        }
    }
}
