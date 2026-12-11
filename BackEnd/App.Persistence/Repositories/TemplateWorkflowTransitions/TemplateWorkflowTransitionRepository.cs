using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Persistence.Repositories.TemplateWorkflowTransitions
{
    public class TemplateWorkflowTransitionRepository(AppDbContext context) : GenericRepository<TemplateWorkflowTransition>(context), ITemplateWorkflowTransitionRepository
    {
        public Task<List<TemplateWorkflowTransition>> GetByTemplateAsync(Guid templateWorkflowId)
        {
            return context.TemplateWorkflowTransitions
                .AsNoTracking()
                .Include(t => t.TemplateWorkflowStepAction)
                .Where(t => t.FromStep!.Templateworkflowid == templateWorkflowId)
                .OrderBy(t => t.TemplateWorkflowStepAction == null ? 0 : t.TemplateWorkflowStepAction.Sortorder)
                .ToListAsync();
        }

        public Task<TemplateWorkflowTransition?> GetTemplateWorkflowStepActionAsync(Guid? id)
        {
            return context.TemplateWorkflowTransitions
                .Include(x => x.TemplateWorkflowStepAction)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<TemplateWorkflowTransition?>> GetTemplateWorkflowStepActionAsync()
        {
            return context.TemplateWorkflowTransitions
                .Include(x => x.TemplateWorkflowStepAction)
                .AsQueryable()
                .ToList();
        }
        public Task<TemplateWorkflowTransition?> GetFromStepAsync(Guid? id)
        {
            return context.TemplateWorkflowTransitions
                .Include(x => x.FromStep)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<TemplateWorkflowTransition?>> GetFromStepAsync()
        {
            return context.TemplateWorkflowTransitions
                .Include(x => x.FromStep)
                .AsQueryable()
                .ToList();
        }
        public Task<TemplateWorkflowTransition?> GetToStepAsync(Guid? id)
        {
            return context.TemplateWorkflowTransitions
                .Include(x => x.ToStep)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<TemplateWorkflowTransition?>> GetToStepAsync()
        {
            return context.TemplateWorkflowTransitions
                .Include(x => x.ToStep)
                .AsQueryable()
                .ToList();
        }
    }
}
