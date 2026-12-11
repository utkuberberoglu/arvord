using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Engine;
using App.Domain.Entities;

namespace App.Application.Features.InstanceFlow
{
    /// <summary>
    /// A process among the processes that started each other, as its pages show it (Sally, 2026-10-12): the processes
    /// above it - each started the one below it as a sub-process, the top one first - and the sub-processes its own
    /// steps started. Derived from WorkflowInstances.ParentWorkflowStepId; nothing is stored for it.
    /// </summary>
    public record ProcessFamilyDto
    {
        public List<FamilyMemberDto> Parents { get; set; } = new();
        public List<FamilyMemberDto> SubProcesses { get; set; } = new();
    }

    public record FamilyMemberDto
    {
        public Guid InstanceId { get; set; }
        public long RequestNumber { get; set; }
        public string ProcessName { get; set; } = string.Empty;
        /// <summary>Running, Completed or Cancelled.</summary>
        public string Status { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        /// <summary>
        /// The step that started a sub-process: for a parent, its step that started the process below it; for a
        /// sub-process, this process's step that started it.
        /// </summary>
        public Guid? StepId { get; set; }
        public string? StepName { get; set; }
        /// <summary>The person looking may open it (the read rule); otherwise it is shown without a link.</summary>
        public bool CanOpen { get; set; }
    }

    public interface IProcessFamily
    {
        /// <summary>stepRow: only the sub-processes that step row started (a task's page); null: every step's (the flow page).</summary>
        Task<ProcessFamilyDto> OfAsync(WorkflowInstance instance, Guid? stepRow = null);

        /// <summary>Why a step row takes no action yet (its sub-processes still run), for the user; null when nothing holds it.</summary>
        string? WaitOf(Guid stepRow);
    }

    public class ProcessFamily(
        IWorkflowInstanceRepository instanceRepository,
        IWorkflowStepRepository stepRepository,
        IRequestAccess access) : IProcessFamily
    {
        private const int MaxDepth = 50; // a sub-process is always new, so a chain cannot loop; this bounds a broken one

        public async Task<ProcessFamilyDto> OfAsync(WorkflowInstance instance, Guid? stepRow = null)
        {
            var family = new ProcessFamilyDto();

            // Above: the step row that started this process belongs to its parent; what started that one, to its parent...
            var above = instance.Parentworkflowstepid;
            for (var depth = 0; above is Guid rowId && depth < MaxDepth; depth++)
            {
                var parent = stepRepository.Where(s => s.Id == rowId)
                    .Select(s => new
                    {
                        StepName = s.TemplateWorkflowStep!.Name,
                        s.WorkflowInstance!.Id,
                        s.WorkflowInstance.Requestnumber,
                        ProcessName = s.WorkflowInstance.TemplateWorkflow!.Name,
                        s.WorkflowInstance.Status,
                        s.WorkflowInstance.Startedat,
                        s.WorkflowInstance.Completedat,
                        s.WorkflowInstance.Parentworkflowstepid
                    })
                    .FirstOrDefault();
                if (parent is null)
                    break;
                family.Parents.Insert(0, new FamilyMemberDto
                {
                    InstanceId = parent.Id,
                    RequestNumber = parent.Requestnumber,
                    ProcessName = parent.ProcessName,
                    Status = parent.Status.ToString(),
                    StartedAt = parent.Startedat,
                    CompletedAt = parent.Completedat,
                    StepId = rowId,
                    StepName = parent.StepName
                });
                above = parent.Parentworkflowstepid;
            }

            // Below: the sub-processes this process's step rows started (one row's only, for a task's page).
            var rows = stepRepository.Where(s => s.Workflowinstanceid == instance.Id && (stepRow == null || s.Id == stepRow))
                .Select(s => new { s.Id, Name = s.TemplateWorkflowStep!.Name })
                .ToList();
            if (rows.Count > 0)
            {
                var stepNames = rows.ToDictionary(r => r.Id, r => r.Name);
                var rowIds = rows.Select(r => (Guid?)r.Id).ToList();
                var started = instanceRepository.Where(i => rowIds.Contains(i.Parentworkflowstepid))
                    .OrderBy(i => i.Requestnumber)
                    .Select(i => new { i.Id, i.Requestnumber, ProcessName = i.TemplateWorkflow!.Name, i.Status, i.Startedat, i.Completedat, i.Parentworkflowstepid })
                    .ToList();
                family.SubProcesses = started.Select(i => new FamilyMemberDto
                {
                    InstanceId = i.Id,
                    RequestNumber = i.Requestnumber,
                    ProcessName = i.ProcessName,
                    Status = i.Status.ToString(),
                    StartedAt = i.Startedat,
                    CompletedAt = i.Completedat,
                    StepId = i.Parentworkflowstepid,
                    StepName = i.Parentworkflowstepid is Guid row ? stepNames.GetValueOrDefault(row) : null
                }).ToList();
            }

            foreach (var member in family.Parents.Concat(family.SubProcesses))
                member.CanOpen = await access.CanReadAsync(member.InstanceId);
            return family;
        }

        public string? WaitOf(Guid stepRow)
        {
            var running = instanceRepository.Where(SubProcessWait.RunningOf(stepRow))
                .OrderBy(i => i.Requestnumber).Select(i => i.Requestnumber).ToList();
            return running.Count == 0 ? null : SubProcessWait.Message(running);
        }

    }
}
