using App.Application.Texts;
using App.Application.Features.Engine;
using App.Domain.Entities;

namespace App.Application.Features.Reports
{
    /// <summary>
    /// What a report is (user decision 2026-10-09): a process with one step - its start step, whose page, fields
    /// (the report's parameters) and code are written as any process's - that is opened, never started: it keeps no
    /// record, takes no action and goes nowhere. Who may open it is its start step's list. The one place for these rules;
    /// the designer, the engine and the schedules ask here. Null: allowed; otherwise why not (for the person).
    /// </summary>
    public static class ReportRules
    {
        /// <summary>Adding an action, a path or a step to the process.</summary>
        public static string? Shaping(TemplateWorkflow process) =>
            process.Isreport ? Text.Of("reports.noActionsOrPaths") : null;

        /// <summary>Starting it (a person, a schedule): a report is opened instead.</summary>
        public static string? Starting(TemplateWorkflow process) =>
            process.Isreport ? Text.Of("reports.openedNotStarted") : null;

        /// <summary>The design's problems as a report (anything a report cannot have).</summary>
        public static IEnumerable<string> ProblemsOf(TemplateWorkflow design)
        {
            if (!design.Isreport)
                yield break;
            if (design.TemplateWorkflowSteps.Any(s => s.Steptype != WorkflowStepTypes.Start))
                yield return Text.Of("reports.onlyStartStep");
            if (design.TemplateWorkflowSteps.Any(s => s.TemplateWorkflowStepActions.Count > 0))
                yield return Text.Of("reports.startHasNoActions");
        }
    }
}
