using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Persistence.Repositories.TemplateWorkflowSteps
{
    public class TemplateWorkflowStepRepository(AppDbContext context) : GenericRepository<TemplateWorkflowStep>(context), ITemplateWorkflowStepRepository
    {
        public Task<TemplateWorkflowStep?> GetWithAssigneesAsync(Guid id)
        {
            return context.TemplateWorkflowSteps
                .Include(x => x.Assignment).ThenInclude(a => a!.Assignees)
                .Include(x => x.WatchAssignment).ThenInclude(a => a!.Assignees)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public Task<TemplateWorkflowStep?> GetTemplateWorkflowStepActionsAsync(Guid? id)
        {
            return context.TemplateWorkflowSteps
                .Include(x => x.TemplateWorkflowStepActions)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<TemplateWorkflowStep?>> GetTemplateWorkflowStepActionsAsync()
        {
            return context.TemplateWorkflowSteps
                .Include(x => x.TemplateWorkflowStepActions)
                .AsQueryable()
                .ToList();
        }

        public Task<TemplateWorkflowStep?> GetTemplateWorkflowAsync(Guid? id)
        {
            return context.TemplateWorkflowSteps
                .Include(x => x.TemplateWorkflow)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<TemplateWorkflowStep?>> GetTemplateWorkflowAsync()
        {
            return context.TemplateWorkflowSteps
                .Include(x => x.TemplateWorkflow)
                .AsQueryable()
                .ToList();
        }
        public Task<TemplateWorkflowStep?> GetTemplateWorkflowTransitionFromStepsAsync(Guid? id)
        {
            return context.TemplateWorkflowSteps
                .Include(x => x.TemplateWorkflowTransitionFromSteps)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<TemplateWorkflowStep?>> GetTemplateWorkflowTransitionFromStepsAsync()
        {
            return context.TemplateWorkflowSteps
                .Include(x => x.TemplateWorkflowTransitionFromSteps)
                .AsQueryable()
                .ToList();
        }
        public Task<TemplateWorkflowStep?> GetTemplateWorkflowTransitionToStepsAsync(Guid? id)
        {
            return context.TemplateWorkflowSteps
                .Include(x => x.TemplateWorkflowTransitionToSteps)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<TemplateWorkflowStep?>> GetTemplateWorkflowTransitionToStepsAsync()
        {
            return context.TemplateWorkflowSteps
                .Include(x => x.TemplateWorkflowTransitionToSteps)
                .AsQueryable()
                .ToList();
        }

    }
}
