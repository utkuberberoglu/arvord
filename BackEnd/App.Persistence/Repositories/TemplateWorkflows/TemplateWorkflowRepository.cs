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

namespace App.Persistence.Repositories.TemplateWorkflows
{
    public class TemplateWorkflowRepository(AppDbContext context) : GenericRepository<TemplateWorkflow>(context), ITemplateWorkflowRepository
    {
        public Task<TemplateWorkflow?> GetDesignAsync(Guid templateId)
        {
            return context.TemplateWorkflows
                .AsNoTracking()
                .AsSplitQuery()
                .Include(t => t.TemplateWorkflowSteps).ThenInclude(s => s.TemplateWorkflowStepActions)
                .Include(t => t.TemplateWorkflowSteps).ThenInclude(s => s.Assignment).ThenInclude(a => a!.Assignees)
                .Include(t => t.TemplateWorkflowSteps).ThenInclude(s => s.WatchAssignment).ThenInclude(a => a!.Assignees)
                .Include(t => t.TemplateWorkflowSteps).ThenInclude(s => s.TemplateWorkflowStepFields)
                .Include(t => t.TemplateWorkflowSteps).ThenInclude(s => s.TemplateWorkflowTransitionFromSteps)
                .Include(t => t.TemplateWorkflowSteps).ThenInclude(s => s.TemplateWorkflowRelations)
                .Include(t => t.TemplateWorkflowFields)
                .FirstOrDefaultAsync(t => t.Id == templateId);
        }

        public Task<List<TemplateWorkflowStep>> GetStartStepsAsync(IReadOnlyCollection<Guid> templateIds)
        {
            return context.TemplateWorkflowSteps
                .AsNoTracking()
                .Where(s => templateIds.Contains(s.Templateworkflowid) && s.Steptype == WorkflowStepTypes.Start
                    && context.TemplateWorkflows.Any(t => t.Id == s.Templateworkflowid && !t.Isdeleted))
                .Include(s => s.Assignment).ThenInclude(a => a!.Assignees)
                .ToListAsync();
        }

        public Task<TemplateWorkflow?> GetTemplateWorkflowStepsAsync(Guid? id)
        {
            return context.TemplateWorkflows
                .Include(x => x.TemplateWorkflowSteps)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<TemplateWorkflow?>> GetTemplateWorkflowStepsAsync()
        {
            return context.TemplateWorkflows
                .Include(x => x.TemplateWorkflowSteps)
                .AsQueryable()
                .ToList();
        }

    }
}
