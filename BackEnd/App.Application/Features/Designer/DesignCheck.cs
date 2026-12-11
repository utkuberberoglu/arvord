using App.Application.Texts;
using App.Application.Features.Assignments;
using App.Application.Features.Engine;
using App.Application.Features.Processes;
using App.Domain.Entities;

namespace App.Application.Features.Designer
{
    /// <summary>
    /// The one place that says whether a design can run: errors block saving a version, warnings do not.
    /// Messages are for the user (plain English) and point at the step or path to fix.
    /// </summary>
    public static class DesignCheck
    {
        public static List<DesignProblemDto> Run(TemplateWorkflow design, Assignees assignees, IProcessCodeWriter files, IProcessCatalog catalog, IProcessCodeState code)
        {
            var problems = new List<DesignProblemDto>();
            void Error(string message, Guid? step = null, Guid? path = null) =>
                problems.Add(new DesignProblemDto { Message = message, StepId = step, TransitionId = path });
            void Warn(string message, Guid? step = null, Guid? path = null) =>
                problems.Add(new DesignProblemDto { Message = message, IsWarning = true, StepId = step, TransitionId = path });

            var steps = design.TemplateWorkflowSteps.ToList();
            var paths = steps.SelectMany(s => s.TemplateWorkflowTransitionFromSteps).ToList();
            var starts = steps.Where(s => s.Steptype == WorkflowStepTypes.Start).ToList();

            if (starts.Count != 1)
                Error(starts.Count == 0 ? Text.Of("designer.noStartStep") : Text.Of("designer.severalStartSteps"));
            foreach (var report in App.Application.Features.Reports.ReportRules.ProblemsOf(design))
                Error(report);

            foreach (var step in steps)
            {
                if (WorkflowStepTypes.Waits(step.Steptype))
                {
                    if (step.TemplateWorkflowStepActions.Count == 0)
                        Error(Text.Of("designer.stepNoActions", new { step = step.Name }), step.Id);
                    if (!step.Assignees.Any(t => !t.Isexcluded))
                        Error(Text.Of("designer.stepNotAssigned", new { step = step.Name }), step.Id);
                    foreach (var target in step.Assignees)
                        if (assignees.ProblemOf(target) is string nobody)
                            Warn(Text.Of("designer.stepAssigneeProblem", new { step = step.Name, problem = nobody }), step.Id);
                    // A watcher that reaches nobody only makes the step less followed: a warning.
                    foreach (var target in step.Watchers.Where(t => !t.Isexcluded))
                        if (assignees.ProblemOf(target) is string nobody)
                            Warn(Text.Of("designer.stepWatcherProblem", new { step = step.Name, problem = nobody }), step.Id);
                }
                // Sub-processes start on a step that waits (user decision 2026-10-12): it takes no action until they have finished.
                if (step.TemplateWorkflowRelations.Count > 0 && !WorkflowStepTypes.Waits(step.Steptype))
                    Error(Text.Of("designer.subProcessesOnNonTask", new { step = step.Name }), step.Id);
                // An action without a path ends its branch, on the start too: with nothing left open
                // the process is Completed (e.g. "Cancel" on the start). Not a design problem.
                if (step.Steptype == WorkflowStepTypes.Start)
                {
                    // Its list says who may start the process (user decision 2026-10-04).
                    if (assignees.StartersOf(step) == 0)
                        Error(Text.Of("designer.nobodyCanStart"), step.Id);
                    foreach (var target in step.Assignees.Where(t => !t.Isexcluded))
                        if (assignees.ProblemOf(target) is string nobody)
                            Warn(Text.Of("designer.stepAssigneeProblem", new { step = step.Name, problem = nobody }), step.Id);
                    // Actions hidden the first time leave nothing to start with.
                    if (step.TemplateWorkflowStepActions.Count > 0 && !step.TemplateWorkflowStepActions.Any(a => a.ShownOn(revisit: false)))
                        Error(Text.Of("designer.startActionsAllHidden"), step.Id);
                    // A path back to the start gives the requester a task; without actions it could never move on.
                    if (step.TemplateWorkflowStepActions.Count == 0 && paths.Any(p => p.Tostepid == step.Id))
                        Error(Text.Of("designer.startNeedsAction"), step.Id);
                }
            }

            // Code written for a step or a path that does not run. A compile error is an error (the code is
            // skipped until it compiles); a file being compiled right now is not a problem (the banner says
            // so); a compiled file without a matching method is a warning (it may be meant for later).
            var errors = code.ErrorsFor(design.Id);
            var compiling = code.PendingFor(design.Id).Count > 0;
            string NotRunning(string what, string meanwhile) =>
                errors.Count > 1
                    ? Text.Of("designer.codeNotRunningMore", new { what, error = errors[0], more = errors.Count - 1, meanwhile })
                    : Text.Of("designer.codeNotRunning", new { what, error = errors[0], meanwhile });
            void CodeNotRunning(string what, string meanwhile, string method, Guid step, Guid? path)
            {
                if (errors.Count > 0)
                    Error(NotRunning(what, meanwhile), step, path);
                else if (!compiling)
                    Warn(Text.Of("designer.codeNotUsed", new { what, method, meanwhile }), step, path);
            }
            foreach (var path in paths)
                if (!catalog.HasCondition(path.Id) && files.FindFile(path.Id) is not null)
                    CodeNotRunning(Text.Of("designer.pathCondition"), Text.Of("designer.pathFollowedEveryTime"), $"[Transition(\"{path.Id}\")]", path.Fromstepid, path.Id);
            foreach (var step in steps)
            {
                if (!catalog.HasStepCode(step.Id, exit: false) && files.FindStepCode(step.Id, exit: false) is not null)
                    CodeNotRunning(Text.Of("designer.enterCode", new { step = step.Name }), Text.Of("designer.nothingRunsThere"), $"[StepEnter(\"{step.Id}\")]", step.Id, null);
                if (!catalog.HasStepCode(step.Id, exit: true) && files.FindStepCode(step.Id, exit: true) is not null)
                    CodeNotRunning(Text.Of("designer.exitCode", new { step = step.Name }), Text.Of("designer.nothingRunsThere"), $"[StepExit(\"{step.Id}\")]", step.Id, null);
                foreach (var started in step.TemplateWorkflowRelations)
                    if (!catalog.HasSubProcessCode(started.Id) && files.FindSubProcessCode(started.Id) is not null)
                        CodeNotRunning(Text.Of("designer.subProcessCode", new { step = step.Name }), Text.Of("designer.oneSubProcessEmptyForm"), $"[SubProcess(\"{started.Id}\")]", step.Id, null);
            }

            // Every step must be reachable from the start, and must be able to finish: have an action
            // that can end its branch, or lead to a step that can (a loop with no way out never finishes).
            // An action ends its branch when it has no path, or when its paths' conditions all fail
            // (2026-12-01): an action whose every path has a running condition can end there.
            if (starts.Count == 1)
            {
                var reached = Walk(starts[0].Id, id => paths.Where(p => p.Fromstepid == id).Select(p => p.Tostepid));
                foreach (var step in steps.Where(s => !reached.Contains(s.Id)))
                    Error(Text.Of("designer.stepUnreachable", new { step = step.Name }), step.Id);
            }
            var finishing = steps
                .Where(s => WorkflowStepTypes.Waits(s.Steptype)
                    && s.TemplateWorkflowStepActions.Any(a => paths.Where(p => p.Templateworkflowstepactionid == a.Id).All(p => catalog.HasCondition(p.Id))))
                .SelectMany(end => Walk(end.Id, id => paths.Where(p => p.Tostepid == id).Select(p => p.Fromstepid)))
                .ToHashSet();
            foreach (var step in steps.Where(s => !finishing.Contains(s.Id) && WorkflowStepTypes.Waits(s.Steptype) && s.TemplateWorkflowStepActions.Count > 0))
                Error(Text.Of("designer.stepNeverFinishes", new { step = step.Name }), step.Id);

            // Errors first, then warnings, each in step order.
            var order = steps.ToDictionary(s => s.Id, s => s.Sortorder);
            return problems
                .OrderBy(p => p.IsWarning)
                .ThenBy(p => p.StepId is Guid id && order.TryGetValue(id, out var sort) ? sort : int.MaxValue)
                .ToList();
        }

        private static HashSet<Guid> Walk(Guid from, Func<Guid, IEnumerable<Guid>> next)
        {
            var seen = new HashSet<Guid> { from };
            var queue = new Queue<Guid>([from]);
            while (queue.TryDequeue(out var id))
                foreach (var other in next(id))
                    if (seen.Add(other))
                        queue.Enqueue(other);
            return seen;
        }
    }
}
