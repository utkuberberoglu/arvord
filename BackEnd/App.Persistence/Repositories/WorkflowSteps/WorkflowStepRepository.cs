using App.Domain.Enums;
using App.Application.Contracts.Persistence;
using App.Application.Features.Engine;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Persistence.Repositories.WorkflowSteps
{
    public class WorkflowStepRepository(AppDbContext context, App.Application.Features.Caching.OpenTasksCopy openTasks)
        : GenericRepository<WorkflowStep>(context), IWorkflowStepRepository
    {
        // The shared copy (performance review, 2026-10-29): Home and every badge read all the open tasks; they are read again
        // after any save to the running work (or 30 s). The rows are untracked and only read. Inside a transaction the
        // request reads its own (SharedCopy).
        public Task<List<WorkflowStep>> GetOpenStepsAsync() =>
            openTasks.GetAsync(ReadOpenStepsAsync, context.Database.CurrentTransaction is not null);

        private Task<List<WorkflowStep>> ReadOpenStepsAsync()
        {
            return context.WorkflowSteps
                .AsNoTracking()
                .AsSplitQuery()
                .Include(s => s.TemplateWorkflowStep).ThenInclude(t => t!.TemplateWorkflow)
                .Include(s => s.TemplateWorkflowStep).ThenInclude(t => t!.Assignment).ThenInclude(a => a!.Assignees)
                .Include(s => s.WorkflowInstance).ThenInclude(i => i!.User)
                .Where(WorkflowStepTypes.OpenTask)
                .Where(s => s.WorkflowInstance!.Status == InstanceStatus.Running)
                .OrderBy(s => s.Createdat)
                .ToListAsync();
        }

        public Task<WorkflowStep?> GetTaskAsync(Guid stepId)
        {
            // The row's process with all its rows (first visit or again) loops back to the row itself:
            // a no-tracking query allows that only with identity resolution.
            return context.WorkflowSteps
                .AsNoTrackingWithIdentityResolution()
                .AsSplitQuery()
                .Include(s => s.TemplateWorkflowStep).ThenInclude(t => t!.TemplateWorkflow)
                .Include(s => s.TemplateWorkflowStep).ThenInclude(t => t!.Assignment).ThenInclude(a => a!.Assignees)
                .Include(s => s.WorkflowInstance).ThenInclude(i => i!.User)
                .Include(s => s.WorkflowInstance).ThenInclude(i => i!.WorkflowSteps).ThenInclude(r => r.WorkflowStepAction) // first visit or again; who came how (Arrival)
                .Include(s => s.WorkflowStepAction).ThenInclude(a => a!.Actor).ThenInclude(x => x!.User)
                .Include(s => s.WorkflowStepAction).ThenInclude(a => a!.TemplateWorkflowStepAction)
                .FirstOrDefaultAsync(s => s.Id == stepId);
        }

    }
}
