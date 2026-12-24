using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Persistence.Repositories.WorkflowInstances
{
    public class WorkflowInstanceRepository(AppDbContext context) : GenericRepository<WorkflowInstance>(context), IWorkflowInstanceRepository
    {
        public Task<WorkflowInstance?> GetFlowAsync(Guid instanceId)
        {
            return context.WorkflowInstances
                .AsNoTracking()
                .AsSplitQuery()
                .Include(i => i.User)
                .Include(i => i.TemplateWorkflow)
                .Include(i => i.WorkflowSteps).ThenInclude(s => s.WorkflowStepAction).ThenInclude(a => a!.Actor).ThenInclude(x => x!.User)
                .Include(i => i.WorkflowSteps).ThenInclude(s => s.WorkflowStepAction).ThenInclude(a => a!.TemplateWorkflowStepAction)
                .FirstOrDefaultAsync(i => i.Id == instanceId);
        }

        public Task<Guid?> FindIdByNumberAsync(long requestNumber)
        {
            return context.WorkflowInstances
                .Where(i => i.Requestnumber == requestNumber)
                .Select(i => (Guid?)i.Id)
                .FirstOrDefaultAsync();
        }

        public Task<WorkflowInstance?> GetReadersAsync(Guid instanceId)
        {
            return context.WorkflowInstances
                .AsNoTracking()
                .AsSplitQuery()
                .Include(i => i.WorkflowSteps).ThenInclude(s => s.WorkflowStepAction)
                .FirstOrDefaultAsync(i => i.Id == instanceId);
        }

        public Task<WorkflowInstance?> GetForEngineAsync(Guid instanceId)
        {
            return context.WorkflowInstances
                .Include(i => i.WorkflowSteps).ThenInclude(s => s.WorkflowStepAction) // who came how (Arrival)
                .FirstOrDefaultAsync(i => i.Id == instanceId);
        }

        public Task<List<WorkflowInstance>> GetRunningAsync()
        {
            return context.WorkflowInstances
                .AsNoTracking()
                .AsSplitQuery()
                .Include(i => i.User)
                .Include(i => i.TemplateWorkflow)
                .Include(i => i.WorkflowSteps).ThenInclude(s => s.WorkflowStepAction)
                .Where(i => i.Status == InstanceStatus.Running)
                .OrderBy(i => i.Startedat)
                .ToListAsync();
        }

        public Task<List<WorkflowInstance>> GetLatestAsync(IReadOnlyCollection<InstanceStatus> statuses, Guid? templateId, IReadOnlyCollection<Guid>? initiators, IReadOnlyCollection<Guid>? participants, int take)
        {
            return Filtered(statuses, templateId, initiators, participants)
                .AsNoTracking()
                .AsSplitQuery()
                .Include(i => i.User)
                .Include(i => i.TemplateWorkflow)
                .Include(i => i.WorkflowSteps)
                .OrderByDescending(i => i.Startedat).ThenByDescending(i => i.Requestnumber)
                .Take(take)
                .ToListAsync();
        }

        public int CountFinished(InstanceStatus status, Guid? templateId, IReadOnlyCollection<Guid>? initiators, IReadOnlyCollection<Guid>? participants) =>
            Filtered([status], templateId, initiators, participants).Count();

        public Task<Dictionary<Guid, int>> CountFinishedByProcessAsync(InstanceStatus status, IReadOnlyCollection<Guid>? participants) =>
            Filtered([status], null, null, participants)
                .GroupBy(i => i.Templateworkflowid)
                .Select(g => new { Process = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Process, x => x.Count);

        private IQueryable<WorkflowInstance> Filtered(IReadOnlyCollection<InstanceStatus> statuses, Guid? templateId, IReadOnlyCollection<Guid>? initiators, IReadOnlyCollection<Guid>? participants)
        {
            var query = context.WorkflowInstances.Where(i => statuses.Contains(i.Status));
            if (templateId is Guid id)
                query = query.Where(i => i.Templateworkflowid == id);
            if (initiators is not null)
                query = query.Where(i => initiators.Contains(i.Initiatoruserid));
            if (participants is not null)
                query = query.Where(i => participants.Contains(i.Initiatoruserid)
                    || i.WorkflowSteps.Any(s => s.WorkflowStepAction != null && participants.Contains(s.WorkflowStepAction.Actorid)));
            return query;
        }

        public Task<List<WorkflowInstance>> GetStartedByAsync(Guid userId, IReadOnlyCollection<Guid> first, int take)
        {
            return context.WorkflowInstances
                .AsNoTracking()
                .Include(i => i.TemplateWorkflow)
                .Where(i => i.Initiatoruserid == userId)
                .OrderBy(i => first.Contains(i.Id) ? 0 : i.Status == InstanceStatus.Running ? 1 : 2)
                .ThenByDescending(i => i.Startedat).ThenByDescending(i => i.Requestnumber)
                .Take(take)
                .ToListAsync();
        }

        public async Task<(int Running, int CompletedSince)> CountStartedByAsync(Guid userId, DateTime since)
        {
            var started = context.WorkflowInstances.Where(i => i.Initiatoruserid == userId);
            return (await started.CountAsync(i => i.Status == InstanceStatus.Running),
                    await started.CountAsync(i => i.Status == InstanceStatus.Completed && i.Completedat >= since));
        }

    }
}
